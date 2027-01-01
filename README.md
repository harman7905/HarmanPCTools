# Harman PC Toolkit

![Harman PC Toolkit](harman-pc-toolkit-banner.jpg)

> A Windows PC Toolkit — Designed by Harman
> **Latest edition:** v3.0.1 Titanium Edition

A practical Windows desktop toolkit for gaming, system management, cleanup, organization, diagnostics, startup visibility, customization, and everyday PC utilities.

## Titanium Edition (v3.0.1)

- Redesigned dark Titanium shell, modern navigation glyphs, more compact sidebar, refined Home dashboard and sixth theme. Existing saved themes remain unchanged; choose Titanium under Customize.
- Performance Center: live CPU and memory history, receive/send rates, sortable top 10 processes, battery/power status, uptime and fixed-drive capacity.
- Pause/resume monitoring and export an explicitly saved local diagnostic report (excludes machine name, IP/MAC addresses, process names and IDs).
- Search every toolkit section with **Ctrl+K**, including keyboard navigation and Escape.
- Background telemetry sampling avoids blocking the UI; no monitoring after leaving the performance page except an in-flight read.
- No new NuGet dependencies. Existing gaming, cleanup, organizer, startup, system and customization features remain available.
- No fake FPS, temperatures, SMART condition, or “optimization” scores. Adapter traffic is not internet speed; drive capacity is not drive health.

### Full Titanium suite

- **Hardware Studio:** local CIM inventory, CPU/core counts, RAM modules, firmware, graphics driver and storage models. Optional NVIDIA SMI GPU utilization, temperature and VRAM readings with a 5-second on-page refresh. Unsupported sensors stay unavailable.
- **Storage Lab:** choose a local folder, categorize logical file sizes, rank the largest files and opt into complete SHA-256 content comparisons; bounded to 50,000 entries and 8 GiB hashing, with cancel and no file deletion. Hard links and file allocation mean logical duplicate size is not guaranteed reclaimable space.
- **App Inventory:** searchable desktop registry app records, estimated sizes and Windows settings handoff (not all Store apps).
- **Gaming Profiles:** explicit local EXE launcher, optional desktop monitoring, profile editing and manually timed session history. No changes to clocks, services, affinities, or power plans. Closing the toolkit ends and saves a tracked session.
- **Benchmark Lab:** short single-worker CPU hashing and in-memory buffer copy tests, measured throughput and current-session history. Not a disk test or FPS benchmark.
- **Widget:** optional desktop CPU/RAM monitor and session-only tray icon. Closing the widget stops sampling. Click the tray icon to open it again; closing the main toolkit removes the icon.
- **Cleanup safeguards:** default local user temp folder only, eligible files older than 24 hours, no linked/offline/system paths or directory deletion; explicitly requests recycle bin via Windows. The downloads organizer skips links.

### Install Titanium Edition

Download `HarmanPCTools-Setup-3.0.1.exe` from the official [GitHub releases page](https://github.com/harman7905/HarmanPCTools/releases/latest) and run the installer. The existing per-user installer identity is retained so it upgrades the previous installation, preserves the local profile, and creates the Start menu entry/uninstaller. The portable executable is available separately; it runs without installation. The installer is unsigned like the previous release; verify the GitHub source and artifact before running it.

The new Titanium theme can be applied immediately with the header button (other saved themes remain selectable). The command center has live CPU history, CPU/RAM/storage rings, a device summary and redesigned navigation. Performance storage bars display one-way read-only data; the regression suite realizes populated data templates and exercises live navigation.

### Validate on Windows

`dotnet build HarmanPCTools.sln -c Release` and `dotnet run --project tests/HarmanPCTools.Checks -c Release`. Then launch the app, switch to Titanium, visit each new page, wait for at least three performance samples, pause/resume, sort the process list, save a report, test Ctrl+K, run a benchmark, inspect a small local test folder, create a profile for a trusted game and end the session, check supported NVIDIA sensors, and open/close the desktop widget and tray icon. Navigate back to every existing page. Check Windows scaling at 100%, 125% and 150%. Windows CI validates the build, live navigation and installer. Physical-device testing and publisher code signing remain outstanding.

## What’s new in v2.1.0

- New Harman PC Toolkit branding and tagline.
- Modern navy/blue WPF interface with a consistent visual language across the app.
- Redesigned Home dashboard with live system metrics and Essential Tools cards.
- Refreshed Gaming, System, Cleanup, Organizer, Tools, Startup, Customize, Fun, Settings, and About pages.
- Improved Startup Manager readability and spacing.
- Expanded Settings with startup behavior, local data controls, and official GitHub/update links.
- Existing application features remain available.

## Features

- Live Home dashboard: CPU, RAM, storage, free RAM, uptime, network and GPU name
- Gaming Center with session timer
- Persistent game shortcuts
- Steam / Epic / OBS launchers
- OBS configuration
- Game Mode / Display / Graphics / Network / Task Manager shortcuts
- Cleanup Center
- User temp cleanup
- Recycle Bin cleanup
- Windows Storage and Disk Cleanup shortcuts
- Downloads Organizer
- Largest-download scanner
- PC utility shortcuts
- Ping diagnostics and DNS flush
- Startup Manager
- Five dark themes
- Subtle hover effects
- Settings and start-with-Windows option
- Official GitHub repository and latest-release links
- Fun Zone
- Windows single-file publishing
- Inno Setup installer
- GitHub Actions CI and tag-based releases

## Download

Get the latest Windows installer from the official GitHub release:

https://github.com/harman7905/HarmanPCTools/releases/latest

The release page provides:

- `HarmanPCTools-Setup-3.0.1.exe` — installer
- `HarmanPCTools.exe` — portable single-file executable

## Requirements

- Windows 10 or Windows 11
- Visual Studio Community with WPF support for development
- .NET 8 SDK for building from source

## Run locally

Open `HarmanPCTools.sln` in Visual Studio.

Use:

`Build -> Rebuild Solution`

Then:

`Ctrl + F5`

## Publish a Windows executable

```powershell
.\scripts\publish.ps1
```

## Build the installer

Install Inno Setup 6, then:

```powershell
.\scripts\build-installer.ps1
```

## Public GitHub repository

https://github.com/harman7905/HarmanPCTools

## Release workflow

The Windows Build workflow tests the application, creates the installer and portable executable, and smoke-tests install/uninstall. To publish another tested version, update the project version and changelog, add version-specific release notes under `.github/release-notes/`, and update `.github/release-request.json` in a reviewed change to main. The dedicated publishing job runs only after the Windows build passes, validates the version, refuses to replace existing releases, and promotes the new release after both assets have been uploaded. Normal commits without a changed release request do not publish releases.

## Safety

System-changing actions remain explicit. Cleanup asks for confirmation. Startup entries are shown rather than silently disabled. The application does not silently download or execute software updates.

## License

See [LICENSE](LICENSE).
