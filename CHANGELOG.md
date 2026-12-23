# Changelog

<p align="center">
  <b>English</b> ・
  <a href="docs/changelog/CHANGELOG.ja.md">日本語</a> ・
  <a href="docs/changelog/CHANGELOG.zh-Hans.md">简体中文</a> ・
  <a href="docs/changelog/CHANGELOG.zh-Hant.md">繁體中文</a> ・
  <a href="docs/changelog/CHANGELOG.ko.md">한국어</a> ・
  <a href="docs/changelog/CHANGELOG.de.md">Deutsch</a> ・
  <a href="docs/changelog/CHANGELOG.es.md">Español</a> ・
  <a href="docs/changelog/CHANGELOG.fr.md">Français</a> ・
  <a href="docs/changelog/CHANGELOG.pt-BR.md">Português (Brasil)</a> ・
  <a href="docs/changelog/CHANGELOG.ru.md">Русский</a> ・
  <a href="docs/changelog/CHANGELOG.it.md">Italiano</a>
</p>

## v1.2.0

### New Features
- Added grouping view for media items with a collapsible table-of-contents panel and floating jump button, including finer grouping by resolution and file size
- Added in-app self-update support for both Portable and Microsoft Store versions, including periodic update checks, skipping a version, and notifications for update results
- Added keyboard shortcuts for common actions (`Enter` to open, `Delete` to remove from database, `Ctrl+F` to focus search, `Ctrl+T` to open a new tab, `Ctrl+W` to close a tab)
- Added support for choosing the app accent color in Settings
- Added support for high-resolution (original-size) thumbnail generation and bulk thumbnail generation across multiple media types
- Added support for reordering filter, sort, and grouping presets
- Added an option to disable the tab close button
- Added volume and mute state persistence for video playback
- Added saving and restoring of folder and album tree expanded states per tab

### Improvements
- Redesigned the main window and UI for a cleaner, more consistent Fluent experience: integrated tabs into the title bar, consolidated the menu into a single button, unified toolbar placement for sort/group/filter controls, and refined the detail pane, list view, grid cards, status bar, folder tree, tags, and settings screens
- Unified saving behavior across settings, detail pane, and filter/sort/group management to apply and save changes automatically
- Added empty-state displays when search returns no results and unified missing-file displays across viewers
- Improved keyboard navigation, screen-reader accessibility, and high-contrast theme visibility
- Added English labels alongside Japanese along the path to Language settings so it is easy to find regardless of the display language
- Improved performance, memory usage, and responsiveness during startup, shutdown, image registration, map pin clustering, and folder tree updates
- Prioritized file registration, metadata updates, and user-initiated file sync actions over background scans and duplicate-check hash calculations
- Improved reliability and data protection: added automatic database backup before upgrades, safer saving and recovery of settings/state files, automatic cleanup of unused thumbnail files, and visible error notifications when operations fail
- Disabled log attachment by default in feedback submission and masked usernames in attached log paths
- Added a minimum window size

### Bug Fixes
- Fixed an issue where changing the display language required restarting more than once for some text to update
- Fixed an issue where folder tree items collapsed when the file list refreshed
- Fixed issues with video and image metadata parsing, PDF thumbnail aspect ratios and unreadable PDFs, and unresponsive video processing stalling registration
- Fixed issues where newly created tags were not applied to selected files, detail pane tags became stale, or pressing Enter in tag input triggered duplicate additions
- Fixed issues with grouping order and items remaining in outdated groups after edits, as well as duplicate or missing items when loading more results
- Fixed issues with duplicate file detection accuracy, album rename/delete not updating search conditions, and duplicate sort keys or tag names
- Fixed issues with folder monitoring recovery after drive disconnects or errors, nested folder scan indicators, and folder scan failures interrupting remaining folders
- Fixed issues with map pins across the international date line, crashes when opening inaccessible files or closing settings while editing, empty windows on relaunch or closing the last tab, and various other stability and localization issues

## v1.1.1

### New Features
- Added update notifications when a new version is available
- Added support for renaming and deleting albums

### Improvements
- Improved performance during startup, search, tag management, and video player initialization for smoother operation
- Improved the UI and usability of sort selection, sort/filter management, context menus, and file change detection
- Made tag names copyable
- Added guidance to open Folder Manager when no media is registered, and the album creation window when no albums exist

### Bug Fixes
- Fixed an issue where folder changes were falsely detected on startup, causing unnecessary updates

## Older versions

The notes for v1.1.0 and earlier are available in [Japanese](docs/changelog/CHANGELOG.ja.md) only.
