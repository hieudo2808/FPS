# FPS Project Working Rules

## Scope and approvals

- Direct user instructions and approved designs take precedence over these project rules and skill guidance.
- Universal Dev Kit handles task classification, approval, and verification. Use Fast Track where its policy allows it. Include the gameplay flow in the approval package when changing gameplay behavior, interactables, quests, or narrative. Include the mockup when changing visible UI. Obtain those design approvals before implementation.
- Keep edits within the approved scope. Read the relevant skills. Record which rules were applied when reporting verification.

## Unity workflow

- Use Unity-Skills first for Editor state, scenes, prefabs, serialized references, and GUIDs. Use Codebase Memory first for C# architecture, symbols, and callers. Narrow the search before reading source. Cross-check index results against current files, Git status, and Editor state.
- Work in the background through APIs, CLI tools, and logs. Preserve the user's foreground focus. Use the existing Editor when available. Foreground work and Play Mode that might interrupt the user require their permission.
- Check scene state before an Editor-dependent read-only task. If an authored scene is dirty, report it and stop the Editor-dependent work.
- Run Save Gate before and after Editor mutations and tests. Save authored scenes and call `AssetDatabase.SaveAssets()`. Skip Untitled and temporary scenes. Verify authored scenes are clean at the end.

## Art and UI

- Reuse existing assets, fonts, frames, icons, and prefabs. Use marked greybox placeholders when an asset is missing. Use authored assets for final UI and props. Get approval before generating images.
- Follow approved visuals and the project theme. Use white for primary information, orange for immediate action, red for danger, and gray for secondary information. Use one main font, one numeric font, three type sizes, and 9-sliced panels. Use the shared theme for styling.
- Show contextual HUD information and follow the approved HUD for health and infection. Use decals, physical signage, or screen-space tags instead of world-space floating text.

## Verification and evidence

- The server decides mission completion, phase, prerequisites, and Tank state. Clients display state and send requests. Test changed flows as both host and client and retain the Editor test results.
- For visible UI changes, capture before and after Game views at 1080p and 4K and playtest the changed step.
- Write project reports in Vietnamese in `Reports/`, outside `Assets/`. Cite code, scene state, playtest evidence, or inference as appropriate. Keep final decisions, reports, and supporting evidence needed to understand or verify them. Delete redundant temporary review evidence after sign-off.
