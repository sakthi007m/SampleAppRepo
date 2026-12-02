#!/usr/bin/env bash
# SessionStart(startup|resume): print a ONE-LINE nudge so a fresh session knows shipkit
# is available — without typing /shipkit:work and without hijacking non-frontend chats.
# Deliberately lightweight: only speaks up when the folder looks like frontend/JS work,
# stays silent otherwise, and never injects the full work-mode context (that stays opt-in).
# Output goes to stdout, which Claude Code adds as SessionStart context. Always exit 0.
set -uo pipefail

# We don't need the stdin payload, but SessionStart sends JSON — drain it so we don't block.
cat >/dev/null 2>&1 || true

cwd="$(pwd)"

# --- Is this a frontend/JS context? Check cwd, then one level of sibling/child dirs. ---
is_js_dir() { [ -f "$1/package.json" ]; }

frontend="no"
multi="no"
if is_js_dir "$cwd"; then
  frontend="yes"
else
  # multi-project / workspace root: any immediate child a JS project?
  for d in "$cwd"/*/; do
    [ -d "$d" ] || continue
    if is_js_dir "$d"; then frontend="yes"; multi="yes"; fi
  done
fi

# Silent on non-frontend folders — don't nudge in a backend/docs/unrelated repo.
[ "$frontend" = "no" ] && exit 0

# --- Already scaffolded? Look here and at the workspace root (multi-project docs live there). ---
scaffolded="no"
{ [ -f "$cwd/CLAUDE.md" ] || [ -f "$cwd/.claude/CLAUDE.md" ] || \
  [ -f "$cwd/../CLAUDE.md" ] || [ -f "$cwd/code/REPOS.md" ]; } && scaffolded="yes"

# --- Emit ONE line of context (plus a second only if not yet scaffolded). ---
if [ "$multi" = "yes" ]; then
  echo "shipkit: this looks like a multi-project folder. Type /shipkit:work (or just describe a frontend/mobile task) to load the toolkit — it will map the sub-projects and route your request."
else
  echo "shipkit: a frontend/mobile toolkit is available here. Type /shipkit:work (or just describe a build/debug/PR/standup/design task) to use it — you don't need to remember any other command."
fi

if [ "$scaffolded" = "no" ]; then
  echo "shipkit: this repo isn't scaffolded yet — /shipkit:work can write a CLAUDE.md so future sessions inherit your stack, conventions, and where you left off (no re-explaining each time)."
fi

exit 0
