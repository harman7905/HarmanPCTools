# Changelog

## v3.0.1 — Titanium Edition

- Fix Performance tab crash caused by the read-only drive utilization binding.
- Exercise live main window navigation, populated Performance page and actual WPF layout in Windows CI.
- Redesign the entire shell and command center: live processor graph, circular meters, new palette and controls.
- Build and smoke-test the Inno Setup installer separately from the portable executable. Retain prior installer identity and settings.
- Windows CI verification completed; physical-device verification and publisher signing remain outstanding.

## v3.0.0 — Titanium Edition (development preview)

- New native Titanium shell, Home dashboard and search (Ctrl+K).
- Added live performance analysis, process ranking, adapter throughput, power and fixed-volume capacity.
- Added pause/resume and local report export; retained existing tools and preferences.
- Added Windows verification checks and documented manual smoke tests.
- Expanded with hardware inventory and optional NVIDIA telemetry, read-only storage and duplicate analysis, installed-app search, gaming profiles, benchmark lab, optional desktop widget and session-only tray icon.
- Hardened cleanup to older eligible files with Windows recycling and excluded links from folder operations.
- Expanded automated Windows checks and CI-generated UI previews using synthetic data.
- This development preview was superseded by v3.0.1.

## v2.1.0 — UI Refresh & Rebrand

- Rebranded the user-facing product as **Harman PC Toolkit**.
- Added the tagline **“A Windows PC Toolkit — Designed by Harman”** throughout the user interface and documentation.
- Redesigned the WPF shell, sidebar, and Home dashboard around the Harman Blue visual language.
- Redesigned Gaming, System, Cleanup, Organizer, Tools, Startup, Customize, Fun, Settings, and About pages for consistent card hierarchy, spacing, typography, and action layouts.
- Improved Startup Manager table readability and spacing around the command column and scrollbar.
- Expanded Settings into a practical application configuration center with startup preferences, local data controls, and official GitHub/update links.
- Preserved existing application behavior and system tools while modernizing the presentation.
- Updated installer and release metadata for the v2.1.0 public release.

## v2.0.2

- Improved Startup Manager table readability and dark-theme styling.
- Added clearer column headers, row spacing, selection styling, and subtle hover states.
- Updated public-release documentation and installer versioning.

## v2.0.1

- Fixed the `WindowsToolsService.Open(..., label: ...)` compilation error.
- Fixed the startup registry reader to pass `RegistryHive` values rather than `RegistryKey` objects.

## v2.0.0

- Consolidated the public-ready project structure.
- Added Dashboard, Gaming Center, game shortcuts, gaming session timer, OBS configuration, Cleanup Center, Recycle Bin, Downloads Organizer, largest-file scanner, PC utilities, network diagnostics, DNS flush, Startup Manager, theme system, Settings, start-with-Windows option, GitHub release tooling, installer configuration, and GitHub Actions.
