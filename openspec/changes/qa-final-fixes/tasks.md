# Tasks

## 1. Campaign fixes

- [x] 1.1 Rebase and apply the FILE_09 handoff hunk. Check paper and direct probe, linked reader, Journal and pin paths before and after verification and after a checkpoint rollback.
- [x] 1.2 Rebase and apply the paired Radio Log hunks in `CampaignHUD.cs` and `TeamInventoryUI.cs`. Preserve displayed cues through retry and refresh only the visible Radio Log on transcript changes.
- [x] 1.3 Implement the objective 13 source split, both answer groups and server validation. Update both languages and cover missing sources, wrong answers, legacy checkpoint recovery and lift access after success.

## 2. Loading and build identity

- [x] 2.1 Import the existing Factory export and assign it to the authored `MatchLoadingScreen` background references. Check opening load, waiting and reconnect text. Defer the Asylum inscription pending a suitable asset.
- [x] 2.2 Set `bundleVersion` to `0.2.0` and add the main menu identity line using the same commit and protocol values logged on startup.
- [x] 2.3 After the implementation commit, build one Windows x64 demo from a clean tree and retain the complete package, source SHA, identity, build result and checksum.

## 3. Verification and handoff

- [x] 3.1 Add focused Edit Mode regressions under `FPS.Tests.QaFinal` for FILE_09, Radio Log, objective 13, and menu identity. Run `compile-and-edit-mode` under `fps-unity.lock` with Save Gate before and after, and retain the fresh result summary and XML.
- [ ] 3.2 Run `host-client-file09-radiolog` on both peers, including objective 13's missing-source, wrong and successful attempts. Verify FILE_09 through paper, probe, Journal and retry. Observe D14 → D22 → D23 with the Radio Log open, test interruption and retry, and confirm the displayed D22–D23 entries persist.
- [x] 3.3 Run `loading-signage-captures`. Capture before and after Game views at 1080p and 4K for the changed loading, menu and campaign UI. Playtest the opening Factory load and record the Asylum signage exclusion.
- [ ] 3.4 Run `two-machine-smoke` manually with the same finished Windows package on two machines. Compare package hashes and log/menu identities, host and join, reach Factory, then return to the menu.
- [x] 3.5 Write `Reports/QA-Final-Fixes-2026-12-08.md` in Vietnamese with code, test and build evidence, remaining manual checks, any cross-batch hunks, and open risks. Leave the QA tracker to its owner.
