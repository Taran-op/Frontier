# Frontier for Red Dead Redemption 2

[![Windows build and tests](https://github.com/Taran-op/Frontier/actions/workflows/windows.yml/badge.svg)](https://github.com/Taran-op/Frontier/actions/workflows/windows.yml)
[![License MIT](https://img.shields.io/badge/license-MIT-d57f4b)](LICENSE)

Keep your Story mods in one place, switch between player collections and check what changed in your game folder before launching RDR2.

**[Download Frontier 3.0 for Windows x64](https://github.com/Taran-op/Frontier/releases/tag/v3.0.0.2)** · [Player guide](README.txt) · [Support](SUPPORT.md) · [Code signing policy](#code-signing-policy)

![Frontier showing a parked Story collection, mode selection and file checks on a sample installation](docs/frontier.png)

## First launch

1. Download **Frontier-3.0.exe** from the release page. This preview is **unsigned**. Check the SHA-256 against the release before using it. Keep Windows security protections enabled.
2. Save the EXE outside the game folder and its adjacent `.StoryVault`. You need Windows x64, .NET Framework 4.8 and write access to the game folder and its parent. No installer or Python is required.
3. Back up your saves, mods and any existing vault. Close RDR2 and other mod managers. Verify your installation through your store and check for extra files before creating a baseline.
4. Open Frontier. Select your installation or connect a compatible existing profile. Review each proposed file move. Epic players need the game's desktop shortcut. Steam, Rockstar and **Prepare only** are also available.
5. Add extracted single-player files through **Mods → Open mods folder**. Choose **Story Mode**, then select Story in the game menu. Quit the game completely before parking mods or switching modes.

## What Frontier changes

- **Story Mode** moves enabled items from the local vault into the game. **Park mods** moves tracked items back. Frontier does not merge directories or patch game archives.
- **Players** lets you switch collections, back up a collection and restore it as a new player.
- **Online** parks tracked Story items and compares the game folder with your saved record. **Settings → Manage exceptions** lets you approve or revoke one file at a time. A file approved here can remain in the game.

**Never enter Online from a modded Story session.** Frontier cannot determine whether a mod is permitted or guarantee account safety. A local comparison can miss changes. Read the [file check limits, recovery steps and removal instructions](README.txt) before use.

## Build and test

On Windows x64 with .NET Framework 4.8, run the following in PowerShell from the repository root.

~~~powershell
.\build.ps1 -Package
~~~

The script compiles the launcher, tests disposable installations, renders sample screens and checks the packaged EXE. Outputs go to `release/`. The [Windows workflow](.github/workflows/windows.yml) runs the same command. See [release engineering](RELEASE.md) for test coverage and remaining validation.

## Code signing policy

This preview has **no Authenticode signature**. The project is seeking free signing through [SignPath.io](https://signpath.io/) with a certificate from [SignPath Foundation](https://signpath.org/). Approval is pending review of eligibility. No sponsorship or certificate is claimed.

[@Taran-op](https://github.com/Taran-op) maintains the code, reviews contributions and approves releases. Outside changes require maintainer review. Signing would require a verified build from this repository, multi-factor authentication for maintainers and manual release approval. Signed releases will identify their publisher and provide fresh hashes.

[Privacy policy](PRIVACY.md) · [MIT license](LICENSE) · [Report a problem](SUPPORT.md)

Independent community project. Unaffiliated with Rockstar Games or Take-Two Interactive. No game files, third-party mods, loaders or accounts are included.
