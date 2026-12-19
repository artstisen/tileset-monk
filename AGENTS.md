# Rules for working on Tileset Monk

For anyone changing the code, people and coding agents alike. The rules on texts, files and publishing come from Beeline
(`AGENTS.md` in that repository), adapted to Tileset Monk.

## Texts and language
Text shown to the user (messages, help, the panel), the README, `CLAUDE.md`, this file and other Markdown files are written in
plain English. Tileset Monk has no translations: texts are written in the code, in English.

- **Keep texts short**: leave out "the" where the text reads well without it, as in labels, help rows and headings
  (`Tile editor`, not `The tile editor`). Keep "the" after a verb or a preposition where English needs it (`Opening the picture`)
- **Headings in sentence case**: `Safe writes`, not `Safe Writes`. A heading renamed changes its anchor: change the links to it too
- Write the whole text in one piece where it is made, with the values in it (`$"Tile {index} added."`), not built from parts in
  different places: a reader of the code finds the text as the user sees it
- **Name things, don't point back at them.** Use "its", "their", "of it" and "of them" only when nothing else reads as well,
  and never twice in one sentence. Write "the converter picks the palette from the picture", not "picks its palette"
- **Avoid "of its own", "of their own" and "its own".** Write "gets a separate file", not "gets a file of its own"
- **Say it as you would explain it to someone.** Use plain verbs and say who does what. A heading can start with a verb:
  "Convert a picture", not "Picture conversion"
- **Describe Tileset Monk as it is.** The README and the help are for someone who knows only this version: nothing about how a
  feature was before or what it replaced ("as before", "no longer", "now", "in earlier versions"). What changed goes in the
  commit message and in `CHANGELOG.md`
- **No riddles.** If a sentence needs reading twice, say it another way
- **Use "any" for something that may or may not be there:** "the project keeps any source picture", not "keeps its source picture"
- Commands, file names, code and keys are written as code (`` `export` ``, `` `out/` ``)

## Files
The files of the user (projects, tilesets, exports) must never be left empty or half written, whenever Tileset Monk is
stopped (the window closed, the computer turned off).

- **A file is written with `SafeFile.Write`**: it writes a temporary file next to it, flushes it to the disk, and then puts it
  in the place of the file in one step. A failure leaves the old file as it was. Never `File.Create`, `File.WriteAllText`,
  `File.WriteAllBytes`, `File.OpenWrite`, `FileMode.Create`, `FileMode.Truncate` or a `StreamWriter` on a path, which empty the
  file first
- What only reads a file (opening a picture, a project or a tileset) never writes it
- `SafeWriteTests` reads the source of `src/` and fails on the ways of writing that empty a file first, outside `SafeFile`

## Releases
- The version is set in one place, `Version` in `Directory.Build.props`; the help, the metadata of exported pictures and the names
  of the downloads take it from there
- `publish.ps1` builds the releases for Windows (x64, ARM64) and Linux (x64, ARM64, ARM) in `publish/release`, after running the
  tests: a zip and an installer for Windows (Inno Setup 6, `tools/installer.iss`; ISCC is found where Inno Setup installs itself,
  or by `INNO_SETUP`), a tar.gz with `tools/install-desktop.sh` and the icon for Linux, and the SHA256 checksums. It stops when a
  file has a path of this computer in it, or a build folder has a `data` folder (a version was tried there)
- .NET is in the program file, and the native libraries are files next to it, never unpacked to a temporary folder. The program
  keeps `data` next to itself, and neither the installer nor the uninstaller touches it
- Every download has the license (`LICENSE.txt`) and the notices of the software in it (`THIRD-PARTY-NOTICES.txt`), made by
  `tools/notices.py` from the packages of the build. The notices of Avalonia are kept in `tools/notices` for the version used: when
  Avalonia is updated, put the `NOTICE.md` of the new version there (the script stops without it, and on a package it has no
  license for)
- The `AppId` in `tools/installer.iss` never changes: a new version replaces the one installed by it
- The screenshots of the README are made by `tools/screenshots.py` from the build in `publish/win-x64` and the author's pictures in
  `test-data`, which stay local: run it again after a change of the screens, and leave the computer alone meanwhile
- A release is made in this order: push `main`, wait until `Build and test` has passed on Windows and Linux, then tag it (`v0.1.0`)
  and publish the files of `publish/release`, the checksums too. Download them again and check them (`sha256sum -c`)
- What a user notices is told in `CHANGELOG.md`, under the version
- Before a release is published, start the build on Windows and on Linux, and search the unpacked archives as the files below

## Publishing
Tileset Monk is published on https://github.com/artstisen/tileset-monk: everything pushed is public, the whole history too.
Nothing private goes up.

- **Only the GitHub no-reply address**, `46990511+artstisen@users.noreply.github.com`, as author and committer email. Never a
  private or work address, and never write those addresses (or their domains) into files or messages. Each clone sets it with
  `git config user.email 46990511+artstisen@users.noreply.github.com`; check `git config user.email` before committing, because
  the global email of this computer is a private one
- **The pre-push hook** (`.githooks/pre-push`, on with `git config core.hooksPath .githooks` once per clone) refuses commits and
  tags with another email than the GitHub address, files that must stay local, secrets, and paths of this computer. A private
  address it should look for in the files is added to the settings of the clone, which are never pushed:
  `git config --add hooks.private name@example.org`. Never bypass it (`--no-verify`); fix the cause
- **Push only `main` (and feature branches)**, never `--all` or `--mirror`
- Before anything is pushed, check what goes to GitHub: the files and the commits to push (`git log origin/main..`, author and
  committer too):
  - **The right repository**: `git remote -v` names the Tileset Monk repository, and no other
  - **No sensitive information**: no private email address, password, API key, token, private key, and no personal path
    (`C:\Users\<name>`) or data of the author's own. Search for these before pushing:
    - the files: `git grep -il "<private address or name>"` and `git grep -ilE "C:\\Users\\|/home/[a-z]"` (the only personal
      name allowed is the author's in a license or copyright line)
    - the commits: `git log --format="%h %an <%ae> | %cn <%ce>" origin/main..`: every address must be the GitHub address
  - **Only files of the project**: no files of the computer it was made on (scratch files, scripts and tryouts of a session,
    logs, `out/`, `inspect.xml`, `.claude/settings.local.json`), and no pictures of others or private photos: `test-data` stays local
    (`.gitignore` and the hook), and the tests draw the pictures they need. The rules of CSharp Coding Kit (`.claude`) stay local too. Files that must never come along go in `.gitignore` and in the hook's list in the same change
- **A commit with a wrong email** is fixed before pushing by rewriting it (`git filter-branch --env-filter` setting
  `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL`, on the unpushed range only). Once pushed, rewriting needs a force push: ask first
