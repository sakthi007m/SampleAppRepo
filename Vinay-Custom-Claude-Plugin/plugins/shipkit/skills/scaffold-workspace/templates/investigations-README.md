# Investigations

Saved research and debugging write-ups about {{PROJECT_NAME}}.

When Claude is asked to **save its findings** from a non-trivial investigation (a bug hunt, a
"how does X work" deep-dive, a perf trace), it drops a dated Markdown file here rather than
losing the analysis in chat history.

Convention:
- Filename: `YYYY-MM-DD-short-slug.md` (e.g. `2026-01-15-navigation-double-mount.md`).
- Start the file with the date and a one-line statement of what was asked.
- Cite code as `path:line` so it's traceable later.

These are notes, not source — they're not imported by the app and can go stale. Treat an old
investigation as a point-in-time observation; re-verify against current code before acting on it.
