# Meridian for OpenVK (UWP)

**Meridian for OpenVK** is a UWP music player adapted to work with [OpenVK](https://openvk.org) instances via [`OpenVkNetApi`](https://github.com/LyStudios/OpenVkNetApi).

Originally created by Artem Shuba for VK.com, this fork is updated and maintained by **LeenzeryDev** with full support for **Windows 10**, **Windows 11** (`x64`, `x86`, native `ARM64`), and **Windows 10 Mobile / Lumia** (`ARM`, 1607+).

## Screenshots

### Desktop (Windows 10 / 11)
![Meridian for OpenVK UWP — Desktop](docs/screenshots/desktop.png)

### Mobile / Compact (Windows 10 Mobile / Lumia)
<p align="center">
  <img src="docs/screenshots/mobile.png" alt="Meridian for OpenVK UWP — Mobile" width="380" />
</p>

## Features
- **OpenVK Instance Switcher & 2FA**: Choose a preset or enter any custom OpenVK instance URL (default `https://openvk.org`) with 2FA support.
- **Downloads (Single & Bulk)**: Download individual tracks, playlists, albums, or your entire library with live progress banner and cancellation (on Windows 10 Mobile, files save directly to `Music\Meridian\...`).
- **Full Library Pagination**: Loads complete track lists, playlists, and catalogs without artificial item caps.
- **Deezer Discovery + OpenVK Fallback**: Explore charts, artists, albums, and covers via Deezer with automatic fallback to OpenVK data; **Last.FM** is used for scrobbling.
- **My Music, Friends & Communities**: Stream and manage audio, wall posts, newsfeed, lyrics, status broadcasting, and background playback.
- **Multi-Architecture Builds**: `x86`, `x64`, `ARM` (Win10 1607+ / Windows 10 Mobile), and native `ARM64` (Win10 1709+ / Win11 ARM64).

## Download & Installation
Prebuilt packages are published automatically in [**Releases**](https://github.com/LeenzeryDev/meridian-uwp-ovk/releases/latest) on every push to `master`:
- **`*-x86-x64-arm-sideload.zip`** / **`*_x86_x64_ARM.appxbundle`** — Windows 10 (1607+), Windows 11 (`x64`/`x86`), and Windows 10 Mobile (`ARM`).
- **`*-arm64-sideload.zip`** / **`*_ARM64.appxbundle`** — native Windows 10 (1709+) / Windows 11 `ARM64`.

### First-time sideload installation
1. Download the `*-sideload.zip` archive for your architecture, extract it, right-click `Install.ps1` → **Run with PowerShell** (automatically installs the `CN=LeenzeryDev` certificate, dependencies, and app).
2. Or install `Meridian_LeenzeryDev.cer` into **Local Machine → Trusted Root Certification Authorities** (or **Trusted People**), then open the `.appxbundle`.

## See Also
- [Meridian for OpenVK (WPF)](https://github.com/LyStudios/Meridian-OpenVK) — desktop version for Windows 7 SP1 – Windows 11.

## License
The source code is licensed under the [Apache License 2.0](LICENSE).
Copyright © Artem Shuba, LeenzeryDev 2011–2026.
