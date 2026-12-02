# Meta-prompt: generate a stack-specific recipe FROM this repo

Use this to create a reusable `prompts/<name>.md` recipe for a recurring pattern in **this**
codebase — instead of assuming a canned one. The scaffolder runs this per detected pattern; a dev
can run it later when a new pattern emerges.

## When to generate one
A pattern earns a recipe when it (a) recurs across the repo and (b) has a right way that's easy to
get wrong. Detect candidates from the actual code, e.g.:
- an API/data-fetching pattern (a proxy/BFF layer, a query-hook convention, a fetch wrapper),
- a page/route/screen scaffolding pattern,
- an SSR/hydration or caching pattern,
- a form/validation, state, or navigation pattern.
Do NOT invent a pattern the repo doesn't have. No recurring pattern → no recipe.

## How to write it (grounded, not generic)
1. **Find 1–2 real examples in the repo** and read them fully. The recipe describes what the code
   *actually does* — cite `file:line`.
2. Write `prompts/<kebab-name>.md` with:
   - **Task** — one line: what this recipe produces.
   - **Reference** — the exact existing file(s) to mirror (`path`), named explicitly.
   - **Steps** — the real sequence, using the repo's actual names (constants, folders, helpers),
     not placeholders. If the repo has a 3-file convention, say which three and where.
   - **Rules / gotchas** — the mistakes this pattern punishes (e.g. keys that must match, a
     boundary not to cross, a constant to reuse).
   - **Verify** — how to confirm it works in THIS repo (the real build/test/run command).
3. Keep it terse and imperative. It should read like the repo's own docs, not a framework tutorial.

## Rules
- **Grounded in this repo only.** Never copy another project's recipe. If you've seen a similar
  pattern elsewhere, still re-derive it from the local code — names and constraints differ.
- One recipe per pattern; don't bundle unrelated ones.
- Add the new recipe to `CLAUDE.md`'s "See also" list so it's discoverable.
- Universal *tooling* knowledge that doesn't vary by repo (e.g. how to run an emulator) can stay a
  static reference like `mobile-e2e-and-run.md` — you only GENERATE recipes for repo-specific
  *patterns*, not for stable tool commands.
