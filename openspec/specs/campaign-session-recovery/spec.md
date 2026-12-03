# campaign-session-recovery Specification

## Purpose
Protect Unity Authentication at startup and restore the host's campaign and player state safely after a failed load or a room change.

## Requirements

### Requirement: Callsign independent of authentication

The game SHALL use a persistent SDK-valid Unity Authentication profile. The callsign SHALL remain editable independently of authentication, with any existing in-game name length limits.

#### Scenario: Saved callsign includes accents or punctuation

- **WHEN** the game restarts signed out after saving `Đức Nguyễn` or `Anh!`
- **THEN** Unity Authentication SHALL receive a valid profile and, after successful sign-in, the normal Relay Host and Join operations SHALL be available.

#### Scenario: An existing cached Unity profile is discoverable

- **WHEN** the player upgrades with a cached token in the SDK-valid legacy profile derived from the current callsign, or only the default profile has a cached token
- **THEN** the game SHALL reuse that SDK-managed session and SHALL retain the selected profile after future callsign edits.

### Requirement: Failed disk Resume preserves Retry

The host SHALL stage and validate disk Resume before changing the current campaign or replacing its in-memory checkpoint, and SHALL try the previous file when the primary is unreadable or invalid.

#### Scenario: Both disk copies are malformed

- **WHEN** the host has a usable in-memory checkpoint and both the primary and previous disk checkpoints are malformed
- **THEN** disk Resume SHALL show a failure and the host's subsequent Retry SHALL restore the existing in-memory checkpoint.

#### Scenario: Only the previous copy is valid

- **WHEN** the primary file is malformed and the previous checkpoint has a valid roster mapping
- **THEN** the host SHALL resume the previous checkpoint with its campaign state and eligible player state.

### Requirement: Persistent checkpoint member ownership

New checkpoints SHALL associate personal state only with a verified persistent player identity. On disk Resume, the host SHALL restore eligible state only to its verified owner and bind it to the current room's runtime ID. Same-room Retry and reconnect SHALL continue to use their established runtime records.

#### Scenario: Returning clients join in the opposite order

- **WHEN** A saves with 27 HP and B saves with 82 HP, later joins occur in reverse order, and the host resumes their checkpoint
- **THEN** A SHALL restore to 27 HP and B to 82 HP. Each SHALL receive their own saved ammunition and inventory.

#### Scenario: An unverified or missing player would share an old number

- **WHEN** a connected player has no verified matching owner, or a saved owner is absent and their old numeric ID is assigned to another player
- **THEN** the host SHALL NOT assign that saved state to the connected player. Unmatched players SHALL follow the existing spectator policy for schema 5. If there are no eligible matches, Resume SHALL preserve the current attempt.

#### Scenario: An earlier save has no persistent owners

- **WHEN** the host resumes a valid checkpoint from schema 1, 2, 3, or 4
- **THEN** the host SHALL restore campaign progress and claimed supplies and initialize participants with the chapter's safe arrivals and default player state. The original file SHALL stay available until a normal checkpoint write.
