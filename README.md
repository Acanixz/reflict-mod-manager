> [!CAUTION]
> This application is still a work-in-progress, expect bugs and the risk of data loss!

# Reflict Mod Manager
Reflict is a mod manager for legacy PC games, developed as part of a Capstone Project at UNIVALI. 

![Add game screen, with details for The Sims Legacy Collection](docs/screenshots/AddGame.png)

## How does it work?
The program builds a parallel installation of the game out of hard links, which points at the original files without taking up extra disk space, and then layers the mods on top of it.

![Mods screen, containing a detected conflict](docs/screenshots/ConflictDetection.png)

Many legacy games keep saves and settings outside their install folder, usually somewhere under Documents. Those folders are declared when a game is registered, and Reflict preserves whatever is already inside them and redirects each one to the active profile with a link. Mods can target them as well, and removing the game puts the original content back.

## System Requirements
- Windows 10 / 11 64-bit (Linux not supported yet, planned release for jul. 2027)
- An NTFS file system, the program MUST run on the same volume (C:, D:, E: ...) where your games are installed.
- Administrator privileges for creating/manipulating links (also explained during startup)
- No internet connection required

## Installation Instructions
1. Extract the ZIP file somewhere the path is short (Try creating the C:\Reflict folder)
2. Execute reflict-mod-manager.exe and accept the administrator prompt
    - Reflict is not digitally signed, so Windows SmartScreen will warn that the publisher is unknown. Pick "More info" and then "Run anyway". On Windows 11 with Smart App Control turned on, the program may be blocked outright instead of warned about.
3. Register an existing, unmodified game, adding its installation path and external folders
4. Import mods by using a folder structure (WIP, tutorial & documentation will be released in 2027)
    - Mods are folders with one subfolder per destination: GameInstallation for files that go into the game's install folder, or the name you gave an external folder. Files sitting loose at the mod's root are rejected.

## How to Uninstall
> [!WARNING]
> Removing a game through the program is what puts your external folders (saves, configuration) back where they were. Deleting Reflict's folder by hand leaves those folders as links pointing at data that no longer exists.

1. Make sure no game is running
2. Go on each game page -> Settings -> Remove from Library and wait for the page to disappear
3. Once all entries are erased, you may close the program and delete it from your system

## Contributing
Contributions are closed for now, as the capstone project is still in progress. Once Reflict reaches release 1.0, a roadmap and instructions on how to contribute will be released.

## Authorship and AI disclosure

Reflict is developed by [Acanixz](https://github.com/Acanixz), who created the project and its
initial structure, profile compilation system and made its design decisions.

Part of Reflict's codebase was written by [Claude Code](https://claude.com/product/claude-code), under Acanixz's direction and review, including the
support for multiple installations of the same game, mod import, the linking of external folders
(PATHs) and many of the later fixes and features.
