# FPS Project Working Rules

## Project authority

- Follow explicit user instructions and approved designs. Project decisions take precedence over generic skill defaults.
- Complete authorized work independently. Don't ask when you still can do it yourself.

## Assets and UI

- Reuse existing art and approved designs. Do not improvise models, icons, textures or other artwork from primitives, procedural shapes or generated substitutes without an explicit request.
- If suitable artwork is missing, preserve the existing visual where possible, complete independent work and report the missing asset. Use temporary blockouts only when requested.
- Create technical assets such as prefabs, materials and ScriptableObjects as needed to implement the requested behavior using existing visuals.
- Style UI through `SelectedUiTheme`.

## Verification

- For implementation changes, verify compilation and check for new runtime Console errors in the affected flow.
- Test changed multiplayer flows as host and client. Retain relevant Editor test results.
- For visible UI changes, capture before/after Game views and playtest the changed interaction.
- Report checks performed, results and remaining gaps. Never treat unavailable checks as passed.

## Reports

- When a project report is requested or required, write it in Vietnamese under `Reports/`, outside `Assets/`.
- Cite evidence and distinguish observations from inference. Remove temporary review artifacts after sign-off.
