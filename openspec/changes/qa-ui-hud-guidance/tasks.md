# Tasks

## 1. Pure rules and tests

- [x] 1.1 `ControlsGuide` card list and opening schedule (0/12/30/60 s, combat hides for the session)
- [x] 1.2 `CampaignHintPacer` (reset on objective/chapter, proximity 18 m, pause rules, answer at 75 s only on request)
- [x] 1.3 `HintKeyText` replaces `[F]`/`[V]` with current bindings
- [x] 1.4 `MissingFilesList` per chapter (completed: titles; current: count; unreached: absent)
- [x] 1.5 Edit Mode tests `FPS.Tests.HudGuidance.HudGuidanceTests` for 1.1–1.4 and the lift waypoint rule

## 2. HUD and journal (after qa-content commits its CampaignHUD hunks)

- [x] 2.1 Key card stack in `CampaignHUD` from existing keycap, plate and font
- [x] 2.2 Journal Controls tab and answer row in `TeamInventoryUI`; Evidence tab missing files
- [x] 2.3 Hint band uses the pacer and key substitution; "[F] Hold to confirm" before the press
- [x] 2.4 Reader drops on `DamageFeedbackReceived`, remembers document and scroll
- [x] 2.5 Laboratory Encounter + `evidenceTransmitted` targets `boardingArea`
- [x] 2.6 Apply the `CampaignInteractable` hold prompts after qa-content (R1-10)

## 3. Verification

- [x] 3.1 Compile and Edit Mode through Unity-Skills REST under the shared Unity lock
- [ ] 3.2 Host + client Play Mode of the opening, a hold, a hint, a hit while reading, the journal and the lift waypoint
- [x] 3.3 1080p and 4K captures before/after; report in Reports/
