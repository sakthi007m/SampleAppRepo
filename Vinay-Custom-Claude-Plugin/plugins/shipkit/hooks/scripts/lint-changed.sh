#!/usr/bin/env bash
# PostToolUse(Write|Edit): best-effort eslint --fix of the JS/TS file just written.
# Non-blocking: never fail the turn on a lint hiccup. Extracts the path from raw stdin
# JSON with sed (no jq/node dependency).
set -uo pipefail

input="$(cat)"
# Pull the first "file_path":"..." value out of the payload.
file_path="$(printf '%s' "$input" | sed -n 's/.*"file_path"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -1)"
[ -z "$file_path" ] && exit 0

# Unescape JSON backslashes to a real OS path.
file_path="${file_path//\\\\/\\}"

case "$file_path" in
  *.ts|*.tsx|*.js|*.jsx|*.mjs|*.cjs) ;;
  *) exit 0 ;;   # only lint JS/TS
esac

# Walk up to the nearest package.json (the project root).
dir="$(dirname "$file_path")"
root=""
while [ -n "$dir" ] && [ "$dir" != "/" ] && [ "$dir" != "." ]; do
  if [ -f "$dir/package.json" ]; then root="$dir"; break; fi
  parent="$(dirname "$dir")"
  [ "$parent" = "$dir" ] && break
  dir="$parent"
done
[ -z "$root" ] && exit 0

if [ -x "$root/node_modules/.bin/eslint" ]; then
  ( cd "$root" && ./node_modules/.bin/eslint --fix "$file_path" ) 2>&1 || \
    echo "note: eslint reported issues in $file_path (non-blocking)."
fi

exit 0
