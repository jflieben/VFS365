# Changelog

## Unreleased

## 1.0.1

- Explorer no longer waits for a slow network (this could take 13 seconds per library). It shows what was cached. Does not apply to opening files.
- After unlocking, the libraries you used last are read for changes right away, so files open without that wait.
- Uploads while offline go within half a minute when reconnected (was 15 minutes).
- An upload is tried again every hour (was 15 minutes) if a library is full. A file too large is no longer retried.
- Fixed: unsaved changes were deleted at reboot when damaged (e.g. powercut). They are kept now, with a notification.
- Fixed: a second session of the same user with the same profile (FSLogix) could upload or delete the unsaved changes of the first. VFS365 now waits until the first session has stopped.
- Fixed: the VFS365 menu in Explorer could stop working until the next start.
- Admins: event 405 when unsaved changes couldn't be read back. The monitoring dashboard no longer breaks on a row with an odd user name.

## 1.0.0

- WinFsp 2025 replaced with WinFsp 2026. Fixes two vulnerabilities in WinFsp's driver (CVE-2026-3006, CVE-2026-7162) and several more, and deadlocks with renames and with cached writes under memory pressure.
- Fixed: PowerShell scripts and .NET programs that go through deep folder trees (`Get-ChildItem -Recurse`, `AllDirectories`) no longer fail halfway with "The network path was not found".
- Admins: VFS365 now needs WinFsp 2.2 or later. The setup takes care of it.
- A colleague's OneDrive can be added: "Add a library by link" (or `vfs365 pin`). VFS365 shows it in Shared with me as a folder named after them
- Fixed: OneDrive browser links (`onedrive.aspx?id=...`, `/my?id=...`) and OneDrive sharing links now work with "Add a library by link" and `PinnedLocations`.
- Admins: `*/personal/*` is no longer in the built-in `ExcludedSites` list. OneDrives still never come from auto detection; a colleague's shows only when the user or `PinnedLocations` adds it.

## 0.9.2

- `ExplorerSearch` `Allow`: limit a search past its budget instead of stopping and keep showing results. Skip further folders and notify the user. Explorer won't be able to read further folders for a few seconds (other process can).

## 0.9.1

- `ExplorerSearch` `Allow`: a search in Explorer may use half of `ApiBudgetPerMinute` (300 resource units, about 150 folders, by default) for folder listings; a deeper one is stopped with a notification. Shallow searches work as before.

## 0.9.0

