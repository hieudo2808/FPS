# Campaign session recovery

## Why

The Windows CampaignPeer build reproduced three player-facing defects. A callsign can prevent the game from reaching Unity Authentication sign-in and Relay. Failed disk Resume can clear the active Retry checkpoint. A different connection order in a new lobby can restore a previous teammate's health, weapon ammunition, and inventory.

## What Changes

- Decouple the display callsign from the persisted Unity Authentication profile, with a one-time recovery path for cached legacy profiles.
- Validate and prepare disk Resume before replacing the in-memory checkpoint. Keep the existing primary and previous-file recovery order.
- Store a verified persistent owner on new campaign saves and match it on disk Resume. Restore campaign progress from versions 1 through 4 with fresh chapter-appropriate player state because their player snapshots have no persistent owners.
- Exercise the normal Relay Host, Join, Resume, Retry, and reconnect paths with isolated test data.

## Capabilities

### New Capabilities

- `campaign-session-recovery`: Stable Unity Authentication profiles and safe campaign checkpoint recovery across multiplayer rooms.

## Impact

Unity Authentication initialization, host-side session identity verification, campaign checkpoint serialization and restore, and targeted test coverage. The host remains authoritative. Peers use the same updated connection protocol. The implementation uses installed packages and existing feedback, without changing scene or UI assets.
