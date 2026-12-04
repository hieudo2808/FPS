# fps-project-cleanup Specification

## Purpose
Keep repository instructions consistent and reduce stale output and tooling while preserving final deliverables and the authored game.

## Requirements

### Requirement: Consistent project rules

The repository SHALL share Unity Save Gate, scoped design approval, and evidence retention rules between agents.

#### Scenario: An agent reads project instructions

- **WHEN** Codex or Claude reads the project instructions
- **THEN** both use the same project rules and Universal Dev Kit handles task approval

### Requirement: Retain authoritative material

Cleanup SHALL preserve current inputs, final records, original source, and the Unity cache.

#### Scenario: Generated artifacts and duplicate reports qualify for removal

- **WHEN** obsolete outputs or duplicates qualify under the approved retention rules
- **THEN** cleanup removes them and preserves useful final evidence, CampaignPeer, and thesis sources and PDFs

### Requirement: Retire legacy gameplay HUD authoring

The Unity Editor integration SHALL retain its current save and menu authoring commands and leave the gameplay HUD layout in authored scenes and prefabs.

#### Scenario: The Editor loads current UI tools

- **WHEN** the project Editor scripts compile
- **THEN** Save Authored Scenes and Apply Menu Design remain available and both obsolete gameplay HUD rebuild commands are absent
