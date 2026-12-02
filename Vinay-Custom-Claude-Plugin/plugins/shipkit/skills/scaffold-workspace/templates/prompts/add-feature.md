# Prompt: add a feature (stack-agnostic)

<!-- The scaffolder adapts this to the repo's actual feature/folder convention. The point is to
     make Claude FOLLOW the existing pattern, not invent a new one. Fill {{...}} from the repo. -->

## Task
Add **`<feature>`** — {{one line: what it does}} — following {{PROJECT_NAME}}'s existing
conventions. Reference an existing similar feature: {{EXAMPLE_FEATURE_PATH}}.

## Before writing
1. Open the reference feature above and mirror its structure exactly: where do its
   {{screens/routes}}, {{data hooks}}, {{components}}, {{types}}, and {{tests}} live, and how are
   they named?
2. Identify the data source and the app's data pattern ({{TanStack Query hook / SWR / context /
   direct fetch}}). Reuse it — do not introduce a new data-fetching mechanism.

## Steps (adapt to the detected convention)
1. **{{Route/Screen}}** — add it where routes/screens are registered ({{router file / navigator}}).
2. **Data layer** — add the {{hook/query}} in {{DATA_DIR}} using the app's pattern; put shared
   types in {{TYPES_DIR}}.
3. **UI** — build components in {{COMPONENTS_DIR}}, matching the existing styling approach
   ({{Tailwind/NativeWind/styled}}).
4. **Wire state** if needed via {{the app's state solution}} — don't add a new one.

## Rules
- Write code that reads like the surrounding code — match naming, structure, and idioms.
- Don't redefine shared types/enums locally; import the existing ones.
- Keep the change focused; don't refactor unrelated code.
- {{OMIT IF NOT MOBILE:}} If the feature touches native modules, note that it needs a rebuild
  (`run-android`/`run-ios`), not just a Metro reload.

## Verify
- {{typecheck/lint/build command}} stays green.
- Exercise the real {{route/screen}} — see `prompts/mobile-e2e-and-run.md` (mobile/E2E) or run
  the web app and drive the flow. Don't declare done on a passing typecheck alone.
