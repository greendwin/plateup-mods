#!/usr/bin/env bash
# Builds every releasable mod (a folder with about.txt) and the manifest the mod loader reads.
#
#   release.sh [--draft]                              build, test, ask, then publish (--draft: as a pre-release)
#   release.sh --dry-run                              build and test, write dist/release/, publish nothing
#   release.sh --merge <prev.json|-> <current.tsv> <tag> <bundle>
#                                                     print the new manifest (exit 2: a version bump is missing)
#   release.sh --uploads <manifest.json> <tag>        print the zip names this release has to upload
#   release.sh --notes <prev.json|-> <manifest.json>  print the release notes: a link to every mod's zip,
#                                                     since unchanged ones are attached to older releases
#
# current.tsv, one mod per line: id name version description zipPath zipSha256 zipSize dllSha256
set -euo pipefail

REPO=greendwin/plateup-mods
MIN_LOADER=0.1.0
DOWNLOADS="https://github.com/$REPO/releases/download"

die()  { echo "release: $1" >&2; exit "${2:-1}"; }
warn() { echo "release: $1" >&2; }

need() {
  local missing=0 tool
  for tool in "$@"; do command -v "$tool" > /dev/null || missing=1; done
  [ "$missing" -eq 0 ] || die "needs $*. Install with: winget install GitHub.cli jqlang.jq"
}

# jq on Windows writes CRLF.
jql() { jq "$@" | tr -d '\r'; }

