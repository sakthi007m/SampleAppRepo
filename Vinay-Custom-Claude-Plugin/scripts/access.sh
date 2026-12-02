#!/usr/bin/env bash
# Manage who can use shipkit. Always grants READ — the GitHub browser UI defaults to WRITE,
# which is why this script exists.
#
#   ./scripts/access.sh                      interactive menu (pick from a list, no retyping)
#   ./scripts/access.sh list
#   ./scripts/access.sh grant <github-username>
#   ./scripts/access.sh revoke <github-username>
#
# Needs the gh CLI, authenticated as the repo owner.

set -euo pipefail

REPO="keerthipativinaykumar/claude-plugins"

# ─── find the gh CLI (Windows / macOS / Linux) ────────────────────────────────────────────────
# Every variable is written as ${VAR:-} because `set -u` makes a bare unset variable a fatal
# error, and LOCALAPPDATA etc. do not exist outside Windows.

# Detect the OS. `uname -s` is not enough on its own: some Git Bash / WSL-adjacent setups report
# "Linux" while actually running on Windows, so check for Windows-only signals too.
UNAME="$(uname -s 2>/dev/null || echo unknown)"
if [ -n "${OS:-}" ] && [ "${OS:-}" = "Windows_NT" ]; then
  PLATFORM="windows"                     # Windows always sets OS=Windows_NT
elif [ -n "${SYSTEMROOT:-}" ] || [ -n "${WINDIR:-}" ] || [ -d "/c/Windows" ]; then
  PLATFORM="windows"
else
  case "$UNAME" in
    Darwin)               PLATFORM="mac" ;;
    MINGW*|MSYS*|CYGWIN*) PLATFORM="windows" ;;
    Linux)                PLATFORM="linux" ;;
    *)                    PLATFORM="unknown" ;;
  esac
fi

GH="${GH_BIN:-}"          # explicit override wins, if the caller set one

if [ -z "$GH" ] && command -v gh >/dev/null 2>&1; then
  GH="gh"
fi

if [ -z "$GH" ]; then
  for c in \
    "/c/Program Files/GitHub CLI/gh.exe" \
    "/c/Program Files (x86)/GitHub CLI/gh.exe" \
    "${PROGRAMFILES:-}/GitHub CLI/gh.exe" \
    "${LOCALAPPDATA:-}/GitHub CLI/gh.exe" \
    "${HOME:-}/AppData/Local/GitHub CLI/gh.exe" \
    "/c/ProgramData/chocolatey/bin/gh.exe" \
    "/c/Users/${USERNAME:-nobody}/scoop/shims/gh.exe" \
    "/opt/homebrew/bin/gh" \
    "/usr/local/bin/gh" \
    "/usr/bin/gh" \
    "/home/linuxbrew/.linuxbrew/bin/gh" \
    "/snap/bin/gh" \
    "${HOME:-}/.local/bin/gh"
  do
    [ -n "$c" ] || continue
    if [ -x "$c" ]; then GH="$c"; break; fi
  done
fi

if [ -z "$GH" ]; then
  echo "Could not find the gh command (GitHub CLI)."
  echo
  case "$PLATFORM" in
    windows)
      echo "Install it:  winget install --id GitHub.cli --source winget"
      echo
      echo "Already installed? Your terminal has a stale PATH — VS Code reads PATH when it starts,"
      echo "so close VS Code completely and reopen it (a new terminal is not enough)."
      ;;
    mac)
      echo "Install it:  brew install gh"
      ;;
    linux)
      echo "Install it:  sudo apt install gh     (Debian/Ubuntu)"
      echo "             sudo dnf install gh     (Fedora/RHEL)"
      echo "             sudo pacman -S github-cli  (Arch)"
      ;;
    *)
      echo "Install it:  https://github.com/cli/cli#installation"
      ;;
  esac
  echo
  echo "Or point straight at it:  GH_BIN=/path/to/gh bash scripts/access.sh"
  exit 1
fi

"$GH" auth status >/dev/null 2>&1 || { echo "Not logged in. Run: gh auth login"; exit 1; }

ME=$("$GH" api user --jq '.login' 2>/dev/null || echo "")

# ─── shared helpers ──────────────────────────────────────────────────────────────────────────

install_hint() {
  cat <<EOF

Send them:
  /plugin marketplace add $REPO
  /plugin install shipkit@internal-tools
  /shipkit:work

They must first authenticate their machine (private repo — the clone fails silently otherwise):
  gh auth login --hostname github.com --git-protocol https --web
  gh auth setup-git
EOF
}

show_access() {
  echo "Access to $REPO"
  echo
  printf "  %-26s %-8s %s\n" "USER" "ACCESS" "STATE"
  printf "  %-26s %-8s %s\n" "----" "------" "-----"
  "$GH" api "repos/$REPO/collaborators" \
    --jq '.[] | "  \(.login)|\(.role_name)|active"' 2>/dev/null \
    | while IFS='|' read -r l r s; do printf "  %-26s %-8s %s\n" "${l# }" "$r" "$s"; done
  "$GH" api "repos/$REPO/invitations" \
    --jq '.[] | "\(.invitee.login)|\(.permissions)|invited \(.created_at[0:10]), not accepted"' 2>/dev/null \
    | while IFS='|' read -r l r s; do printf "  %-26s %-8s %s\n" "$l" "$r" "$s"; done
}

# Everyone who currently has access or a pending invite, one per line (excluding you)
access_list() {
  {
    "$GH" api "repos/$REPO/collaborators" --jq '.[].login' 2>/dev/null || true
    "$GH" api "repos/$REPO/invitations" --jq '.[].invitee.login' 2>/dev/null || true
  } | grep -v "^${ME}$" | sort -u
}

