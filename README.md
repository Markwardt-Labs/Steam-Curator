# SteamCurator

[![Release](https://img.shields.io/github/v/release/Markwardt-Labs/Steam-Curator)](https://github.com/Markwardt-Labs/Steam-Curator/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Build](https://github.com/Markwardt-Labs/Steam-Curator/actions/workflows/build.yml/badge.svg)](https://github.com/Markwardt-Labs/Steam-Curator/actions/workflows/build.yml)
[![Coverage](.github/badges/badge_linecoverage.svg)](.github/badges/badge_linecoverage.svg)

SteamCurator is a C#/.NET 10 desktop app for sorting through Steam games. Sign in to browse your library, your
tracked games and the whole store, filter by status, play type, appraisal, rating, release date, price and tags, sort
them, save sets of filters as views, read about a game and its user reviews, see its trailers and screenshots,
track it as a priority or on the backburner, which wishlists it unless you own it, and give it tags of your own. Appraise games from `Favorite` to `Hate`, which ignores the ones you dislike, dismiss the ones that do not interest you, appraised or not, and get recommendations
based on the ones you like best. With your own Claude or Codex subscription, an AI can describe games in far finer
detail than store tags, to order recommendations and filter by. It is built on
[Avalonia](https://avaloniaui.net) and [SteamKit2](https://github.com/SteamRE/SteamKit). It keeps you signed
in until you sign out, without ever saving your password, and saves what it has read so that it shows at once the
next time. Its look follows the Steam client, but it is not
affiliated with Valve. Licenses of redistributed components are in
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Requirements

- Windows 10/11, 64-bit, or Linux, x86-64 (glibc-based distro). No separate .NET runtime install
  needed - the executable is self-contained.
- On Linux, an X11 or XWayland desktop.
- Internet access to Steam, and a Steam account.
- To have games described by AI, the [Claude Code](https://claude.com/claude-code) or Codex command line tool,
  signed in. Without it everything else works.
- To play trailers and the animations in descriptions, [GStreamer](https://gstreamer.freedesktop.org) 1.x, which
  is not included. Without it everything else works.
  - Ubuntu: `sudo apt install gstreamer1.0-plugins-good gstreamer1.0-libav` (GStreamer older than 1.22 also needs
    `gstreamer1.0-plugins-bad`).
  - Windows: the 64-bit MSVC runtime installer, with the complete installation.

## Installing

Download the executable for your platform from the latest
[Release](https://github.com/Markwardt-Labs/Steam-Curator/releases/latest):

- **Windows** - download `Markwardt.SteamCurator.exe` and run it.
- **Linux** - download `Markwardt.SteamCurator`, mark it executable
  (`chmod +x Markwardt.SteamCurator`), and run it.

## Documentation

| Doc | Covers |
| --- | --- |
| [Docs/Api.md](Docs/Api.md) | Design and flow of the types behind the UI |
| [Docs/Usage.md](Docs/Usage.md) | Signing in and browsing games |
| [Docs/Architecture.md](Docs/Architecture.md) | Design decisions |
| [Docs/Components/SteamStore.md](Docs/Components/SteamStore.md) | Where store and account data come from |
| [Docs/Components/Recommendations.md](Docs/Components/Recommendations.md) | How recommendations are chosen and ranked |
| [Docs/Components/Descriptors.md](Docs/Components/Descriptors.md) | How an AI describes games and what that changes |
| [Docs/Components/Descriptions.md](Docs/Components/Descriptions.md) | How store descriptions are read and shown |
| [Docs/Components/Storage.md](Docs/Components/Storage.md) | What is saved of an account, and how |
| [Docs/Project.md](Docs/Project.md) | Scripts, publishing and CI |
