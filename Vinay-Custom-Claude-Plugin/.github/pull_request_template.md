<!--
  Every box below must be ticked (or explicitly marked N/A with a reason) before this can be merged.
  An unchecked box is treated as "not done", not "forgot".
-->

## What this changes

<!-- One or two plain sentences. What can someone do now that they couldn't before? -->

## Why

<!-- The problem this solves. Link the issue: Closes #123 -->

Closes #

## How it was verified

<!-- What you actually ran, and the real result. "Should work" is not verification.
     If you couldn't verify something, say so here rather than leaving it implied. -->

```text
(paste the command and its output)
```

---

## Checklist

**Required — all must be ticked, or marked N/A with a one-line reason.**

- [ ] I ran `claude plugin validate ./plugins/shipkit --strict` and it passed
- [ ] I ran `claude plugin validate . --strict` and it passed
- [ ] I tested this by **restarting Claude Code** and using the change (the plugin loads from a
      cached copy — an edit alone proves nothing)
- [ ] **No secrets** in the diff — no tokens, keys, passwords, or connection strings, including in examples
- [ ] Commit messages follow [CONTRIBUTING.md](../CONTRIBUTING.md) — imperative subject, no AI or
      co-author trailers
- [ ] I stated above what I could **not** verify, rather than leaving it unsaid

**If you changed a skill or agent:**

- [ ] `name:` matches the directory / filename exactly
- [ ] No `": "` (colon-space) anywhere in the frontmatter `description:` — it silently breaks YAML
      and the file stops loading with no error
- [ ] Skill has `allowed-tools:` / agent has `tools:` and `model:`
- [ ] The description contains the words a developer would actually type, and no filler prose
      (it costs context on **every turn**)

**If you changed a version:**

- [ ] `plugin.json`, `marketplace.json`, and the top `CHANGELOG.md` entry all match
- [ ] `CHANGELOG.md` says what changed and **why**, not just what was touched

**If you changed a contract (`ENGINEERING.md`, `STYLE.md`, `GIT.md`, `VERSIONING.md`, `RUNTIME.md`):**

- [ ] I understand this changes behaviour **everywhere**, on every turn, for every skill
- [ ] Anything that isn't needed on every turn is placed **below the `END CORE` marker**

## Anything reviewers should look at closely?

<!-- A tradeoff you weren't sure about, a decision worth challenging, something you'd like a second
     opinion on. This is the most useful section of the PR — use it. -->
