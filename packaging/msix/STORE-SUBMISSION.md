# PC Toolkit — Designed by Harman | Microsoft Store submission

This branch prepares a separate x64, self-contained MSIX variant of Titanium 3.0.1. The existing GitHub 3.0.1 installer and portable executable are not modified or replaced.

## Partner Center identity

- Reserved product name: PC Toolkit — Designed by Harman
- Publisher display name: CodeWithHarman
- Package identity: CodeWithHarman.PCToolkitDesignedbyHarman
- Publisher: CN=7D7E9453-9352-4101-B9CF-BBC7CFF68AED
- Package version: 3.0.1.0
- Target: Windows Desktop 10.0.19041.0+, x64

These are public package metadata, not secrets. Keep the exact values in the manifest.

## Build and test

Use GitHub Actions **Microsoft Store MSIX** on the dedicated branch. It builds the Store variant, runs the regression suite, creates the MSIX with SDK MakeAppx validation enabled, checks the extracted identity and self-contained runtime, and verifies the block map and unsigned status. The workflow also attempts installation, registered-app activation and removal on a disposable runner using a temporary, locally trusted development certificate on a separate copy only. The upload artifact is the original unsigned MSIX and SHA-256 file, not the test certificate or test package.

On a Windows development machine with the .NET 8 SDK and Windows SDK, the equivalent build is:

    powershell.exe -NoProfile -File scripts/build-msix.ps1

Do not use the CI certificate script on a personal PC; it is specifically for a clean disposable runner. Upload the unsigned MSIX to Partner Center, not the GitHub EXE or test-signed package. Microsoft handles code signing for certified Store packages.

## Store-specific behavior

- The app is a classic WPF/.NET Desktop application, running as the current user (asInvoker), not requesting elevation.
- The declared runFullTrust restricted capability supports normal desktop functionality: reading system performance, installed applications, user-selected folders and hardware, opening user-selected local executables and Windows Settings/tools, and carrying out explicitly requested local file operations. No prohibited bypass of Windows security or automatic executable downloads.
- Startup task defaults to disabled; users manage it using the Windows Startup Apps page rather than the legacy Run registry key. Store updates are managed by Microsoft Store.
- MSIX preferences and game profiles use package LocalState; direct-download edition settings remain separate.
- Some sensor reads, cleanup operations and Windows utilities may be unavailable under device permissions, OS version or packaging restrictions. Optional NVIDIA readings require the user's existing NVIDIA tools/drivers. No external drivers are bundled.
- Data stays on the user's device by default. The user may choose to ping a remote host or use external links. Diagnostic report export is user-initiated and omits host and process identifiers. No analytics or login service is included in the desktop application.

## Submission checklist (not yet submitted)

1. Review results of the Windows build and package smoke test; resolve failures before submission. Validate on a supported desktop Windows device, including scaled displays, file access, startup settings, optional hardware and exit behavior. Run Windows App Certification Kit on a representative test installation.
2. Create a privacy policy URL and support contact for this app; verify the policy matches the actual application and is publicly accessible.
3. Create the Store listing, with accurate screenshots, app category, languages, markets, pricing and age-rating responses. Use truthful descriptions and omit unverified performance claims.
4. Select Windows Desktop, upload the verified unsigned MSIX, and review package validation and restricted capability disclosure. Explain why runFullTrust is required; disclose optional hardware dependencies and user-triggered system tools.
5. Review all information in Partner Center before submitting to certification. Certification and Store publication are controlled by Microsoft.

Microsoft documentation:
- https://learn.microsoft.com/en-us/windows/uwp/porting/desktop-to-uwp-manual-conversion
- https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist
- https://learn.microsoft.com/en-us/windows/apps/publish/store-policies
