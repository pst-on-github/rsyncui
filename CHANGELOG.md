# Changelog

All notable changes to this app are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow
[Semantic Versioning](https://semver.org/): MAJOR for incompatible changes (e.g. settings that no longer load),
MINOR for new features, PATCH for bug fixes.

## [Unreleased]

## [0.1.0] - 2026-12-09

### Added
- Avalonia front end for `rsync` on .NET 11: source, destination, name filter, rsync path.
- Options: include subfolders, skip Mac metadata, only newer files, compare by size only, mirror.
- Preview (dry run) and Sync, live command line, cancellable runs.
- Per-file reason and size in the log (`>f+++++++ new`, `>f..t.... time differs`, ...).
- Overall progress (files and bytes) based on a pre-scan, next to the per-file progress.
- Last 3 sources, destinations and filters remembered between runs.
- Log search (⌘F, Enter / Shift+Enter) and navigation between error lines.
- App icon.
- Version shown in the window title; `tools/bump-version.sh` to change it.
- `tools/make-app.sh` builds a self-contained `rsync UI.app` and installs it to /Applications.

### Fixed
- `~` in paths is expanded instead of creating a folder named `~`.
