# CI-only: sign a COPY with a disposable certificate and test package registration and launch.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
$Package = (Resolve-Path -LiteralPath $Package).Path
$work = Join-Path ([IO.Path]::GetTempPath()) ("pctoolkit-test-" + [Guid]::NewGuid())
New-Item -ItemType Directory -Path $work | Out-Null
$testCopy = Join-Path $work 'test-only.msix'
$cert = $null
$trusted = $null
$appProcess = $null
$installed = $null
$name = 'CodeWithHarman.PCToolkitDesignedbyHarman'
$subject = 'CN=7D7E9453-9352-4101-B9CF-BBC7CFF68AED'
$beforeHash = (Get-FileHash -LiteralPath $Package).Hash
try {
    if (Get-AppxPackage -Name $name) { throw 'Test requires a clean, disposable Windows runner.' }
    Copy-Item -LiteralPath $Package -Destination $testCopy
    $sdk = Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Windows Kits\10\bin'
    $signTool = Get-ChildItem -LiteralPath $sdk -Filter signtool.exe -Recurse -File |
        Where-Object { $_.Directory.Name -eq 'x64' -and $_.Directory.Parent.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
        Sort-Object { [version]$_.Directory.Parent.Name } -Descending |
        Select-Object -First 1
    if (-not $signTool) { throw 'Windows SDK signtool.exe is required.' }
    $cert = New-SelfSignedCertificate -Type Custom -Subject $subject -FriendlyName 'Disposable MSIX CI Test' -KeyUsage DigitalSignature -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3','2.5.29.19={text}') -CertStoreLocation 'Cert:\CurrentUser\My' -NotAfter (Get-Date).AddDays(1)
    $cer = Join-Path $work 'test-only.cer'
    Export-Certificate -Cert $cert -FilePath $cer | Out-Null
    $trusted = Import-Certificate -FilePath $cer -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople'
    & $signTool.FullName sign /fd SHA256 /sha1 $cert.Thumbprint $testCopy
    if ($LASTEXITCODE -ne 0) { throw 'Disposable signing failed.' }
    & $signTool.FullName verify /pa $testCopy
    if ($LASTEXITCODE -ne 0) { throw 'Test signature verification failed.' }
    Add-AppxPackage -Path $testCopy -ErrorAction Stop
    $installed = Get-AppxPackage -Name $name
    if (-not $installed -or $installed.Version.ToString() -ne '3.0.1.0') { throw 'Installed package identity/version mismatch.' }
    Write-Host "PASS package registered: $($installed.PackageFullName)"

    # Launch by application identity, not by executing an unpackaged copy.
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
[ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
public class ActivationManager {}
[ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivationManager {
    [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
        [MarshalAs(UnmanagedType.LPWStr)] string arguments, uint options, out uint processId);
}
public static class PackagedLaunch {
    public static uint Start(string id) {
        var manager = (IActivationManager)new ActivationManager();
        try {
            uint pid;
            int hr = manager.ActivateApplication(id, "", 0, out pid);
            Marshal.ThrowExceptionForHR(hr);
            return pid;
        } finally { Marshal.ReleaseComObject(manager); }
    }
}
'@
    $appPid = [PackagedLaunch]::Start("$($installed.PackageFamilyName)!App")
    $appProcess = Get-Process -Id $appPid -ErrorAction Stop
    $deadline = (Get-Date).AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 500
        $appProcess.Refresh()
        if ($appProcess.HasExited) { throw 'Packaged app exited before displaying its main window.' }
    } until ($appProcess.MainWindowHandle -ne [IntPtr]::Zero -or (Get-Date) -gt $deadline)
    if ($appProcess.MainWindowHandle -eq [IntPtr]::Zero) { throw 'Packaged app did not display its main window.' }
    if ($appProcess.MainWindowTitle -notlike '*PC Toolkit*') { throw 'Unexpected packaged main window.' }
    if (-not $appProcess.Path.StartsWith($installed.InstallLocation, [StringComparison]::OrdinalIgnoreCase)) { throw 'Launched app is not the installed package.' }
    Start-Sleep -Seconds 5
    $appProcess.Refresh()
    if ($appProcess.HasExited) { throw 'Packaged app exited during launch smoke test.' }
    Write-Host "PASS Store package opened its main window: $($appProcess.MainWindowTitle)"
    if ($appProcess.CloseMainWindow()) { $appProcess.WaitForExit(10000) | Out-Null }
    $appProcess.Refresh()
    if (-not $appProcess.HasExited) { Stop-Process -Id $appPid -Force }
    Remove-AppxPackage -Package $installed.PackageFullName -ErrorAction Stop
    if (Get-AppxPackage -Name $name) { throw 'Package remained installed.' }
    $installed = $null
    Write-Host 'PASS package uninstalled'
} finally {
    if ($appProcess) {
        $appProcess.Refresh()
        if (-not $appProcess.HasExited) { Stop-Process -Id $appProcess.Id -Force -ErrorAction SilentlyContinue }
    }
    if ($installed) { Remove-AppxPackage -Package $installed.PackageFullName -ErrorAction SilentlyContinue }
    if ($trusted) { Remove-Item "Cert:\LocalMachine\TrustedPeople\$($trusted.Thumbprint)" -Force -ErrorAction SilentlyContinue }
    if ($cert) { Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -Force -ErrorAction SilentlyContinue }
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    if ((Get-FileHash -LiteralPath $Package).Hash -ne $beforeHash) { throw 'Original Store upload package changed during test.' }
}
