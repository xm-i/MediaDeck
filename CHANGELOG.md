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

## v2.1.0

### New Features
- Added the "Calendar" view, which shows your files by date (the month view shows a representative thumbnail and the number of files for each day, and the year view shows the number of files by color intensity; you can use the date taken, created, modified, or added)
- Added an installer version to GitHub Releases, which you install by running `Setup.exe` (the zip of the Portable version is still available)
- Added reading archives and PDFs one page at a time in the Web viewer (they open at the page you were last reading, and you can choose the page direction)
- Added browsing by folder, tag, and album, and narrowing down by rating or by the filters saved in the app, in the Web viewer
- Added photo slideshows and details such as date taken, tags, and rating to the Web viewer
- Added resuming videos in the Web viewer from where you left off in the app, along with playback speed and 10-second skip
- Added a list of the devices that recently used the Web viewer, and disconnecting them one by one (disconnecting is available when "Require a PIN" is on)

### Improvements
- Improved photos in the Web viewer so that they follow your finger as you swipe and can be zoomed by pinching or double-tapping, and made switching to the previous or next photo faster
- Improved the Web viewer to keep your search and filters after reloading, and to scroll the list to the last file you viewed when you close it
- Improved the Web viewer to stay signed in after the app restarts (you need to sign in again after 30 days without use)
- Improved the Web viewer to keep the PC from going to sleep automatically while you are viewing (can be turned off with "Keep the PC awake while viewing")
- Improved the app to save changes to tabs, search conditions, and settings automatically while it is running, so that they are less likely to be lost if the app closes unexpectedly
- Improved the default file extensions to scan for new installations by adding WebP, PSD, and the RAW formats of major cameras (if you are updating from an earlier version, add them to the file extensions to scan in Settings)
- Improved the Folder Manager to show the settings of the first folder as soon as you open it

### Bug Fixes
- Fixed issues with TIFF and camera RAW files where details such as date taken and camera could not be read, and where the dimensions or thumbnail were wrong or a read error occurred (use "Reanalyze" to correct files that are already registered, and regenerate their thumbnails separately)
- Fixed an issue in the Web viewer where you could not move on from the last file while more of the list was loading
- Fixed an issue in the Web viewer where loading was retried without a pause after the list failed to load

## v2.0.0

### New Features
- Added nine display languages: Simplified Chinese, Traditional Chinese, Korean, German, Spanish, French, Portuguese (Brazil), Russian, and Italian (11 languages in total, including Japanese and English)
- Added the "Web viewer", which lets you browse your library in the browser of a phone or tablet on the same LAN (connect with a QR code, search and sort, and watch videos that browsers cannot play by converting them; a PIN and HTTPS can also be set up)
- Added "Compare side by side", which shows 2 to 4 images together with zooming and panning kept in sync
- Added support for combining search conditions with OR and for excluding matches
- Added smart albums, which save your search conditions and show the latest results each time you open them
- Added parent tags (searching for a parent tag also finds files that have its child tags)
- Added a "Tag" list to the left pane, so you can search by a tag right away
- Added searching by details such as date taken, camera, and lens, and sorting and grouping by date taken and duration
- Added going back and forward through your search history with the mouse back/forward buttons or `Alt+←` / `Alt+→`
- Added rating with the number keys (`1`–`5` to rate, `0` for no rating)
- Added renaming files (`F2`), moving them within registered folders, and moving them to the Recycle Bin from within the app
- Added drag and drop for adding files to albums, tagging files, registering files from File Explorer, and passing files to other apps
- Added copying files and images from the context menu
- Added dragging a tab out into a new window or over to another window
- Added zooming and panning images, full screen (`F11`), moving to the previous or next file (`←` / `→`), and slideshows (`F5`) in the detail viewer
- Added turning the pages of PDFs and the images in archives one at a time in the detail viewer
- Added playback speed, 10-second skip, looping, repeating a section, and switching audio tracks and subtitles to the video player
- Added resuming videos of 5 minutes or longer from where you left off (can be turned off in Settings)
- Added silent previews that play when you hover over a video in the grid (can be turned off in Settings)
- Added "Play from thumbnail position" to the context menu of videos, which starts playback from the scene used for the thumbnail. For PDFs and archives, choose "Show from thumbnail page". External programs that accept a start position can be opened the same way (not available for thumbnails created in v1.2.0 or earlier; regenerate the thumbnail to use it)
- Added support for 7z and RAR archives (if you are updating from an earlier version, add them to the file extensions to scan in Settings)
- Added listing the files in the area shown on the map, and setting a location for files that have no location information (the location is saved only in the library, and your files are not changed)
- Added "Statistics", which shows counts and sizes by type, years taken, frequently used tags, and more
- Added "Maintenance", where you can back up and restore the database
- Added the "Log console", where you can check and copy the details of errors