- Details and columns: right-click a file or folder on the drive, VFS365, Details and columns. A window shows who made and last changed it, its size, versions, check-out and labels, and its SharePoint columns, which you can change there: text, numbers, dates, yes/no, choices, people and managed metadata, and the content type. Other columns (lookups, links, rich text) show their value and change in the browser. A notification about required columns opens this window too, and VFS365 keeps after it: closing the window with a required column empty asks first, the tray menu shows Details needed while files wait, and reminders come after 1, 3, 7 and 15 hours, until the details are filled in (here or in the browser).
- The tray menu shows Waiting files (N) while files wait to upload
- The tray menu has "Add a library by link", it shows on the drive after Restart
- The VFS365 menu in Explorer has Open library in browser and Recently deleted (the site's recycle bin page, where deleted items are restored).
- The tray says "can't reach Microsoft 365; showing what was last known" when the PC has a network but Microsoft 365 doesn't answer (a captive portal, a VPN that is down, a firewall); it said "up to date" before.
- An agent that hangs is ended and started again: the supervisor does so when a mounted agent gave no sign of life for 10 minutes (sleep doesn't count).
- Fixed: an Excel save that failed on the network (offline, a timeout) could delete the workbook from the library a little later, leaving it in neither version until the next save worked. The original now stays.
- Fixed: folders redirected into the drive stayed redirected after a crash when the next start couldn't mount; they now go back to their own location while VFS365 waits.
- Faster: the folder you work in is no longer read again at every use during the first minutes after a library is first opened, and an idle agent with many cached folders uses less processor time.
- Less memory during large copies, searches and backups
- The cache keeps at most 50,000 files, next to `CacheSizeMB`; the least recently used go first. A cache of very many small files took hundreds of MB of memory and seconds at every start.
- Throttling: an agent that is throttled again soon after its background work resumed now waits twice as long each time (15 minutes, 30, 60, up to 2 hours), and starts over after half an hour without throttling. After an outage of search, the next run no longer reads every site again.
- Admins: file and folder names no longer go into the Application event log (conflicts, waiting uploads, unsaved files at stop): paths show as `[path 1a2b3c4d]`, as other users of a multi-session host can read that log. `agent.log` in the user's profile has the names.
- Fixed: after a crash, changes that were still being written could end up in the file itself instead of in a "(recovered)" copy, when their first upload failed and VFS365 started once more.
- Fixed: when the disk holding unsaved changes was full, a write could leave the whole drive unable to save until VFS365 was restarted.
- Fixed: saving over a file (up to 10 MiB) in a library with a required column that is empty left the file checked out to you
- A file saved with an empty required column, also a new one, gets a notification that the library asks for more details; a click opens the details window. To know this, VFS365 reads what a library requires at the first write to it each day.
- Admins: VFS365 asks for other permissions: Graph `Sites.ReadWrite.All` (it replaces `Sites.Read.All`) and `TermStore.Read.All`, and SharePoint `AllSites.Write` (it replaces `AllSites.Read`), all delegated; consent again with the link in APP-REGISTRATION.md. Without them the drive works as before, and the details window can't list managed metadata terms.

## 0.8.2

- Policy `DefaultLibrarySites`: sites (by template e.g. `GROUP` for every Teams site or by using a URL pattern) where VFS365 should mount the default library directly instead of the root. So a Teams channel is one click away: `Sites\Finance\General` instead of `Sites\Finance\Documents\General`. Caveat: if a site has more libraries, they won't show. Off by default; turning it on moves these sites' paths. `vfs365 why` explains a library it hides.

## 0.8.1

- Fixed: an Explorer window that stopped answering (seen after sleep) crashed the agent through the search watcher, again at every restart, until the tray's Retry. That window is now skipped, and an unexpected error in the search watcher only stops the watcher, never the drive.

## 0.8.0

- Office files open as Microsoft 365 documents: Word, Excel or PowerPoint file open in its desktop app from Microsoft 365, with co-authoring and AutoSave. IF M365 doesn't answer, the file is new or VFS365 is offline, the file still opens. Office's own File > Open, keep opening the copy on the drive. File associations don't change, and another default app (e.g. LibreOffice) is respected.
- Policy `OfficeFiles`: `DesktopApp` (default), `Browser` (Office for the web) or `Local` (as before). Policy `OfficeFileTypes` (default `.docx .xlsx .pptx`; also macro-enabled and older formats, OneNote `.one`, Visio `.vsdx` `.vsdm`). Policy `OfficeMissing` (`Browser`, `Ask`, `Local`) for listed types no app on the PC opens. Uninstall and the logon cleanup remove the Explorer verb `VFS365.Open`.
- Saves by Word, Excel and other programs that save by renaming no longer overwrite a colleague's newer version
- A new file saved into a folder that was renamed or moved in Microsoft 365 before it uploaded now follows the folder
- A new file refused with "no access" is no longer retried every 15 minutes: it shows a problem icon
- Two programs listing the same large folder at once (Explorer and a copy or sync tool) could miss files or see one twice while the folder loaded or had just changed. Fixed.
- A read, write or folder listing that hit an unexpected error could hang that file for every program until the drive stopped; it now fails with an error.
- Folder listings that were read again or left the cache stayed in memory (hundreds of MB per user over a day in big folders); they are freed now.
- A folder opened by its full path right after a library was first used (address bar, Quick Access, a recent file, an Office dialog, a mapped letter) is kept current by the change feed
- Shared with me no longer re-checks every shared item at once each week: re-checks spread over the week, at most 100 items are looked up per run, and items that can't be found are tried again later instead of at every run.
- Users without a OneDrive (no licence, personal sites blocked) now get their SharePoint sites only
- A search in This PC, Home, Quick access or a local folder is left alone; it could be taken for a search in the VFS365 folder shown before and pull you back into the drive. The search watcher reads only the Explorer tab that navigated and releases what it reads.

## 0.7.3

- The tray menu no longer has Refresh. Discovery still runs at each start and daily, and folders stay current through the change feeds.
- Status icons in Explorer now show next to OneDrive: Explorer loads only 11 overlay handlers and OneDrive registers 7, so the fifth VFS365 handler (online only, the most common one) never loaded. There are four now: problem, uploading, online only and on this device. A file that is downloading shows online only. Explorer picks up the change after the next sign-in.

## 0.7.2

- Searching the drive uses Microsoft 365: a search in Explorer's search box on the drive no longer reads every folder from Microsoft 365 (which got whole tenants throttled). Once the words stop changing, VFS365 sends the window back to the folder and opens SharePoint search in the browser with the same words, limited to that folder, library or site; the browser comes to the front and a notification says the results are there. Filters SharePoint doesn't know (`kind:`, dates) are left out; `ext:` and `type:` become `filetype:`. Policy `ExplorerSearch`: `Browser` (default), `Stop` (only stop the search and say how to search instead) or `Allow` (Explorer reads the folders itself, as before).
- "Search in Microsoft 365" in the VFS365 menu on folders (it asks for the words; it also works in programs' Open and Save dialogs), and "Search Microsoft 365..." in the tray menu for everything.

## 0.7.1

- New default: `Scope` All, so the drive shows OneDrive and Sites (and Shared with me) at its root. Without a `Scope` policy, paths change from `M:\Finance\Documents` to `M:\Sites\Finance\Documents`, also in `DriveMappings`, `FolderRedirection` and paths apps remember. Set `Scope` to `SharePoint` to keep the earlier layout.
- A "Shared with me" folder at the root (Scope All): files and folders others shared with you by name. Shared folders work like library folders (read-only when you may only view them); shared files directly in it open read-only (Open in desktop app edits them in Microsoft 365). Files you only opened through an "anyone" or organisation link aren't listed. Policy `SharedWithMe` (default on). `vfs365 shared` lists what it shows.
- Windows 11: the VFS365 menu is in the first right-click menu instead of under "Show more options", and only on the drive's files and folders. Signed releases only: a small package gives the menu its identity and each user's agent registers it at start.
- Status icons in Explorer on the drive's files: online only, on this device, uploading, downloading, or a problem. Folders show uploading or a problem when a file in them does. Policy `OverlayIcons` (default on) turns them off.

## 0.7.0

Result of a performance review, and new tools for users, helpdesks and admins.

New
- Right-click a file or folder on the drive for a VFS365 menu (Windows 11: Show more options): Open in browser, Open in desktop app (Word, Excel and PowerPoint edit the copy in Microsoft 365, so co-authoring works), Copy link (for people who already have access; no sharing link is made), Version history and Share in browser.
- Conflict copies name who saved the other version and when. On a conflict copy the menu offers Keep this version (it becomes a new version of the original; the colleague's save stays in its history) and Compare.
- `vfs365 support-bundle` and Collect diagnostics in the tray: one zip with logs, settings, discovery and drive state for the helpdesk, kept on the PC. Tokens, keys and SAS signatures are removed; cached content never goes in.
- `vfs365 health [--json] [--all-users]` with exit codes, and Intune Remediations scripts in `deploy/intune`.
- `vfs365 why <link or name> [--check]` explains why a site or library shows on the drive or not.
- Events in the Windows Application log (source VFS365) for sign-in problems, security warnings, conflicts, waiting changes, setting problems, crashes and throttling, for Defender, Sentinel or Splunk. The installer registers the source.
- Monitoring: a Headroom tab shows how close the tenant runs to SharePoint's per-app limits and how many more users fit; statistics rows carry RU per hour and the busiest minute.

Faster
- Opening, creating and deleting files no longer waits while another file's slow operation runs, and reads of files still downloading no longer hold up the rest of the drive.
- A download's final rename and a folder rename over files still uploading return at once; the uploads go on. Word and Excel saves still wait for their upload, on purpose.
- Uploads use larger parts on fast connections; folders with many items list, refresh and delete with far fewer requests; push notifications for libraries nobody looks at cost no reads.
- The monitoring dashboard loads and refreshes with fewer requests and much less memory, and draws nothing in a hidden tab.

Saving and data safety
- An upload whose answer got lost is found by its hash and never becomes a conflict copy or a second upload.
- A delete never takes a colleague's newer version along.
- A file several programs write at once uploads when the last one closes it.
- Sites and libraries with the same title keep their folder names whatever order discovery finds them in.
- Uninstalling, or a crash before the drive mounted, puts redirected Windows folders back.

Reliability
- Sign-in calls that Windows doesn't answer give up after 30 seconds; problems no sign-in window solves are shown once and retried later.
- Offline, files and folders opened before answer at once instead of after a timeout.
- Empty new files upload at their close, not at unmount.

## 0.6.1

- Monitoring in one step: a Deploy to Azure button (README, Setting up monitoring) creates the storage account and tables, hosts the dashboard on the account's static website with CORS for that address only, and hands out the devices' `MonitoringUrl` and a ready dashboard link. Deploying again renews both.

## 0.6.0

- Folder redirection (policy `FolderRedirection`): Decide if Windows' user folders (Desktop, Documents, Downloads, Pictures and the others, or any known folder by ID) move into VFS365 while the drive is mounted, and back at unmount. Paths take environment variables, `%UPN%` and `%UPNNAME%`, and wildcards (`Sites\Project*\Documents`); missing folders are made inside the library; `|move` moves the local content in. Folders moved by something else (OneDrive's folder backup, a Folder Redirection policy) are left alone and reported.
- Drive letters for folders (policy `DriveMappings`): `Z:=Sites\Finance\Documents|Finance` gives a library or folder a letter of its own, as OneDriveMapper did, with the same placeholders and wildcards. A letter still held or remembered by a SharePoint WebDAV mapping (OneDriveMapper, `net use`) is taken over. The network provider reports these letters to Explorer as connected.

## 0.5.1

- The installer runs its machine steps without console windows and not on a repair; a rebuilt release of the same version replaces the installed one.

## 0.5.0

Result of a second full review of the code, and a new sign-in.

Sign-in
- VFS365 signs in through Windows' own Web Account Manager, called directly. Microsoft's authentication library and its broker runtime (msalruntime.dll, which may not be redistributed) are no longer included. Sign-in works as before: silently with the Windows account, a window only from Sign in in the tray or at the start. `vfs365 whoami --sign-in` shows the sign-in window, to test it.
- With the tray icon off (TrayIcon 0), a needed sign-in opens the window by itself, once per problem.

Saving and data safety
- After your own save, a colleague's later version is no longer hidden for an hour; your next save builds on what you read, or ends in a conflict copy.
- Files named like temp files (starting with ~, ending in .tmp, or 8 digits such as 20261024) save like any other file when they exist in Microsoft 365, and new ones upload when still there 5 minutes after their close. Before, their saves stayed on the PC and were lost at the next start. Office's own temp and lock files still never upload.
- A cached file keeps the length it was served with, also after a restart: Office files that SharePoint added properties to no longer show as damaged.
- A folder renamed elsewhere is noticed even when only a folder below it was opened, so opens and saves can't land in the renamed folder.
- A file opened after the drive was idle, after sleep or right after a start is the version now in Microsoft 365.
- Renaming or moving a folder takes files still waiting to upload along.
- Word saves of a file with changes not uploaded yet, and backup copies made during a save, can no longer delete or move the saved document.
- A metadata change in SharePoint (a column, a label, a flow) no longer turns a save into a conflict copy.
- After a crash, changes that were still being written upload as a "(recovered)" copy next to the file instead of into it.
- A download no longer mixes two versions when a colleague saves the same size meanwhile.
- When Microsoft 365 can't be reached, files and folders opened before keep opening.

Reliability
- A connection that stops answering no longer hangs the drive, folder listings, change checks, discovery or downloads: they fail after a minute without progress and are tried again. Slow connections finish their uploads: parts get smaller and resume where they stopped.
- A failed or incomplete library search no longer leaves the drive without SharePoint libraries for a day; it is tried again within the hour, within minutes on a first start. A start after an interrupted first start reads the libraries at once.
- Deleting many files no longer holds up saving: deletes run in the background.
- The agent restarts after any unexpected exit; when it gives up, a tray icon offers Retry and Show log.
- Notifications: at most one per kind a minute. Refused deletes say why in plain words.
- Policy values written as text (yes, on, enabled) or as QWORD are read; unreadable ones keep the default and are named in the log.

API use
- Library details are checked weekly instead of every two days. Change checks slow down in busy libraries, push reconnects are spread out, and a folder loading in the background is served first when someone waits for it.

Security
- The network provider no longer asks the network about \\VFS365 when the drive isn't mounted. DEPLOYMENT.md explains how to keep that name from resolving on the network; the agent warns (log and monitoring) when it does.
- The agent refuses a monitoring SAS that can read, change or delete rows, since every user can read it from the policy. Add-only SASes keep working.
- The installer runs its machine steps without console windows and not on a repair; a rebuilt release of the same version replaces the installed one.
- Uninstall cleans up very deep folder trees and does the machine-wide steps first; stopping agents signals only each session's own agent.
- Releases are built and signed in separate jobs, only from main, and every signature is checked before publishing.

Monitoring
- Statistics are sent as the device they were used on (pooled AVD with roaming profiles), get a random row key, and are retried for a week. Changes to MonitoringUrl and MonitoringDetail apply without a restart.
- Dashboard: changing the connection or period during a load no longer mixes data; today's throttling counts; the last 3 days are marked as still arriving; keyboard access and contrast are better; duplicate rows are left out. The dashboard's SAS needs only Read. Opened from disk, it no longer stores the SAS beyond the tab.

## 0.4.2 (2026-10-22)

- Signed binaries!

## 0.4.1 (2026-10-15)

- Monitoring: a day's statistics carry the signed-in account and the version of that day. Before, an agent that sent them before its first sign-in of the day (statistics go out 1 to 15 minutes after the start) left the account out, and after an update the old day was labelled with the new version.
- Throttling is reported per episode (from the first throttled response until 2 quiet minutes): when it started and ended, how many responses, how long requests were held back, and whether it hit SharePoint or Graph, background work or user actions. The log gets the same line.
- Dashboard: a Throttling tab shows who got throttled, when and how much: episodes with exact times (agents from 0.4.1), or per user per day from the daily statistics. The Throttled tile opens it, the insight names the users most affected, and user and device details list their throttling. Throttling rows are not counted as errors.
- Dashboard: a PC rebuilt from an image (AVD hosts get a new Windows installation, and with it a new machine ID) counts as one device, found by its name; its details list the installations. Charts and totals start at the first report when monitoring began within the period, and errors are compared with the period before only when there was one. Yesterday's statistics, which devices send during today, show lighter and "still arriving". A host that reports two versions on one day counts as the newer. Insights name the user behind most reports and explain a cancelled sign-in, and a note counts statistics that came without the signed-in account.

## 0.4.0 (2026-10-12)

Result of a full review of the code (security, data safety, reliability, API use, user experience).

Saving and data safety
- A save that fails for any reason, sign-in problems included, is retried with back-off until it uploads; you are told once. Before, some failures (a file deleted in Microsoft 365 meanwhile, no access, sign-in needed) were never retried.
- A file deleted in Microsoft 365 while you edited it is saved again under its own name, or as a conflict copy when the name is taken meanwhile. Conflict copies get unique names (seconds, and a number when needed).
- A file that can't be deleted in Microsoft 365 (locked, or you may edit but not delete it) shows again with a notification. Before, it held up every other pending upload until the agent stopped.
- A program that keeps a file open after a conflict copy keeps writing into the copy, never into the colleague's version; reads after a save show the saved content.
- A file changed in Microsoft 365 while it was being read is no longer stored as a mix of two versions; the read fails once and opening it again gives the new version.
- A folder renamed, moved or deleted elsewhere is noticed even when its parent folder was never opened, so saves and deletes can't land in the wrong folder. Changes made elsewhere while a large folder is being read are no longer missed.
- Unsaved changes are flushed to disk before a close returns, and programs that flush a file get it written to disk. After a crash, files that had already uploaded are not uploaded again as conflict copies.
- Saves and other changes are no longer repeated automatically after a server error, which could make false conflict copies.
- Deleting a temp copy during a Word save can no longer delete the saved document.

Security
- Uninstall no longer follows links (junctions) in user profiles when it removes cached data as SYSTEM; links and folders owned by another account are skipped and named in the uninstall log. Before, a user could make the uninstall delete files elsewhere.
- Multi-session hosts: other users' requests to someone's drive are refused before the drive looks anything up; VFS365 doesn't start, warns and reports when another user's drive holds `\\VFS365\<user>`, and typed `\\VFS365` paths only resolve to your own drive; other users can no longer block or stop someone's drive through its stop signal.
- Sign-in tokens are only sent over https to Microsoft Graph and the tenant's own SharePoint addresses.
- Cached content is encrypted and authenticated per block with a random key stream per file; a damaged cache file is downloaded again. The cache is emptied once after this update.
- Releases carry build provenance attestations and can be code signed; build dependencies and GitHub Actions are pinned.

The drive no longer disappears or hangs
- VFS365 no longer opens a sign-in window by itself while it runs, and files no longer wait behind one. When a sign-in is needed the tray says so: click the notification or choose Sign in.
- Without network or sign-in at the first start, VFS365 waits and tries again by itself, and the tray says what it waits for. Other start problems keep the tray icon with the cause, Retry and Show log.
- A drive letter that is in use or not valid no longer stops the drive: it starts without a letter, and the tray says why. `M`, `m`, `M:` and `M:\` all work.
- Restart from the tray waits for pending uploads, however long they take. A cancelled shutdown keeps the drive; while changes upload, Windows shows why VFS365 delays the shutdown.
- Upgrades start VFS365 again right away for every signed-in user. New Start menu entry "VFS365" to start it again after it was closed.
- Opening or saving a large file no longer holds up other files and folders on the drive.
- Programs that read files in many places at once (databases, CAD, mail archives) no longer pause for 30 seconds or more. A download that failed is tried again by the next open.
- Fixed a rare hang of the whole drive when opening an empty file while the cache was full.
- The agent keeps memory in check when a backup or search tool walks a very large library, and the cache stays within `CacheSizeMB`.

Fewer Microsoft 365 calls
- Discovery reads all document libraries of a site with one request instead of one per library, and spreads the 48-hour re-checks over several days.
- A library missing from one search run stays until it is missing twice in a row, so a hiccup in SharePoint Search no longer empties its cached files. Search pages through results in a stable order, no longer returns colleagues' OneDrive libraries, and covers every geo of a multi-geo tenant.
- Libraries are discovered again daily while the PC stays signed in. Hidden libraries that are made visible again show up within two days. Pinned links that point to nothing are checked once every two days.
- After Microsoft throttles, all background work (discovery, refreshes, change checks, loading ahead) waits `ThrottlePauseMinutes`; what you open and save goes on as soon as Microsoft allows. Waits vary a little per device and queued requests resume gradually, so a tenant's devices don't all come back at once.
- Folders known from the last session are trusted for a day, change checks slow down while nothing changes, a library only glanced at in Explorer gets no change checks, push notifications are combined per library, opening many files of one folder lists the folder once, and downloads need one call less.

Tray and notifications
- Notifications are combined ("27 files are waiting to upload: offline") and give plain causes. New `NotifyUploads` policy mutes "Uploaded".
- The tray shows offline and throttled states, has access keys, opens from the keyboard, opens one Explorer window per double-click, and shows when Refresh works again in the item itself. Refresh says when it failed, and a failed refresh doesn't use up the daily one.
- The tray, its notifications and the Refresh hint are in Dutch on Dutch Windows.
- OneDrive-only drives start without the network from the second start on.

Monitoring and log
- New `MonitoringDetail` policy: `NoPaths` keeps file and folder paths out of error reports.
- Statistics that couldn't be sent are kept and sent later, and time asleep no longer counts as running. A device where VFS365 stopped restarting after repeated crashes reports it, and crash details are read correctly on non-English Windows. The dashboard warns about both and removes `#connect=` from the address bar.
- The log no longer loses lines during a restart. It records sleep and resume, network changes, the signed-in account, and values outside their range. Policy changes are noticed and apply after Restart.
- `vfs365 signout` waits until pending uploads finish before removing local data.

Installer and policy
- The x64 package refuses to install on ARM64 devices and points to the arm64 package.
- Navigation pane entries of users who were signed out during an uninstall are removed at their next sign-in.
- The `DriveLetter` policy template no longer suggests `M` (the default is `None`).

## 0.3.2  (2026-10-09)

- Sites by template: the new `IncludedSiteTemplates` and `ExcludedSiteTemplates` policies show or hide libraries by their site's template, for example only `GROUP` (team sites with a Microsoft 365 group, Teams) or everything but `TEAMCHANNEL` (private and shared channel sites). The template comes with the search results, so it costs no extra calls. `vfs365 discover` shows each library's template.
- Fixed: excluding sites by policy now takes effect even when it hides more than 40% of the libraries. Before, discovery's safety check (nothing is hidden when the set shrinks that much, against search hiccups) kept them all visible.

## 0.3.1  (2026-10-08)

- Downloads: a file that Microsoft 365 serves with another length than it lists (changed since the folder was listed, or an Office file SharePoint writes library properties into) no longer fails three times with "Unable to read beyond the end of the stream", and a longer one is no longer cut off without notice. The read fails once, the drive takes the length served, and opening the file again works; the log names the file.
- Downloads that break off are tried again after 1 and 2 s. Only when all three attempts fail is the error logged, now with the file's path, and reported to monitoring.

## 0.3.0 (2026-10-08)

- Fewer calls at sign-in, spread over time: when the libraries of the last session are less than a week old, the drive shows them at once and discovery waits a random 5 to 90 minutes, so a tenant's morning sign-ins don't all discover at the same moment. Library details are then read again only for libraries checked more than 48 hours ago (each library by its own age; before, all of them every 24 hours). A first start, or a state older than a week, discovers right away.
- Tray: Refresh reads all libraries and folders again (folders as they are opened). It works once a day, and only when the libraries were read more than an hour ago; when it is greyed out, pointing at it says why and when it works again.
- Log: every sign-in starts a new `agent.log`, which begins with the settings that differ from the defaults and where each comes from (computer or user policy, marked Intune when Intune set it, or the config file). Earlier sign-ins move to `logs\`, kept for 7 days (at most 50 files); a log that reaches 10 MB continues in a new file. A restart from the tray keeps writing to the same log.
- `vfs365 settings` shows every setting with its source.
- Stability: `vfs365-agent.exe` now watches the agent and starts it again within seconds when it crashes (at most 3 times in 15 minutes), so the drive comes back without a new sign-in. The log says what Windows recorded about the crash (faulting module, exception, stack), and monitoring reports it.
- Drive letter checks: at the start and every 5 minutes the agent checks what Windows tells Explorer about its drive letter, and logs when something is off, with the cause and the fix: a remembered mapping to another share on the same letter, no network provider reporting the letter (WinFsp.Np missing from the provider order), the letter removed by another tool, or VFS365.Np missing (typed `\\VFS365` paths).
- Refresh in the tray shows one notification when it is done (the status reads "refreshing" meanwhile).
- Monitoring: daily statistics split the time waited for the API budget into user actions (`BudgetWaitForegroundSeconds`) and background work (`BudgetWaitBackgroundSeconds`); `BudgetWaitSeconds` stays the total. The log line at unmount shows both.
- Monitoring dashboard: `vfs365-monitoring.html`, one file that shows the monitoring tables in a browser: what needs attention, trends per day (including what users and background work waited for, with an explanation), devices, users, errors grouped by cause and installs, with details per row. It reads with a Read and List SAS, refreshes on a schedule and explains SAS and CORS problems. See DEPLOYMENT.md.

## 0.2.0 (2026-10-07)

- Libraries that SharePoint keeps read-only for a while (maintenance, a site or geo move: `403 serviceReadOnly`, "Database Is Read Only"): the change check no longer retries every 20 s and logs every attempt. It backs off from 1 to 30 minutes, logs the problem once in plain words and logs again when it works; folders are read again when opened meanwhile. Saves into such a library wait and retry (shown as waiting in the tray) instead of failing.
- Uploads and deletes that fail for a passing reason retry less often over time: 30 s, then twice as long each time, up to 15 minutes.
- Change feed log lines name the library's path, not just its drive ID.

## 0.1.9 (2026-10-07)

- Copying many small files to the drive is much faster: new files upload right after their close, four at a time, instead of the close waiting for each upload (new `BackgroundUploads` policy, on by default). 300 small files: the copy takes 3 s instead of 171 s, and all are uploaded after 29 s, with half the requests. Saves into existing files still upload before the close returns.
- Copying many small files out of the drive is faster: the next small files of the folder are downloaded ahead, eight at most (new `ReadAheadFiles` policy). 300 small files with nothing cached: 21 s instead of 115 s, same number of requests.
- Apps that write a file in small pieces, or open, append and close it again and again (log files), no longer upload the whole file on every close: a file closed again within 30 s of its last upload uploads once at the end of that time (new `RepeatSaveSeconds` policy). 50 appends to a log: 5 requests instead of 52.
- Uploads of different files no longer wait for each other, and a large upload no longer holds up work on other files.
- Files created in a folder the drive just made need no lookups.
- Antivirus guidance in DEPLOYMENT.md: what Microsoft Defender scans on the drive, and the only exclusion worth considering.
- Source repository ready for GitHub: releases are built by GitHub Actions when `VERSION` changes, contribution and support guidelines (support is provided by JSolve B.V., see SUPPORT.md).

## 0.1.8 (2026-10-07)

- Monitoring: with the new `MonitoringUrl` policy (a table service SAS URL), errors, daily usage statistics and installs, updates and uninstalls go to your own Azure table storage. Best effort, never retried; off by default. See DEPLOYMENT.md.
- API use set by policy: `ApiBudgetPerMinute` (default 600 resource units per user per minute; background work only uses the second half), `ThrottlePauseMinutes` (default 15) and `WalkPrefetchFolders` (default 10).
- Tree walks load at most 10 folders ahead of the app, in the app's own order (depth-first or breadth-first), so a walk that stops early wastes at most 10 listings. Opening many folders side by side (Explorer drawing folder thumbnails) no longer counts as a walk. The log reports per walk how many folders were loaded ahead and used.
- Guest (B2B) accounts and accounts from another tenant are refused with a clear message: VFS365 works with member accounts in their own tenant.
- Drive letter only: with `NavigationPane` off, a navigation pane entry left by an earlier run is removed. The policy texts explain the drive-letter-only setup.
- The log line at unmount shows resource units, throttling and time waited for the budget.

## 0.1.7 (2026-10-07)

- Tray: new icons that follow the taskbar theme, with an amber or red dot for waiting uploads and problems. The menu has Show files (opens VFS365; it opened OneDrive before), Show log, Restart, Help (new `HelpUrl` policy, default https://jsolve.nl) and the JSolve website.
- Changes made in the browser or elsewhere show faster: libraries used in the last 2 minutes check for changes every 20 s (new `ChangeCheckSeconds` policy). The check pauses after any throttling.
- Tree walks (copying, searching or backing up a folder tree) list the folders ahead: 1,210 folders in 115 s instead of 255 s, with no extra calls.
- Pinned locations: the new `PinnedLocations` policy and `vfs365 pin <url>` show sites and libraries that search doesn't find, such as the root site and sites with Restricted Content Discovery.
- Multi-user database files (Access, QuickBooks, SQLite) can be made read-only or blocked with the new `DatabaseFiles` policy. The default is unchanged (allowed).
- Conditional Access changes apply within minutes (CAE claims challenges).
- Fixed: a memory-mapped file that was changed and then closed now uploads. Before, the change waited until the next start.
- The log starts with a line naming JSolve.

## 0.1.6 (2026-10-06)

- Faster start: the drive mounts at once with the libraries and folders of the last session; discovery runs in the background and reuses library details for a day (1 call instead of about 90).
- Changes made elsewhere show up by themselves: a change feed per library in use (delta plus push notifications) updates open Explorer windows and apps watching a folder, and cached folders aren't listed again.
- Big folders show their first entries while the rest loads (0.4 s instead of 1.9 s for 7,733 items).
- Cache encrypted with a per-user key, limited by the new `CacheSizeMB` policy (default 2 GB), and wiped on sign-out, another account or tenant, and Intune unenrollment. The first start of this version removes the old, unencrypted cache.
- Tray icon with status and notifications for conflict copies, waiting uploads and sign-in problems (`TrayIcon` policy).
- New commands: `signout`, `inspect`, `put`, `watch`, `discover --audit`, `discover --full`.

## 0.1.5 (2026-10-06)

- Network provider `vfs365np.dll`: `\\VFS365\...` paths typed or pasted into Explorer, file dialogs or Run open (they failed before, while browsing worked).
- `vfs365.exe machine-setup` puts it in Windows' provider order; uninstall takes it out again.

## 0.1.4 (2026-10-06)

- Multi-session hosts (AVD): the UNC path is now `\\VFS365\<user>`, so concurrent users each mount their own volume. Before, the second user of a tenant on a host failed with `0x80070050`.
- A clear error when the UNC path is already in use.
- Explorer drive names left by older versions are removed.

## 0.1.3 (2026-10-06)

- No app registration needed: JSolve's multi-tenant app is the default `ClientId`; an admin consents once per tenant. Consent errors log the consent link.
- New defaults: `Scope` SharePoint, `DriveLetter` None.

## 0.1.2 (2026-10-06)

- GPLv3. Setup programs per architecture that install WinFsp (bundled, unmodified) and VFS365.
- Uninstall stops every user's agent cleanly, removes per-user caches and Explorer entries, and keeps unsaved changes.
- Agents remove their navigation pane entry at logoff.
- `vfs365.exe about` and `machine-stop`.

## 0.1.1 (2026-10-06)

First release build: x64 and ARM64 MSIs with policy templates.

- Microsoft 365 as a drive and a navigation pane entry: OneDrive and SharePoint libraries, discovered per user (M365AutoLink's method).
- Reads stream; saves upload into the original item (write-through), large copies upload while they are written; unsaved changes survive a crash.
- Settings by policy: drive letter (or none), name, OneDrive or SharePoint only, site filters, navigation pane.