merge() {
  local prev=$1 current=$2 tag=$3 bundle=$4 result
  if [ "$prev" = - ]; then prev=/dev/null; fi
  # An empty prev gives an empty array here, so $prev[0] is null and nothing is reused.
  result=$(jql -n --rawfile current "$current" --slurpfile prev "$prev" \
    --arg base "$DOWNLOADS/$tag" --arg bundle "$bundle" --arg minLoader "$MIN_LOADER" '
    ($prev[0].mods // [] | map({key: .id, value: .}) | from_entries) as $old
    | [ $current | split("\n")[] | rtrimstr("\r") | select(length > 0) | split("\t")
        | { id: .[0], name: .[1], version: .[2], description: .[3],
            url: "\($base)/\(.[0])-\(.[2]).zip", sha256: .[5], size: (.[6] | tonumber),
            dllSha256: .[7], minLoader: $minLoader } ]
    | { errors: [ .[] | select($old[.id].version == .version and $old[.id].dllSha256 != .dllSha256)
                  | "\(.id): DLL changed but version.txt is still \(.version); bump it" ],
        manifest: { schema: 1, bundle: $bundle,
                    mods: map(if $old[.id].version == .version
                              then . + ($old[.id] | {url, sha256, size}) else . end) } }')
  if [ "$(jql '.errors | length' <<< "$result")" -ne 0 ]; then
    jql -r '.errors[]' <<< "$result" >&2
    exit 2
  fi
  jql '.manifest' <<< "$result"
}

uploads() {
  jql -r --arg base "$DOWNLOADS/$2/" '.mods[].url | select(startswith($base)) | ltrimstr($base)' "$1"
}

notes() {
  local prev=$1
  if [ "$prev" = - ]; then prev=/dev/null; fi
  jql -r --slurpfile prev "$prev" '
    ($prev[0].mods // [] | map({key: .id, value: .version}) | from_entries) as $old
    | .mods[]
    | "- [\(.name) \(.version)](\(.url)) (\(if $old[.id] == null then "new" elif $old[.id] == .version then "unchanged" else "updated" end))"
  ' "$2"
}

# about <file> <key>
about() {
  local value
  value=$(sed -n "s/^$2[[:space:]]*=[[:space:]]*//p" "$1" | tr -d '\r\t' | head -n 1)
  [ -n "$value" ] || die "$1 has no '$2'"
  printf '%s' "$value"
}

sha256() { sha256sum < "$1" | cut -d' ' -f1; }

# Stops when a mod DLL uses an API the game does not have (see tools/refcheck).
check_refs() {
  local game_dir
  game_dir=$(sed -n 's/^GAME_DIR[[:space:]]*[:?]*=[[:space:]]*//p' "$1/local.mk" 2> /dev/null | tr -d '\r' | tail -n 1)
  game_dir=${game_dir:-${GAME_DIR:-}}
  [ -n "$game_dir" ] || die "GAME_DIR is not set in $1/local.mk"
  dotnet run --project tools/refcheck -- "$game_dir/PlateUp_Data/Managed" "$2" \
    || die "$2 uses APIs that the game does not have"
}

# Writes the manifest of the latest full release to $1; leaves it empty when there is no release yet.
fetch_previous() {
  : > "$1"
  if ! command -v gh > /dev/null; then
    warn "gh is missing, so the previous release is ignored"
    return
  fi
  local err
  if ! err=$(gh release download --repo "$REPO" --pattern manifest.json --output "$1" --clobber 2>&1); then
    : > "$1"
    case $err in
      *"release not found"*) echo "No previous release." ;;
      # Guessing "no release" here would skip the version-bump guard.
      *) die "could not read the previous release: $err" ;;
    esac
  fi
}

# First free tag for today: bundle-YYYY.MM.DD, then .2, .3, ...
pick_tag() {
  local base n=1 tag
  base="bundle-$(date +%Y.%m.%d)"
  tag=$base
  if command -v gh > /dev/null; then
    while gh release view "$tag" --repo "$REPO" > /dev/null 2>&1; do
      n=$((n + 1))
      tag="$base.$n"
    done
  fi
  echo "$tag"
}

# Builds everything into dist/release/ and sets $tag.
prepare() {
  local out=dist/release about_file dir id name version description zip dll
  rm -rf "$out"
  mkdir -p "$out"
  local work
  work=$(mktemp -d)

  for about_file in */about.txt; do
    dir=${about_file%/about.txt}
    id=$(about "$about_file" id)
    name=$(about "$about_file" name)
    description=$(about "$about_file" description)
    version=$(tr -d '[:space:]' < "$dir/version.txt")
    echo "== $id $version"
    if compgen -G "$dir/*.Tests" > /dev/null; then make -C "$dir" test; fi
    make -C "$dir" build
    zip="$dir/dist/$id-$version.zip"
    dll="$dir/$id/bin/Release/netstandard2.1/$id.dll"
    [ -f "$zip" ] || die "$zip was not built"
    [ -f "$dll" ] || die "$dll was not built"
    check_refs "$dir" "$dll"
    printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$id" "$name" "$version" "$description" \
      "$zip" "$(sha256 "$zip")" "$(stat -c %s "$zip")" "$(sha256 "$dll")" >> "$work/current.tsv"
  done

  fetch_previous "$work/prev.json"
  tag=$(pick_tag)
  merge "$work/prev.json" "$work/current.tsv" "$tag" "${tag#bundle-}" > "$out/manifest.json"
  uploads "$out/manifest.json" "$tag" > "$out/upload.txt"
  while IFS=$'\t' read -r id _ version _ zip _; do
    if grep -qxF "$id-$version.zip" "$out/upload.txt"; then cp "$zip" "$out/"; fi
  done < "$work/current.tsv"
  cp "$work/prev.json" "$out/previous.json"
  rm -rf "$work"

  echo "$tag: $(wc -l < "$out/upload.txt") zip(s) to upload"
  sed 's/^/  /' "$out/upload.txt"
  echo "Wrote $out/manifest.json"
}

publish() {
  local flags=(--latest) files=() file answer
  if [ "$1" = draft ]; then flags=(--prerelease); fi

  [ -z "$(git status --porcelain)" ] || die "the working tree has uncommitted changes; commit them first"
  [ -n "$(git branch -r --contains HEAD)" ] || die "HEAD is not on origin; push it first"

  prepare
  notes dist/release/previous.json dist/release/manifest.json > dist/release/notes.md
  while IFS= read -r file; do files+=("dist/release/$file"); done < dist/release/upload.txt
  files+=(dist/release/manifest.json)

  echo
  echo "Tag:    $tag (${flags[0]#--})"
  echo "Commit: $(git log -1 --format='%h %s')"
  echo "Upload:"
  printf '  %s\n' "${files[@]}"
  echo "Notes:"
  sed 's/^/  /' dist/release/notes.md
  answer=
  read -r -p "Publish? [y/N] " answer || true
  case $answer in
    y | Y) ;;
    *) die "not published" ;;
  esac
  gh release create "$tag" --repo "$REPO" --target "$(git rev-parse HEAD)" --title "$tag" \
    --notes-file dist/release/notes.md "${flags[@]}" "${files[@]}"
}

case ${1:-} in
  --merge)
    [ $# -eq 5 ] || die "usage: release.sh --merge <prev.json|-> <current.tsv> <tag> <bundle>"
    need jq
    merge "$2" "$3" "$4" "$5"
    ;;
  --uploads)
    [ $# -eq 3 ] || die "usage: release.sh --uploads <manifest.json> <tag>"
    need jq
    uploads "$2" "$3"
    ;;
  --dry-run)
    need jq
    cd "$(dirname "${BASH_SOURCE[0]}")/.."
    prepare
    ;;
  --notes)
    [ $# -eq 3 ] || die "usage: release.sh --notes <prev.json|-> <manifest.json>"
    need jq
    notes "$2" "$3"
    ;;
  "" | --draft)
    need gh jq
    cd "$(dirname "${BASH_SOURCE[0]}")/.."
    publish "$(if [ "${1:-}" = --draft ]; then echo draft; fi)"
    ;;
  *)
    die "unknown option $1"
    ;;
esac
