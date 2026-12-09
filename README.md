# rsync UI

A small Avalonia (.NET 11) front end for `rsync`, mainly for copying files from SMB shares on macOS.

- Pick source and destination, optionally a name filter such as `[A-La-l]*` (several patterns separated by `;`).
- **Preview** runs `rsync -n` (dry run); **Sync** runs it for real.
- The exact command is shown live, so you can copy it to Terminal.
- Problem files are logged with a `!` prefix and rsync keeps going instead of stopping at the first error.

## Run

```
brew install --cask dotnet-sdk     # if .NET 11 is not installed yet
brew install rsync                 # optional: newer rsync than the one macOS ships
dotnet run
```

## App bundle

```
tools/make-app.sh --install    # builds dist/rsync UI.app (self-contained, no .NET needed) and copies it to /Applications
```

The app is signed ad hoc, not notarized: fine on this Mac, other Macs will need right-click -> Open.

## Versioning

The version follows [semver](https://semver.org) and lives only in `<Version>` in `RsyncUi.csproj`; the window title
and the app bundle take it from there. Note changes under `[Unreleased]` in `CHANGELOG.md`, then:

```
tools/bump-version.sh patch    # bug fixes        0.1.0 -> 0.1.1
tools/bump-version.sh minor    # new features     0.1.0 -> 0.2.0
tools/bump-version.sh major    # breaking changes 0.1.0 -> 1.0.0
tools/make-app.sh --install    # rebuild the app with the new version
git commit -am "chore(release): X.Y.Z" && git tag -a vX.Y.Z -m "rsync UI X.Y.Z"
```

## macOS permissions

For SMB shares, "rsync UI" (or, with `dotnet run`, the app that starts it: Terminal, VS Code, ...) needs
**System Settings -> Privacy & Security -> Files & Folders -> Network Volumes**
(or Full Disk Access). Otherwise rsync reports "Operation not permitted".

## Filter rule order

rsync applies the first matching rule. The app builds: excludes for Mac metadata, then
`--include=*/` (subfolders), `--include=<patterns>`, and finally `--exclude=*`.
