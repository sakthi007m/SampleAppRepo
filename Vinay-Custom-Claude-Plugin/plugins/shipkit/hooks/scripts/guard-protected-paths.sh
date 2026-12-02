#!/usr/bin/env bash
# PreToolUse(Write|Edit): block edits to generated/vendored dirs and secret files.
# Blocks by exiting 2 with an explanation on stderr (fed back to Claude).
#
# We match against the RAW stdin JSON rather than parsing it: the file path appears
# literally in the payload, and grepping avoids depending on jq/node and sidesteps
# JSON backslash-escaping differences between Windows and POSIX paths. Fail-open by
# design — a guard must never wedge every edit if something unexpected arrives.
set -uo pipefail

input="$(cat)"
# Normalize backslashes to forward slashes so Windows and POSIX paths match one set of patterns.
norm="${input//\\\\//}"     # JSON-escaped "\\" -> "/"
norm="${norm//\\//}"        # any lone "\" -> "/"

# Only act when this is actually a file-writing tool call carrying a file_path.
printf '%s' "$norm" | grep -q '"file_path"' || exit 0

# Generated/vendored dirs across React/Next.js/RN/Expo. Matched anywhere in the path.
if printf '%s' "$norm" | grep -Eq '"file_path"[^"]*"[^"]*(/node_modules/|/\.next/|/dist/|/build/|/coverage/|/\.expo/|/android/\.gradle/|/android/app/build/|/ios/Pods/|/ios/build/|\.tsbuildinfo)'; then
  echo "Blocked: this writes to a generated/vendored artifact (node_modules, .next, dist, build, coverage, .expo, android/*/build, ios/Pods, *.tsbuildinfo). Never edit those — change the source that produces them." >&2
  exit 2
fi

if printf '%s' "$norm" | grep -Eq '"file_path"[^"]*"[^"]*\.env(\.[a-z]+)?\.local"'; then
  echo "Blocked: this writes to a secret env file (.env.local). Edit .env.example (placeholders) instead and have a human set the real values." >&2
  exit 2
fi

exit 0
