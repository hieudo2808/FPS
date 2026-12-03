# Tasks

## 1. Authentication

- [x] 1.1 Add profile selection and one-time cached-profile migration to the normal Unity Services initialization path.
- [x] 1.2 Regress valid, invalid and changed callsigns, cached legacy and default sessions, and newly installed profiles.

## 2. Checkpoint recovery

- [x] 2.1 Stage disk load and restore validation before publishing a replacement checkpoint or mutating campaign and player state.
- [x] 2.2 Add schema 5 verified owner fields and migration for versions 1 through 4. Preserve backup loading and test real files through the normal checkpoint APIs.
- [x] 2.3 Connect authenticated Unity Session ownership to the host registry, preserve verified identity for retained players, and add bounded proof validation and cleanup.
- [x] 2.4 Restore personal state by verified owner, register runtime snapshots under current IDs, and cover the legacy, unmatched, absent and in-session Retry cases.

## 3. Verification

- [x] 3.1 Add the scoped UDK test runner using the existing Unity test path. Run the focused Unity Edit Mode suite and fail on compile errors, no tests collected or test failures. Use the existing editor or an isolated checkout and apply the Save Gate before and after.
- [ ] 3.2 Test an updated host and two clients through the regular Relay flow with separate Unity identities. Confirm the accented and punctuation callsigns reach Host and Join, reverse the two clients in a new room, verify health, ammo and inventory, and cover in-room reconnect. Verify that a peer cannot update the other account's MPS player property.
- [ ] 3.3 In an isolated save location, confirm primary and backup behavior, Retry after failed Resume, and legacy Resume. Capture Unity logs and write the Vietnamese verification report under Reports.
