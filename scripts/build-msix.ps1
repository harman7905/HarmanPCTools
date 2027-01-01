# Creates an unsigned, Store-identity MSIX on Windows with .NET 8 and Windows SDK.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)

$project = 'HarmanPCTools/HarmanPCTools.csproj'
$manifestSource = 'packaging/msix/AppxManifest.xml'
[xml]$xml = Get-Content -LiteralPath $manifestSource -Encoding UTF8 -Raw
[xml]$csproj = Get-Content -LiteralPath $project -Raw
$version = @($csproj.Project.PropertyGroup.Version | Where-Object { $_ })[0]
$identity = $xml.Package.Identity
if ($identity.Version -ne "$version.0" -or $identity.ProcessorArchitecture -ne 'x64') {
    throw 'Manifest version or architecture does not match the project.'
}
$sdk = Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Windows Kits\10\bin'
$makeappx = Get-ChildItem -LiteralPath $sdk -Filter MakeAppx.exe -Recurse -File |
    Where-Object { $_.Directory.Name -eq 'x64' -and $_.Directory.Parent.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Directory.Parent.Name } -Descending |
    Select-Object -First 1
if (-not $makeappx) { throw 'Windows SDK MakeAppx.exe (x64) is required.' }

$root = Join-Path ([System.IO.Path]::GetTempPath()) ("pctoolkit-msix-" + [Guid]::NewGuid())
$payload = Join-Path $root 'payload'
$inspect = Join-Path $root 'inspection'
$outDir = Join-Path (Get-Location) 'dist/store'
$packagePath = Join-Path $outDir "PCToolkit-$version-x64.msix"
New-Item -ItemType Directory -Path $payload,$outDir -Force | Out-Null

try {
    dotnet publish $project --configuration Release --runtime win-x64 --self-contained true -p:StoreEdition=true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false --output $payload
    if ($LASTEXITCODE -ne 0) { throw 'Store app publish failed.' }
    Copy-Item -LiteralPath $manifestSource -Destination (Join-Path $payload 'AppxManifest.xml')
    $assetDir = Join-Path $payload 'StoreAssets'
    New-Item -ItemType Directory -Path $assetDir | Out-Null
    Add-Type -AssemblyName System.Drawing
    $iconFile = (Resolve-Path 'HarmanPCTools/Assets/HarmanPCTools.ico').Path
    $icon = [System.Drawing.Icon]::new($iconFile, 256, 256)
    $source = $icon.ToBitmap()
    try {
        foreach ($asset in @(
            @{Name='StoreLogo.png';Size=50},
            @{Name='Square150x150Logo.png';Size=150},
            @{Name='Square44x44Logo.png';Size=44}
        )) {
            $bmp = [System.Drawing.Bitmap]::new([int]$asset.Size, [int]$asset.Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            try {
                $g.Clear([System.Drawing.Color]::Transparent)
                $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $g.DrawImage($source, [System.Drawing.Rectangle]::new(0,0,[int]$asset.Size,[int]$asset.Size))
                $bmp.Save((Join-Path $assetDir $asset.Name), [System.Drawing.Imaging.ImageFormat]::Png)
            } finally { $g.Dispose(); $bmp.Dispose() }
        }
    } finally { $source.Dispose(); $icon.Dispose() }

    # Default MakeAppx validation remains enabled.
    & $makeappx.FullName pack /d $payload /p $packagePath /o
    if ($LASTEXITCODE -ne 0) { throw 'MakeAppx failed manifest/package validation.' }
    & $makeappx.FullName unpack /p $packagePath /d $inspect /o
    if ($LASTEXITCODE -ne 0) { throw 'Package integrity unpack failed.' }
    [xml]$packed = Get-Content -LiteralPath (Join-Path $inspect 'AppxManifest.xml') -Encoding UTF8 -Raw
    foreach ($field in 'Name','Publisher','Version','ProcessorArchitecture') {
        if ($packed.Package.Identity.$field -ne $identity.$field) { throw "Packed identity mismatch: $field" }
    }
    if ($packed.Package.Properties.PublisherDisplayName -ne 'CodeWithHarman' -or
        $packed.Package.Properties.DisplayName -ne $xml.Package.Properties.DisplayName) { throw 'Packed publisher/display name mismatch.' }
    foreach ($required in 'HarmanPCTools.exe','HarmanPCTools.dll','coreclr.dll','StoreAssets\StoreLogo.png','StoreAssets\Square150x150Logo.png','StoreAssets\Square44x44Logo.png') {
        if (-not (Test-Path -LiteralPath (Join-Path $inspect $required))) { throw "Package is missing $required" }
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
    try {
        if (-not $archive.GetEntry('AppxBlockMap.xml')) { throw 'Package block map missing.' }
        if ($archive.GetEntry('AppxSignature.p7x')) { throw 'Store upload package should be unsigned.' }
    } finally { $archive.Dispose() }
    if (Get-ChildItem -LiteralPath $inspect -Recurse -File | Where-Object { $_.Extension -in '.pfx','.p12','.key','.cer' }) {
        throw 'Unexpected signing material in payload.'
    }
    $sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $packagePath).Hash.ToLowerInvariant()
    "$sha256  $(Split-Path -Leaf $packagePath)" | Set-Content (Join-Path $outDir 'SHA256.txt') -Encoding ascii
    Write-Host "PASS MakeAppx validation, unpack, identity, runtime and unsigned payload"
    Write-Host "MSIX: $packagePath"
    Write-Host "SHA256: $sha256"
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
