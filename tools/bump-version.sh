#!/bin/bash
# Bumps the app version (semver) in RsyncUi.csproj and starts a section for it in CHANGELOG.md.
#   tools/bump-version.sh patch|minor|major   -> 0.1.0 becomes 0.1.1 / 0.2.0 / 1.0.0
#   tools/bump-version.sh 1.2.3               -> set an explicit version
set -euo pipefail
cd "$(dirname "$0")/.."

PROJ=RsyncUi.csproj
LOG=CHANGELOG.md

current=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$PROJ")
[[ $current =~ ^([0-9]+)\.([0-9]+)\.([0-9]+)$ ]] || { echo "Cannot read version from $PROJ (found '$current')" >&2; exit 1; }
major=${BASH_REMATCH[1]} minor=${BASH_REMATCH[2]} patch=${BASH_REMATCH[3]}

case "${1:-}" in
  major) new="$((major + 1)).0.0" ;;
  minor) new="$major.$((minor + 1)).0" ;;
  patch) new="$major.$minor.$((patch + 1))" ;;
  [0-9]*.[0-9]*.[0-9]*)
    [[ $1 =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Not a MAJOR.MINOR.PATCH version: $1" >&2; exit 1; }
    new=$1 ;;
  *) echo "Usage: $0 patch|minor|major|X.Y.Z   (current: $current)" >&2; exit 1 ;;
esac

if grep -q "^## \[$new\]" "$LOG"; then
  echo "$LOG already has a section for $new" >&2; exit 1
fi

# The notes collected under [Unreleased] become the new version's notes.
sed -i '' "s:<Version>$current</Version>:<Version>$new</Version>:" "$PROJ"
sed -i '' "s:^## \[Unreleased\]\$:## [Unreleased]\\
\\
## [$new] - $(date +%Y-%m-%d):" "$LOG"

echo "Version $current -> $new"
echo "Check the notes under [$new] in $LOG."