do_grant() {
  local user="$1"
  if ! "$GH" api "users/$user" >/dev/null 2>&1; then
    echo "No such GitHub user: $user"; return 1
  fi

  # 'pull' is the API's name for read access. Never 'push' — that allows direct commits.
  "$GH" api -X PUT "repos/$REPO/collaborators/$user" -f permission=pull >/dev/null

  # Read it back. The invitations list is eventually consistent, so retry before concluding.
  local actual="" pending=0
  for _ in 1 2 3 4 5; do
    actual=$("$GH" api "repos/$REPO/invitations" \
      --jq ".[] | select(.invitee.login==\"$user\") | .permissions" 2>/dev/null || true)
    [ -n "$actual" ] && break
    sleep 2
  done
  if [ -z "$actual" ]; then
    actual=$("$GH" api "repos/$REPO/collaborators/$user/permission" --jq '.permission' 2>/dev/null || echo unknown)
    # 'none' = invited but not yet accepted. Expected, not a failure.
    [ "$actual" = "none" ] && { pending=1; actual="read"; }
  fi

  if [ "$actual" != "read" ] && [ "$actual" != "pull" ]; then
    echo "WARNING: permission came back as '$actual', not read. Fix it before they accept."
    return 1
  fi

  if [ "$pending" -eq 1 ]; then
    echo "Invited $user with read access (not active until they accept)."
  else
    echo "$user now has read access."
  fi
  install_hint
}

do_revoke() {
  local user="$1" removed=0
  # A pending invite is cancelled by id; an accepted collaborator is deleted by username
  local id
  id=$("$GH" api "repos/$REPO/invitations" \
    --jq ".[] | select(.invitee.login==\"$user\") | .id" 2>/dev/null || true)
  if [ -n "$id" ]; then
    "$GH" api -X DELETE "repos/$REPO/invitations/$id" >/dev/null && \
      echo "Cancelled the pending invitation for $user." && removed=1
  fi
  if "$GH" api -X DELETE "repos/$REPO/collaborators/$user" >/dev/null 2>&1; then
    echo "Removed $user as a collaborator." && removed=1
  fi
  if [ "$removed" -eq 1 ]; then
    echo "Note: anything they already cloned stays on their machine."
  else
    echo "$user had no access to remove."
  fi
}

confirm() {
  local reply
  read -r -p "$1 [y/N] " reply
  [ "$reply" = "y" ] || [ "$reply" = "Y" ]
}

# ─── interactive menu (default when run with no arguments) ────────────────────────────────────

menu() {
  while true; do
    echo
    show_access
    echo

    # Build a numbered list so you pick instead of typing a username.
    # Not `mapfile` — that needs bash 4+, and macOS still ships bash 3.2 by default.
    users=()
    while IFS= read -r line; do
      [ -n "$line" ] && users+=("$line")
    done < <(access_list)
    if [ "${#users[@]}" -gt 0 ]; then
      echo "  Revoke by number:"
      local i=1
      for u in "${users[@]}"; do printf "    [%d] %s\n" "$i" "$u"; i=$((i+1)); done
      echo
    fi
    echo "  [a] add someone    [r] refresh    [q] quit"
    echo
    read -r -p "> " choice

    case "$choice" in
      q|Q|"") echo "Bye."; return 0 ;;
      r|R) continue ;;
      a|A)
        read -r -p "GitHub username (not an email): " newuser
        [ -z "$newuser" ] && { echo "Nothing entered."; continue; }
        # Validate before inviting — a typo creates a dead invitation
        if ! "$GH" api "users/$newuser" >/dev/null 2>&1; then
          echo "No such GitHub user: $newuser"; continue
        fi
        local realname
        realname=$("$GH" api "users/$newuser" --jq '.name // "no name set"' 2>/dev/null)
        echo
        echo "  Found: $newuser ($realname)"
        echo "  They will get READ access — install and use the plugin, open issues. No push."
        confirm "  Invite them?" && do_grant "$newuser" || echo "Cancelled."
        ;;
      [0-9]*)
        local idx="$choice"
        if [ "$idx" -ge 1 ] 2>/dev/null && [ "$idx" -le "${#users[@]}" ]; then
          local target="${users[$((idx-1))]}"
          echo
          echo "  Remove access for: $target"
          confirm "  Are you sure?" && do_revoke "$target" || echo "Cancelled."
        else
          echo "No such number."
        fi
        ;;
      *) echo "Not an option." ;;
    esac
  done
}

# ─── entry point ─────────────────────────────────────────────────────────────────────────────

[ $# -eq 0 ] && { menu; exit 0; }

ACTION="$1"; USER_ARG="${2:-}"
usage() { echo "usage: $0 [list | grant <user> | revoke <user>]   (no arguments = interactive menu)"; exit 1; }

case "$ACTION" in
  list) show_access ;;
  grant)
    [ -z "$USER_ARG" ] && usage
    echo "Granting READ access to $USER_ARG on $REPO"
    echo "  they can: install and use the plugin, read the code, open issues"
    echo "  they cannot: push, merge, or change settings"
    confirm "Continue?" || { echo "Cancelled."; exit 0; }
    do_grant "$USER_ARG"
    ;;
  revoke)
    [ -z "$USER_ARG" ] && usage
    echo "Removing $USER_ARG from $REPO"
    confirm "Continue?" || { echo "Cancelled."; exit 0; }
    do_revoke "$USER_ARG"
    ;;
  *) usage ;;
esac
