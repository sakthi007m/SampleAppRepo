# Maintainer scripts

For the repo owner. Not needed to *use* shipkit — only to manage who can.

## Who can use this plugin

This repo is **private**. People install shipkit by being added as **read-only collaborators**:
they can install and use it, and nothing else.

**Just run it with no arguments** — it shows who has access and lets you pick from the list instead
of typing a username:

| Where | Command |
|---|---|
| **macOS / Linux** | `./scripts/access.sh` |
| **Windows** (PowerShell / VS Code terminal) | `bash scripts/access.sh` |
| **Windows** (Git Bash) | `./scripts/access.sh` |

On Windows, `./script.sh` doesn't work in PowerShell — the `#!/usr/bin/env bash` line is a Unix
feature, so name `bash` explicitly. Works with the bash that ships with Git for Windows.

It's tested against **bash 3.2** (macOS's default) as well as bash 5, so it avoids `mapfile` and
other bash-4-only features.

**If it can't find `gh`:** the terminal has a stale PATH — VS Code reads PATH at startup, so a fresh
install needs VS Code fully closed and reopened. The script checks the standard install locations as
a fallback, and you can always point straight at it:

```bash
GH_BIN="C:/Program Files/GitHub CLI/gh.exe" bash scripts/access.sh   # Windows
GH_BIN=/opt/homebrew/bin/gh ./scripts/access.sh                      # macOS
```

```text
  USER                       ACCESS   STATE
  ----                       ------   -----
   keerthipativinaykumar     admin    active
   SANJAISIVA                read     active
   SanjaisivaNataraj         read     invited 2026-08-14, not accepted

  Revoke by number:
    [1] SANJAISIVA
    [2] SanjaisivaNataraj

  [a] add someone    [r] refresh    [q] quit
```

You're deliberately left out of the revoke list, so you can't remove your own access by mistyping.

Direct commands still work if you prefer them:

```bash
./scripts/access.sh list                 # who has access, including pending invites
./scripts/access.sh grant <username>     # invite with READ access
./scripts/access.sh revoke <username>    # remove, or cancel a pending invite
```

`grant` and `revoke` ask for confirmation first. `list` is read-only.

### Why not a checkbox list in the GitHub UI?

GitHub Actions inputs support only `string`, `choice`, `boolean`, `number`, and `environment`.
`choice` options must be **hardcoded in the YAML**, so they cannot be filled from a live list of
users, and there is no multi-select or checkbox input type. That's why the pick-from-a-list
experience lives in this script rather than the Actions tab.

### Why not just use the GitHub website?

**The browser "Add people" dialog does not show the permission picker** — it appears on the *next*
screen, and skipping it grants **write**, which lets someone push directly to `master`. That has
already happened once here. This script always sets read, then **reads the value back to confirm**.

The confirmation step matters because the API is asymmetric: you *set* `permission=pull` but it
*reports* `read`. A write with no read-back isn't proof.

### What a person needs to do after being invited

**They must authenticate their machine to GitHub FIRST.** This repo is private, so the clone needs
credentials — and Claude Code runs with prompts disabled, so it fails instantly rather than asking
for a login. Everyone hits this; send them these steps up front.

In a **normal terminal** (not inside Claude Code):

```bash
# install the GitHub CLI — apt / dnf / pacman / brew / winget depending on their OS
sudo apt install gh -y

gh auth login --hostname github.com --git-protocol https --web
gh auth setup-git

# this MUST print the repo details before going further
gh repo view keerthipativinaykumar/claude-plugins
```

Then in Claude Code:

```text
/plugin marketplace add keerthipativinaykumar/claude-plugins
/plugin install shipkit@internal-tools
```

Restart Claude Code, then `/shipkit:work`.

### When it fails for them

| Error they see | Cause | Fix |
|---|---|---|
| `could not read Username for 'https://github.com'` / `terminal prompts disabled` | no credentials on the machine | the `gh auth login` steps above |
| `No ED25519 host key is known` / `Host key verification failed` | tried SSH, GitHub not in `known_hosts` — needs a one-time interactive trust a background process can't give | use **HTTPS + gh**, not SSH |
| `Repository not found` **after** a successful login | logged in as the wrong GitHub account, or not invited | `gh auth status` shows who they are; check `access.sh list` |
| Marketplace won't re-add after a failure | the failed entry is cached | remove it in `/plugin` → Marketplaces (trash icon), then add again |

Use the short `owner/repo` form, not the full `.git` URL — it avoids protocol ambiguity.

## Doing this from a browser instead

`.github/workflows/manage-access.yml` does the same thing from the Actions tab — useful when you're
away from your machine.

**It is disabled until you add a token, on purpose.** A workflow's built-in token cannot manage
collaborators, so it needs a Personal Access Token in the `ACCESS_PAT` secret. That token can change
repo settings and sits in your settings until it expires.

**Prefer the script when you're at your own keyboard** — it uses your existing `gh` login and stores
nothing. Set up the PAT only if browser access is genuinely worth that trade. Setup steps are in the
comments at the top of the workflow file.

## Notes

- `gh` may not be on `PATH` inside an editor that cached an older environment. The script falls back
  to `C:\Program Files\GitHub CLI\gh.exe` automatically.
- **Revoking access does not un-clone anything.** Whatever someone already pulled stays on their
  machine — the same is true of any git host.
- Branch protection rulesets **do not work on this repo**: GitHub restricts them to paid plans for
  private repos. Access control here comes from collaborator permissions alone.
