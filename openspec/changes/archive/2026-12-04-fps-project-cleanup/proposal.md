# Streamline FPS project maintenance

## Why

Old build and review output occupies most of the recoverable workspace space. Overlapping agent rules make routine approvals unclear. An old HUD authoring path can overwrite the scene-authored layout.

## What Changes

- Give Codex and Claude one source of project rules for approvals, inspection, Unity saves, and evidence retention.
- Remove generated output and redundant files while preserving final reports, thesis material, current validation inputs, CampaignPeer, and the Unity cache.
- Retire the Editor commands that rebuild the gameplay HUD by object name.

## Capabilities

### New Capabilities

- fps-project-cleanup defines the maintenance, retention, and Editor tooling contracts.

## Impact

Repository guidance, ignore rules, local output, and Editor-only authoring code. Existing scenes, prefabs, gameplay, network behavior, and other tasks' work are outside the implementation scope.
