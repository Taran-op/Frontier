# Frontier 3.0 for Windows x64

The player needs only **release/Frontier-3.0.exe**. File version 3.0.0.2 includes individual Online exceptions, a Support menu and the MIT license. The optional ZIP contains the executable, license and player guide. SHA-256 digests are in release/SHA256SUMS.txt. This preview is unsigned. See the [code signing policy](README.md#code-signing-policy).

## Individual approvals

Open Settings → Manage exceptions. Add exception selects a single regular file in the game folder. Existing files that need review can be approved in the list. Each change has a confirmation and a separate pre-edit profile backup. Reapproval compares the previous and current SHA-256 values. Revocation changes only the selected rule. It does not delete the file.

Native approvals remain in the profile's frontierOnlineExceptions map. Additional exact pins live in frontierFileExceptions. The file check applies those pins to a copy of the installation record. Additional files and directories never wildcard their siblings. Only the exact approved Lobby Manager path x64/data/startup.meta has flexible contents and presence. Labels are independent of permissions. Use the same launcher version for all players on an installation.

## Build from source

Run these commands from the project folder on Windows x64 with .NET Framework 4.8, WPF and Windows PowerShell or PowerShell 7.

~~~powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Package
~~~

The build uses the local Framework64 C# compiler and system assemblies. No NuGet or network access is needed. The sunset is original generated artwork. The icon and lettering are drawn in Design.cs. The app embeds its graphics, license and styles. Tests use a unique temporary tree under build. Store requests, the support link and the saved preference path are intercepted in interface tests. The preview option renders sample profiles, which may show the local build path on Settings.

## Evidence and limits

- Local tests cover file integrity, lock contention, invalid paths, interrupted setup, interrupted activation and parking, duplicate files, legacy profiles, backup corruption, launch errors and WPF button handlers. The suite covers add, update, cancellation, revocation, missing files, storage conflicts, review, restart and preserving native exceptions. Store requests and file picker selections use test doubles.
- The package stage loads the compiled EXE and exercises its embedded theme and actual manager event handlers on a disposable installation. It checks both approvals and the results of changing or revoking a single file.
- On Windows 11 x64, an isolated copy of an existing Epic profile retained its original rules and file record after adding, updating and removing custom files. A read-only comparison matched the real game inventory. No live game launch or Online session is claimed for this build.
- Simulated layouts include 660 × 480, 1000 × 650, 1100 × 756, 1600 × 900 and a 150% bitmap render. Rendering alone does not verify mixed-DPI hardware, assistive devices or every Windows version.
- This is a separate implementation based on the available 2.1.2 executable, test fixtures and switcher scripts. It reads compatible existing profiles, named players, label catalogs, approvals and backup manifests. It does not execute legacy script hooks. Back up the shared vault before upgrading.
- There is no automatic updater, crash reporting, account service or cloud synchronization. No game files, personal settings or third-party mods belong in the release.

## Before general availability

1. Test the extracted ZIP with standard user accounts on clean Windows 10 and 11 x64 machines with Framework 4.8. Check read-only installs, local non-English paths, high DPI, keyboard-only navigation and multi-monitor placement.
2. Test a verified unmodified installation from each store. Confirm detection, store handoff, the correct title at the menu and the two-minute switch hold. For Epic, include a replaced .url shortcut. For Rockstar, include a missing PlayRDR2.exe. Check Prepare only separately.
3. Test Story with a disposable backed-up collection, exit fully, park and compare the original inventory. Test Online preparation only on a separately verified unmodified installation. A passing local comparison does not certify account safety.
4. Test additional representative 2.x vaults, including non-English paths, multiple players, named tools and older custom labels. Retain the original program and an untouched copy of the vault until the new installation has been validated.
5. Sign the final reviewed EXE with the publisher's trusted Windows code-signing identity and timestamp it. Verify the signature. Recreate the ZIP from that exact signed EXE, LICENSE and README.txt and regenerate checksums. Re-running the build compiles a new unsigned binary.
6. Validate the extracted files and hashes again. Publish only with the owner's authorization. Supply a support contact, distribution terms, version notes, and the tested platform list with the release.
