# FPS Project Working Rules

## Precedence and design approvals

- Direct user instructions and approved designs override these rules and skill guidance.
- Before implementing: get gameplay flow approval for changes to gameplay behavior, interactables, quests, or narrative; get mockup approval for visible UI changes; get approval before generating images.
- Record which rules were applied when reporting verification.

## Unity workflow

- Use Unity-Skills first for Editor state, scenes, prefabs, serialized references, and GUIDs; use Codebase Memory first for C# architecture, symbols, and callers. Narrow searches before reading source and cross-check against files, Git status, and Editor state.
- Use the existing Unity Editor via API; ask permission before Play Mode or foreground actions that interrupt the user.
- Before Editor-dependent read-only tasks, check scene state; if an authored scene is dirty, report it and stop.
- Run Save Gate before and after Editor mutations and tests: save authored scenes, call `AssetDatabase.SaveAssets()`, skip Untitled/temporary scenes, and verify authored scenes are clean at the end.

## Art, UI, and gameplay authority

- Reuse existing assets, fonts, frames, icons, and prefabs; use marked greybox placeholders when missing and authored assets for final UI/props. Style UI via `SelectedUiTheme` (see `unity-ui-specialist`); use contextual HUD, decals, physical signage, or screen-space tags instead of world-space floating text.
- The server decides mission completion, phase, prerequisites, and Tank state; clients display state and send requests.

## Verification and reports

- Test changed multiplayer flows as both host and client and retain Editor test results.
- For visible UI changes, capture before/after Game views at 1080p and 4K and playtest the changed step.
- Write project reports in Vietnamese under `Reports/` (outside `Assets/`), citing code, scene state, playtest evidence, or inference; delete temporary review artifacts after sign-off.
