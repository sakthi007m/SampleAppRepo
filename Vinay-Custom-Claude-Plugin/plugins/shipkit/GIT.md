# Git contract (shared by all shipkit skills & agents)

Client/project work — treat every commit as something a client may read and audit.

## Handling secret files — keys yes, VALUES never
When you encounter a file that holds secret values (`.env.local`, `.env.*.local`, `.env`, key/cert
files, a config with tokens/passwords/connection strings):
- **You may read and use the KEYS/variable names** — `DATABASE_URL`, `STRIPE_SECRET_KEY`,
  `NEXT_PUBLIC_API_BASE`. The names tell you what config the app expects; that's useful and safe to
  learn, reference, and document.
- **NEVER absorb, repeat, quote, log, echo, or write the VALUES.** Treat the right-hand side of any
  secret assignment as unseen. Don't put a value in chat, a summary, a doc, a commit, a work-log, or a
  file. If you must show a line, mask it: `STRIPE_SECRET_KEY=••••••` / `<redacted>`.
- **Learn on the keys only.** Building a picture of "this project needs X, Y, Z env vars" is good; that
  knowledge is names, never values. `.env.example` (names, empty values) is the safe source — prefer it.
- If a task seems to need a value, **don't read it out** — tell the user what's needed and let them
  supply/inject it. A leaked value can't be un-leaked.

## Never commit
- **No AI/attribution trailers** (`Co-Authored-By`, "Generated with Claude", etc.). Commits look
  developer-written. Nothing appended.
- **No secrets, ever** — `.env.local`/`.env.*.local`, tokens, keys, passwords, connection strings,
  client data. Secret in a diff → stop and tell the user, don't stage it. (A hook also blocks it;
  don't rely on it — check the diff yourself.)
- No generated/vendored dirs (node_modules, .next, dist, build, .expo, ios/Pods, etc.).

## Commit message — short, bullet, project-value framing
- **Subject ≤ ~50 chars**, imperative. Type prefix if the repo uses one (`feat:`/`fix:`/`chore:`).
  Ticket ref if given: `feat: add vessel filter (ABC-123)`.
- **Body = bullets**, one line each, framed by **what it enables**, not what you solved.
  - Good: `- users can now filter shipments by port`
  - Avoid: `- I investigated the reducer and found the state wasn't updating so I…`
- Ticket ref as a trailer when provided: `Refs: ABC-123`. Don't invent ticket numbers.
- 1–4 bullets. More than that → the commit's too big; split it.

Example:
```
fix: stop duplicate shipment rows on refresh (ABC-123)

- shipment list no longer double-counts after a hard refresh
- reduces support tickets about wrong totals

Refs: ABC-123
```

## Confirm before shared-state actions
- Commit only when asked. Never push/force-push/open a PR without explicit go-ahead.
- On the default branch (main/master) → create a branch first.
- Never `--no-verify` or bypass hooks unless the user explicitly asks.

## PR title / description (when asked)
- Title: subject-line style + ticket ref. Description: 2–5 bullets of what it enables + how verified
  + `Refs:` the ticket. No AI attribution. Scannable.

## Lacking git/project knowledge — go get it, don't stall
- Unsure of the commit convention? `git log --oneline -20` and match it. Branch model / host /
  ticket format? Detect it (`git remote -v`, branch names, existing PRs) or read CONTRIBUTING/README.
- Don't know a command/tool? Look it up, learn it, proceed — note it in `investigations/`. Ask the
  user only for a genuine decision, not a gap you can close yourself.
