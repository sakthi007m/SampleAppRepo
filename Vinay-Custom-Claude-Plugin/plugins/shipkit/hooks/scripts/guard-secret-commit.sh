#!/usr/bin/env bash
# PreToolUse(Bash): block git commands that would stage/commit a secret env file.
# Matches the raw stdin JSON (no jq/node dependency). Fail-open by design.
set -uo pipefail

input="$(cat)"
# Only inspect Bash tool calls that look like a git add/commit.
printf '%s' "$input" | grep -q '"command"' || exit 0
printf '%s' "$input" | grep -Eq 'git[^"]*\b(add|commit)\b' || exit 0

# 1) Explicit secret env file named in the command → hard block.
if printf '%s' "$input" | grep -Eq '\.env(\.[a-z]+)?\.local\b|\.env\.production\b'; then
  echo "Blocked: this git command references a secret env file (.env.local / .env.production). Those must never be committed — they're gitignored for a reason. Stage only non-secret files." >&2
  exit 2
fi

# 2) Blanket stage (git add . / -A / --all) → block: it's how secrets & junk slip into client
#    repos. Stage explicit paths instead, after eyeballing them.
if printf '%s' "$input" | grep -Eq 'git[^"]*\badd\b[^"]*(\s\.(\s|"|\\|$)|-A\b|--all\b)'; then
  echo "Blocked: avoid blanket 'git add .' / 'git add -A' on client work — it's the usual way secrets, .env files, and generated junk get committed. Stage specific paths you've reviewed (e.g. 'git add src/foo.ts')." >&2
  exit 2
fi

exit 0
