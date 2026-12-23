FRONTIER 3.0
A local Story mod manager and launcher for Red Dead Redemption 2
Windows x64  /  English  /  Build 3.0.0.2

GET STARTED

1. Save Frontier-3.0.exe outside your game and its .StoryVault. If you have
   a ZIP, extract it first. Close older launchers and run the new EXE.
   The app uses .NET Framework 4.8 and does not need Python or an installer.
   Use a writable local game folder on a fixed drive. You also need write
   access to its parent. This build is unsigned. Only use trusted downloads.

2. Back up your mods, saves and any existing vault. Exit RDR2, close external
   mod tools and wait for all store updates to finish. Use one switcher at
   a time. For a new Online setup, start with an unmodified installation
   verified through your store. Check for extra files separately.

3. Pick the detected installation or browse to RDR2.exe. If you have an
   existing switcher, you can select installation.json. Connect profile
   reuses a compatible vault. Check files before your first launch.

4. On a new installation, select the store that owns your copy.
   Steam opens game 1174180. Rockstar uses PlayRDR2.exe. Epic needs the
   RDR2 desktop .url shortcut created from your library. Prepare only
   switches the files without opening a store. Start the game yourself.

5. Scan and review the proposed moves. Park moves the entire selected file
   or folder into Story Mods. Keep leaves the item in the game in both
   modes. Suggestions use filenames. Check every unknown entry, especially
   shared loaders. Save only after reviewing the proposed list. Confirm
   store verification only for a clean installation. Existing compatible
   exceptions stay in place. See Online exceptions below for custom checks.

6. Both launch buttons open the same game. Select the matching mode in its
   menu. Never join Online from a Story session. Quit the game completely
   between modes. Wait at least two minutes after a store launch request
   before switching, and wait longer if the game is still starting.

STORY MODS

While parked, open Mods > Open mods folder. Add extracted, trusted,
single-player files arranged as they would sit next to RDR2.exe, for example

    TrailCamera.asi
    TrailCamera.ini
    lml\MyMod\...

Supply your own loaders and dependencies. Keep installers, archives,
external tools, links and junctions outside the collection. Use only new
top-level files and folders. Frontier cannot merge folders or patch existing
game archives. Keep related files enabled together. Labels are for display.

Story Mode moves the enabled items into the game. The storage folder can
look empty until you park them. Mods stay active after the game closes.
Park mods returns tracked items, new root .ini and .log files and matching
ASI text files to storage. Shared imgui.ini and approved files stay in the
game folder. When parked, Review leftovers lists extra .txt files named
after stored ASI plug-ins. Confirm their origin before choosing Park files.

Players > Back up now copies enabled and disabled files to the local vault
and checks their contents. Keep separate backups on another drive. Restore
as new player creates a new collection and keeps existing players. It does
not restore saves or replace the current launch settings. Settings and labels
are kept with each backup. Existing labels take priority. If there is no
catalog, the backed-up labels can be restored. The backup list supports
Frontier 2.1.2 and earlier Frontier 3 preview backups.

ONLINE EXCEPTIONS

1. Exit RDR2, wait for the launch hold to finish and park Story mods.
   Open Settings > Manage exceptions. The list shows approvals and files
   that need review. Use Rescan after adding or editing files in Explorer.

2. Choose Add exception to browse for one file inside the game folder, or
   select a listed file and choose Approve file. Check its path, source
   and SHA-256 before confirming. Each approval applies to this installation
   across all players. It does not copy, load or run a file. An approval
   never includes a whole folder. Protected game components, archives,
   scripts, links and shortcuts cannot be added through this manager.

3. Changed files require fresh approval. Select the file and choose
   Reapprove to compare the old and new hashes. A missing file has to be
   restored or its approval removed. The exact Lobby Manager path
   x64/data/startup.meta is marked Flexible when approved. It may change,
   disappear or return while remaining a regular file.

4. Choose Saved, select one entry, then choose Remove > Remove exception.
   Other approvals stay intact. The file remains on disk and the original
   game-file check applies again. A newly added file may still block launch
   until you move it out of the game folder. No game starts during edits.

5. Frontier backs up the profile before each change. Reviewing the game
   after a store update keeps approvals and their saved hashes. Moving a
   selected item to Story storage during review removes its own approvals.
   File or folder labels never grant an exception.

Custom Online changes only Frontier's local checks. It cannot establish
whether a file is permitted by the game or guarantee account safety.
Never use a modded Story session to enter Online.

CHECKS AND RECOVERY

* Check files compares the game with your local record. Active items are
  excluded while playing Story. Online parks tracked items before checking.
  Ordinary files use SHA-256. For .rpf archives larger than 64 MiB, Frontier
  compares size and modification time. It skips Epic's .egstore. Recognized
  imgui.ini window layout changes may be shared. An explicit approval for
  this file requires its exact saved contents.

* Frontier cannot certify a clean installation, identify every add-on,
  control external tools or guarantee account safety. It does not monitor
  changes after launch or stop you switching modes in the game menu.

* If a switch is interrupted, close the game and use Recover mods. For
  interrupted first-time setup, select the same installation again and
  choose Recover. Back up both folders if a file is missing or duplicated.
  Resolve conflicts before retrying. Never delete the profile to clear an
  error. Do not enter Online when a check fails.

* After a game update, park mods, remove leftover add-ons, verify your game
  in the store and open Settings > Review files > Changes. Inspect all
  changes before replacing the record. A previous-*.json copy of the old
  record is saved in the vault. This is separate from a backup of your mods.

* Frontier reads compatible version 1 and Frontier 2.1.2 profiles, players,
  labels and native exception approvals. Changes affect the same vault.
  Legacy scripts do not run. Older launchers may not understand additional
  per-file approvals. Back up the vault and use one launcher version.

* If a store launch fails, check the mod status, park if needed, and select
  Settings > Change store. Prepare only works without a store handoff.
  For path errors use shorter names and regular local folders. Do not move
  an existing installation or vault while a switch is pending.

LOCAL DATA AND REMOVAL

Frontier stores the last game path in %LOCALAPPDATA%\FrontierRDR2\frontier-v3.json.
The vault is next to the game folder with .StoryVault appended to its name.
It holds the profile, collections, labels, recovery records and local backups.
Frontier does not request account credentials or send telemetry. Store apps
may require a normal sign-in and network connection. No game, mod, loader,
save file or game account is included.

To remove Frontier, quit RDR2, park your mods, check files and copy the
vault somewhere safe. Remove the extracted launcher and its preference file.
Keep the vault until you have backed up everything you want to keep.

F1 opens help. F5 refreshes the current profile. Ctrl+1 through Ctrl+4
switch tabs. Tab and Shift+Tab move focus. Escape closes a dialog or goes back.

Support opens the project's GitHub support page after confirmation. In a
small window, look for the heart next to Help. No payment is required.
Press F1 and select MIT License to read the license bundled with this EXE.
https://github.com/Taran-op/Frontier

Independent project. Unaffiliated with Rockstar Games or Take-Two Interactive.
