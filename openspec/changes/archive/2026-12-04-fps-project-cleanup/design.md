# Design

## Context

The owner chose to retain final deliverables and the Unity cache. Universal Dev Kit manages task classification and approval state. Scene Authoring P1 retired the Director Benchmark harness. CampaignPeer still drives host and client validation. Scene Authoring P2 identifies the TacticalUiWorkshop gameplay HUD writer as an overwrite risk. The current Claude instructions match AGENTS.md byte for byte.

## Goals / Non-Goals

Remove verified redundant files and obsolete Editor authoring code. Make project rules concise and consistent. Preserve the authored game, final work, and components under active development.

## Decisions

### Project rules

- Keep the Universal Dev Kit integration block. Use its approval workflow and Fast Track where it allows them. Remove overlapping routine approval instructions.
- Require an approved flow for changes to gameplay behavior and an approved mockup for visual UI changes. One approval package may include both. Use the approved HUD as the visual source of truth.
- Allow the read-only dirty-scene preflight. Stop Editor-dependent read-only work if an authored scene is dirty. Keep Save Gate around modifying Editor work and tests. Keep background operation. Apply screenshot and playtest requirements to visible UI changes.
- Track a CLAUDE.md import of @AGENTS.md if the local copy still matches the starting AGENTS.md.
- Keep reports in Vietnamese. Retain final findings, decisions, open work, and verification results. Retain temporary evidence through sign-off and keep evidence required by final results.

### Files and evidence

- Remove Builds/DirectorBenchmark/{before,after,v2} after checking for active use. Keep Builds/CampaignPeer, Library, Temp, active Logs, UserSettings, agent and MCP configuration, and UDK state and specs.
- Remove and ignore confirmed LaTeX byproducts under GameThesisDoc with scoped patterns. Preserve TeX, images, bibliography, and PDFs.
- Inspect tracked and ignored review history. Remove duplicates and superseded drafts, captures, or logs when a final artifact covers their purpose and current work does not need them. Inspect mixed folders at file level. Keep final reports, original mockups and Blender sources, and required supporting evidence. Repair links to retained equivalents.
- Retain Documents/Feedback/57-feedback-playtest-2026-11-22.md and remove its identical Reports copy. Check FactoryLighting snapshots against the final lighting reports before removing redundant captures.
- Remove the seven Tanker desktop.ini entries and their imported metadata after checking dependencies. Use the Unity asset route for imported files and add narrow ignore rules. Preserve pre-existing recovery-scene deletions and other working changes.
- Verify containment and use the literal deletion allowlist. Reject reparse points and active processes where relevant. Delete local-only material only when its redundancy or origin as disposable output is documented.

### Editor code

- Remove Apply Gameplay HUD Only and Apply Survival Horror Design, the old gameplay layout implementation, and its exclusive helpers.
- Keep Save Authored Scenes, Apply Menu Design, active import tools and verification hooks. Update usage documentation that points to the retired commands.
- Verify caller retention and assembly compilation through the background Editor API. Run Save Gate before and after. This Editor-only task does not enter Play Mode or invoke a scene-writing layout menu.

## Risks / Trade-offs

- Ignore rules only control Git visibility. Classify material by provenance, completion, and current references.
- Defer candidates in active use or blocked by Editor state. Handle concurrent working changes separately and stage only this task's files.
- Removing tracked files compacts the checkout. Prior Git history remains available.
