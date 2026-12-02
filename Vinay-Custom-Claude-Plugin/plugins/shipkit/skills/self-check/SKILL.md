---
name: self-check
description: Audit the shipkit plugin itself for drift — version mismatch (plugin.json vs marketplace.json), stale README/descriptions, broken skill/agent cross-references, missing CHANGELOG entries, validation errors. Use for "check the plugin", "audit shipkit", or before a release. Advisory — fixes only what you approve.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, Edit, AskUserQuestion, TodoWrite
---

# Self-check (maintain shipkit itself)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, one-line findings, advisory) and
`${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md`. This audits **the plugin**, not a user project — run it from
the marketplace repo. Report drift most-severe first; fix only what the user approves.

## Step 1 — Gather the facts (one pass)
```bash
root="${CLAUDE_PLUGIN_ROOT}"                       # …/plugins/shipkit
market="$root/../../.claude-plugin/marketplace.json"
echo "=== versions ==="
grep '"version"' "$root/.claude-plugin/plugin.json" "$market" 2>/dev/null
echo "=== changelog top ==="; head -20 "$root/CHANGELOG.md" 2>/dev/null
echo "=== skills on disk ==="; ls "$root/skills"
echo "=== agents on disk ==="; ls "$root/agents" | sed 's/.md$//'
echo "=== hook scripts referenced vs present ==="
grep -o 'scripts/[a-z-]*\.sh' "$root/hooks/hooks.json" | sort -u
ls "$root/hooks/scripts"
```

## Step 2 — Check for drift (the recurring failure modes)
Report each as `where → problem → fix`:
1. **Version sync** — `plugin.json` `version` == `marketplace.json` version == top `CHANGELOG.md`
   `[x.y.z]`? Any mismatch is blocking (installers see the wrong version). (A hook guards this too.)
2. **Description freshness** — does `marketplace.json` description + the README "What's inside" table
   mention every skill/agent that exists on disk? Flag capabilities shipped but not advertised.
3. **Cross-reference integrity** — every skill/agent named in `work/SKILL.md`'s router and in
   `start-story` exists on disk; every `${CLAUDE_PLUGIN_ROOT}/X.md` reference resolves; skills that
   point to sibling skills ("use the `expo` skill") name a real one. Grep and verify.
4. **Hook wiring** — every script in `hooks.json` exists in `hooks/scripts/` and is executable
   (`chmod +x`); no orphan scripts referenced by nothing.
5. **Contract markers** — each contract that `work` loads core-only still has its `END CORE` marker
   (a lost marker silently reloads the whole file every turn).
6. **Frontmatter sanity** — no `description:` contains a raw `: ` that breaks YAML (drops all
   metadata silently); skills have `allowed-tools`, agents have `tools:` + a `model:`.

## Step 3 — Validate
```bash
claude plugin validate "${CLAUDE_PLUGIN_ROOT}" --strict 2>&1 | tail -5
```
Relay pass/fail + any error verbatim.

## Step 4 — Report + fix (advisory)
Summarize findings by severity (blocking drift → stale docs → nits). For each fixable one, offer the
exact edit; apply only what the user approves (AskUserQuestion for a batch). Don't auto-rewrite docs
wholesale. If clean, say so plainly.

## Token-cost note (platform reality)
For **plugin** skills there is no way to keep a skill routable while removing its description from
context: `disable-model-invocation: true` removes the description but also blocks Skill-tool routing,
and `skillOverrides` does not apply to plugin skills. So every routable skill's description is a fixed
per-turn cost — the only levers are **fewer skills** or **shorter descriptions**. Flag bloated
descriptions here; don't propose the (non-working) settings hacks.

## Notes
- This is the repeatable form of the manual audit — run it before any release and after adding a
  skill/agent. Pairs with the version-sync hook (which catches version drift live).
- Read-mostly: the only writes are approved fixes to the plugin's own files.
