#!/usr/bin/env bash
# Tests for the pure steps of release.sh (needs only jq). Run with: make release-test
set -u

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
release="$here/release.sh"
fixtures="$here/fixtures"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

TAG=bundle-2026.12.24
BUNDLE=2026.12.24
passed=0
failed=0

ok()   { passed=$((passed + 1)); echo "ok   $1"; }
fail() { failed=$((failed + 1)); echo "FAIL $1: $2"; }

# merge <prev|-> <current.tsv>: leaves out.json, err.txt and $code
merge() {
  bash "$release" --merge "$1" "$2" "$TAG" "$BUNDLE" > "$tmp/out.json" 2> "$tmp/err.txt"
  code=$?
}

# expect_manifest <test> <expected.json>
expect_manifest() {
  if [ "$code" -ne 0 ]; then fail "$1" "exit $code: $(cat "$tmp/err.txt")"; return; fi
  if diff <(jq -S . "$2") <(jq -S . "$tmp/out.json") > "$tmp/diff.txt" 2>&1; then ok "$1"; else fail "$1" "$(cat "$tmp/diff.txt")"; fi
}

# expect_uploads <test> <zip names, space separated>
expect_uploads() {
  local got
  got=$(bash "$release" --uploads "$tmp/out.json" "$TAG" 2>&1 | tr '\n' ' ' | sed 's/ $//')
  if [ "$got" = "$2" ]; then ok "$1"; else fail "$1" "expected uploads '$2', got '$got'"; fi
}

merge - "$fixtures/two-mods.tsv"
expect_manifest no_previous "$fixtures/no-previous.expected.json"
expect_uploads no_previous_uploads_all "A-0.1.0.zip B-0.2.0.zip"

merge "$fixtures/prev.json" "$fixtures/a-unchanged.tsv"
expect_manifest unchanged_reused "$fixtures/unchanged.expected.json"
expect_uploads unchanged_not_uploaded ""

merge "$fixtures/prev.json" "$fixtures/a-bumped.tsv"
expect_manifest bumped_uploaded "$fixtures/bumped.expected.json"
expect_uploads bumped_is_uploaded "A-0.1.1.zip"

merge "$fixtures/prev.json" "$fixtures/a-not-bumped.tsv"
if [ "$code" -eq 2 ] && grep -qF 'A: DLL changed but version.txt is still 0.1.0; bump it' "$tmp/err.txt"; then
  ok changed_not_bumped
else
  fail changed_not_bumped "exit $code: $(cat "$tmp/err.txt")"
fi

merge - "$fixtures/quotes.tsv"
got=$(jq -r '.mods[0].description' "$tmp/out.json" 2>&1 | tr -d '\r')
want=$(cut -f4 "$fixtures/quotes.tsv")
if [ "$code" -eq 0 ] && [ "$got" = "$want" ]; then ok quote_in_description; else fail quote_in_description "expected '$want', got '$got'"; fi

merge "$fixtures/prev-with-b.json" "$fixtures/a-unchanged.tsv"
got=$(jq -r '[.mods[].id] | join(" ")' "$tmp/out.json" 2>&1 | tr -d '\r')
if [ "$code" -eq 0 ] && [ "$got" = "A" ]; then ok mod_removed_from_repo; else fail mod_removed_from_repo "exit $code, ids '$got'"; fi

# notes <test> <prev> <manifest> <expected.txt>
notes() {
  if diff "$4" <(bash "$release" --notes "$2" "$3" 2>&1) > "$tmp/diff.txt"; then ok "$1"; else fail "$1" "$(cat "$tmp/diff.txt")"; fi
}
notes notes_new_updated_unchanged "$fixtures/notes-prev.json" "$fixtures/notes-current.json" "$fixtures/notes.expected.txt"
notes notes_first_release - "$fixtures/no-previous.expected.json" "$fixtures/notes-first.expected.txt"

echo "$passed passed, $failed failed"
[ "$failed" -eq 0 ]