### Improvements
- Changed the license from the MIT License to the GNU General Public License v3.0 (versions up to v1.2.0 remain under the MIT License)
- Changed how the library is stored (it is backed up and then updated automatically the first time you start the app; an updated library cannot be opened in v1.2.0 or earlier)
- Improved the layout so that the left and right panes can be hidden (`Ctrl+B` / `Ctrl+Shift+B`) and sorting, grouping, and filters stay available in narrow windows
- Improved windows to remember their position and size and restore them the next time they are opened
- Improved the detail pane to show totals, ranges, and the number of files for each value when multiple files are selected
- Improved the Duplicate File Finder so that you can compare thumbnails and details side by side and choose which files to keep
- Improved the search box to make conditions easier to tell apart and to accept file sizes with units, such as "400MB"
- Improved search results so that files inside folder groups are no longer listed one by one (you can switch this with "Show folder group contents")
- Improved bulk thumbnail regeneration to continue after you close the window and to recreate thumbnails from the same scene or page as the current ones (thumbnails created in v1.2.0 or earlier are recreated the same way as when the file was registered, even if you had chosen the scene or image yourself)
- Improved registration so that files that cannot be read are also added and marked with a read error
- Improved folder settings so that you can choose for each folder whether to scan it automatically on startup
- Improved the speed of loading lists, registering files, changing ratings in bulk, and showing files in the detail viewer, and reduced memory use
- Improved the progress display for background tasks and made them stop safely when you exit the app
- Improved keyboard-only operation and screen reader support, and added descriptions to items that were hard to understand
- Improved dates, numbers, file sizes, and the release notes in update notifications to match the display language

### Bug Fixes
- Fixed an issue in the Portable version where updating the app deleted your library data if the data folder was specified with a relative path such as `--base data`. This cannot be prevented when updating from v1.2.0, so before you update, exit the app and move the data folder inside the `current` folder (`current\data` for `--base data`) to the same location as `Update.exe`
- Fixed issues in the Portable version where the app could report a successful update even though it had failed, and where starting the app again while an update was pending forced the running app to close
- Fixed an issue where tabs opened after closing another tab were empty if you had any saved filters
- Fixed an issue where settings could be reset to their defaults if the settings file could not be read at startup
- Fixed an issue where a file with different content could be mistaken for a moved file, so that its tags and rating were attached to the wrong file
- Fixed issues where the app froze when you removed a search condition with `Backspace`, and where a number you typed became 0 when you pressed `Enter`
- Fixed an issue where searching or filtering for a rating of 0 did not find files without a rating
- Fixed an issue where files in subfolders were not found when you searched in a folder chosen from the search suggestions or in a folder directly under a drive
- Fixed an issue where videos and photos taken in portrait orientation could be registered as landscape (use "Reanalyze" to correct files that are already registered)
- Fixed issues where creating a tag whose name differed only in uppercase and lowercase letters caused an error, tagging failed when it overlapped with a change in another tab, and tag usage counts became outdated
- Fixed an issue where external program settings for folder groups were lost after restarting the app
- Fixed an issue where nothing was shown when an operation from the list failed
- Fixed issues where windows opened too small on high-scaling displays, rating stars were cut off in the list view, and the switch in the left pane was always shown in English
- Fixed an issue where memory use kept growing as you repeatedly searched or opened and closed windows such as Settings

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
