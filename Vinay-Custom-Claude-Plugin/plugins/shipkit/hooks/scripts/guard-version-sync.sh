#!/usr/bin/env bash
# PostToolUse(Write|Edit): when a shipkit manifest is edited, warn if plugin.json and
# marketplace.json versions disagree, or if plugin.json's version changed without a CHANGELOG entry.
# Advisory only (non-blocking): surfaces drift, never fails the turn. No jq/node dependency.
set -uo pipefail

input="$(cat)"
file_path="$(printf '%s' "$input" | sed -n 's/.*"file_path"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -1)"
[ -z "$file_path" ] && exit 0
file_path="${file_path//\\\\/\\}"

# Only react to edits of the two manifests or the changelog.
case "$file_path" in
  */plugin.json|*/marketplace.json|*/CHANGELOG.md) ;;
  *) exit 0 ;;
esac

# Locate both manifests relative to this script (…/plugins/shipkit/hooks/scripts).
here="$(cd "$(dirname "$0")" && pwd)"
plugin_json="$here/../../.claude-plugin/plugin.json"
changelog="$here/../../CHANGELOG.md"
# marketplace.json lives at the marketplace repo root (two levels above the plugin dir).
market_json="$here/../../../../.claude-plugin/marketplace.json"

[ -f "$plugin_json" ] || exit 0

ver_of() { sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$1" 2>/dev/null | head -1; }
pv="$(ver_of "$plugin_json")"
[ -z "$pv" ] && exit 0

# 1) Versions must match across the two manifests.
if [ -f "$market_json" ]; then
  mv="$(ver_of "$market_json")"
  if [ -n "$mv" ] && [ "$pv" != "$mv" ]; then
    echo "shipkit: version drift — plugin.json is $pv but marketplace.json is $mv. Bump both together so installers see the right version." >&2
    exit 2
  fi
fi

# 2) A version should have a matching CHANGELOG heading.
if [ -f "$changelog" ] && ! grep -q "\[$pv\]" "$changelog"; then
  echo "shipkit: plugin.json is $pv but CHANGELOG.md has no [$pv] section. Add a changelog entry so upgrades are legible." >&2
  exit 2
fi

exit 0
