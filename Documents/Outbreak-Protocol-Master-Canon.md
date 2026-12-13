# Outbreak Protocol — Master Canon

This Markdown is the single English runtime-content source for the three-chapter campaign. The three Word documents are reference archives only. Unity stores the same stable IDs in `CampaignContentCatalog`; the server replicates IDs and state, never document text.

Authoring: edit the `FILE_XX` paragraphs, numbered objective bullets or `DXX` dialogue bullets without renumbering IDs or changing these headings. Apply reviewed text fields to `CampaignContentCatalog` through UnitySkills SerializedObject setters; validate against the Markdown and review the VI translation alongside EN. Preserve gameplay links, choices, icons and audio references. The former Import English Canon source is absent from the current Missions/Editor folder; do not assume that old menu is available. VI is maintained in the catalog; EN remains the runtime language.

This document specifies the target behavior, not a claim that every runtime/visual/multiplayer acceptance test has passed. Tank staging, UI prefab polish and multi-peer verification remain separate implementation work.

## Canon

T-9 is a fictional pathogen. The official Biohazard Response Team (BRT) deploys the four-person Vanguard squad to recover evidence from a quarantined factory. Shipment T9-17 leads to Northbridge Care Institute, where altered records expose a hidden B2 level. Laboratory B2 stores the original E-02 archive. An anonymous client orders a sample-only export and removal of patient fields; Command rejects the concealment order. Vanguard transmits a complete copy, secures both evidence cases and leaves. The quarantine remains. There is no cure, purge, NPC escort or “save every patient” ending.

| Player character | Runtime codename |
|---|---|
| Brimstone | Mason |
| Sage | Doc |
| Gekko | Vega |
| Clove | Raven |

Command (Bộ chỉ huy) is the BRT radio coordination role, with no personal name displayed. Dr. Adrian Cole, Marcus Hale and Maya Reed are confirmed dead in the incident ledger and related records. They are not spawned as NPCs.

## Names and dialogue voice

Mason, Doc, Vega and Raven are operative nicknames, used across character selection, the squad HUD and campaign records. Brimstone, Sage, Gekko and Clove identify the existing character assets and stable enums only. Vanguard is the squad callsign. Command is a role over radio; no personal coordinator name is needed. Cole, Hale and Reed retain their full names in evidence because those records establish who they were and what happened to them.

**Operative voices.** Mason leads breaches, speaks sparingly and looks out for the squad. Doc is the field medic, notices the people in the records and speaks with quiet anger. Vega handles power and systems, speaks precisely and sounds a little nervous. Raven specializes in records and speaks with dry scepticism.

Weapon display names remain Classic, Vandal, Operator, Odin, Bucky and Warden. These are the project's weapon names; do not infer real firearm models from them or rename stable asset/network identifiers for a copy edit.

Command uses brief spoken phrases. During danger, give the immediate action. For investigation, keep one finding and at most one short next step. Do not join clauses with semicolons or repeat detail already available in objectives and Files. The current copy uses 3–12 English words per cue as an editing target, not a universal reading-speed rule. Chapter titles and HUD terms stay out of spoken lines. The anonymous client is terse and focused on what the export excludes; Command's refusal is an order to preserve the complete record. Files retain their distinct procedure, official record, email and personal-letter registers. Dialogue must respect the evidence available at its trigger; a record of a live transfer does not establish that the patient is still alive.

Radio copy is authored in at most two lines of 40 characters each, counting the speaker prefix on the first line. In the dialogue list below, `<br>` marks the authored newline stored in the catalog. Check actual wrapping at 1080p and 4K after edits. A cue fitting the panel is not evidence that a player under combat pressure can read it comfortably.

## Technology contract

Netcode for GameObjects 2.13.1 is server authority; Input System 1.20.0 supplies F/I/Esc; UGUI 2.5 + TextMeshPro present HUD, reader and debrief; AI Navigation 2.0.14 validates Tank arenas; Unity Test Framework 1.7.0 and Multiplayer Playmode 2.0.2 cover verification. ScriptableObjects hold this catalog and dialogue. Checkpoints continue the existing atomic JSON format. No Localization package or Timeline package is introduced.

## Chapter beats

1. **Cold Ledger / Factory:** isolate the production branch, engage the cold-store backup, start the generator, reconcile AL-04/K6, survive a mandatory Tank, secure the T9-17 case and open the service route.
2. **Those Who Never Left / Northbridge Care Institute:** read the desk log, recover the service fuse, fit it and restore power at the service fuse box, identify P046, prove the mortuary contradiction and call B2. The Tank can be evaded.
3. **The Unmapped Floor / Laboratory B2:** read the index, allocate safe power, verify the original E-02 archive and secure its case. The client issues the suppression order at case pickup, and Command refuses. The squad then transmits while a Tank creates pressure. Killing that Tank is not required.

## Incident timeline

| Relative event | Record / consequence |
|---|---|
| Before the breach | Cole files a stop-work request; Hale retains records; Reed documents electrical and lift faults. |
| 02:40, incident night | AL-04/K6 is received at Northbridge against C12/P046. |
| 03:05 | Public mortuary entry marks P046 deceased. This is an altered record, not confirmation of death. |
| 03:50 | The same P046 wristband is recorded in a living transfer to B2. |
| Containment failure | Quarantine shutters close; the unopened T9-17 case returns to factory storage. |
| After the breach | The E-02 incident ledger confirms Cole, Hale and Reed dead; patient outcomes beyond documented transfers remain unresolved. |
| Vanguard insertion | BRT recovers the chain of evidence across Factory, Northbridge and B2. |
| E-02 case pickup | The anonymous client demands suppression. Command rejects the order. |
| Lab transmission | The full copy reaches BRT custody. |

No calendar date, cure mechanism or unsupported patient outcome is implied by these records.

## Files (stable IDs 1–21)

A required file may be discovered from its physical source or its registered objective console. An optional file has only a physical source. Each body below is the full English reader text; the catalog also contains an EN/VI field pair.

### FILE_01 · Factory Utilities Procedure · FACTORY · REQUIRED

Night operator — Maya Reed. Isolate the PRODUCTION branch at the west breaker before touching the backup feed. Then engage BACKUP COLD STORE at the east breaker and start the generator. Do not isolate the cold store itself: its monitor and sealed cargo must remain refrigerated. The green generator lamp shares an alarm return and can light before the contactor closes; check the physical lever. Logistics must reconcile the shipment and seal independently. Keep the T9-17 case sealed until both checks are complete. Report any instruction to bypass this sequence in the shift ledger.

### FILE_02 · Delivery Manifest · FACTORY · REQUIRED

Dispatch copy. Shipment AL-04; security seal K6; lot T9-17. Destination: Northbridge Care Institute, service receiving entrance. Scheduled intake: 02:40, group C12. Security release: Marcus Hale. The public cargo description is temperature-controlled medical stock. Do not replace this page with the contractor's abbreviated receipt: that copy omits the receiving group and service entrance. A return instruction has been added in blue ink: if receiving refuses the sealed case, retain it in factory cold storage and leave the delivery record attached. Neither the seal number nor the destination may be changed by telephone.

### FILE_03 · B2 Transfer Addendum · FACTORY · REQUIRED

Route amendment to AL-04, seal K6. Receiving authority: Dr. Adrian Cole, technical level B2 beneath Northbridge. The sample case was returned unopened to factory cold storage after the internal quarantine shutters closed. Its movement record remains valid and must travel with it. Patient-linked records stayed at the institute under group C12; they are not included in this case. B2 is absent from the public visitor directory. Any recovery team must retain this addendum with the original seal receipt. The contractor requested a sample-only return. Security has not authorized removal of the supporting records.

### FILE_04 · Northbridge Security Desk Log · ASYLUM · REQUIRED

**02:40** — Received **AL-04**, seal **K6**, group **C12**, service entrance. Logged against receiving time, not appointment time. — Public admissions suspended. Technical intake continues through service. — Intake sheets: upper records room. Needs lower service power. Replacement fuse: ground-floor maintenance storage. — No discharges through this desk tonight. — M. Hale: keep the public log and technical supplement together. Contractor asked for the public log only.

### FILE_05 · Upper Records Intake Sheet · ASYLUM · REQUIRED

Upper records — night intake sheet, service entrance. **P041**: group **C08**, received **01:20**, wristband **W-0241**. Ward 3, stable. **P046**: group **C12**, received **02:40**, wristband **W-0246**. Fever and disorientation after the T-9 exposure protocol. Public status: *recovery transfer*. Internal destination: **B2 technical observation**. **P064**: group **C12**, received **04:20**, wristband **W-0264**. Ward 5, awaiting assessment. Attached: **Dr. Adrian Cole**'s request to suspend further exposure, unsigned by administration. Family contact requests held at the desk.

### FILE_06 · Mortuary and Freight Lift Entries · ASYLUM · REQUIRED

Security review copy. Mortuary register: patient **P046**, group **C12**, wristband **W-0246**. Status *deceased*, entered **03:05**. Drawer 7 assigned; found empty at audit. Freight lift log, B2 service car: wristband **W-0246**, departed **03:50** for **B2**. Load: one observation trolley, *vitals monitored*, security escort. Lift operator: M. Reed. Both entries were made from the ward terminal under the same night account. The **B2 access card** used for the 03:50 trip is held with this copy pending review. — M. Hale, Security.

### FILE_07 · B2 Archive Index · LABORATORY · REQUIRED

Restricted index, revision before contractor export. **E-01**: lot **T9-03**, intake group **C08**, identity table attached. **E-02**: lot **T9-17**, intake group **C12**, identity table and stop-work request attached. **E-03**: lot **T9-17**, equipment and calibration log only, no patient identities. The contractor export of E-02 omits its identity table and **Adrian Cole's** stop-work request. Originals are held at the archive terminal, which runs on the **DATA** circuit. Security hold: no original may be deleted or replaced by an export.

### FILE_08 · Emergency Power Allocation · LABORATORY · REQUIRED

Maya Reed — B2 maintenance. Emergency capacity: **six units**. Loads: **SAFETY 2**, **TEST RIG 4**, **DATA 2**, **FREIGHT LIFT 2**. SAFETY stays online through any switch; the panel will not drop it. The archive terminal runs on DATA. With the shutters closed, the freight lift is the only way out of B2: keep it powered until the last occupied trip is clear. The test indicator is not a safety interlock. An overload refuses the selection without damaging the archive. If interrupted, check the actual switches before trusting the lamps.

### FILE_09 · E-02 Original Incident Archive · LABORATORY · REQUIRED

Original **E-02**: lot **T9-17**, group **C12**, patient **P046**. Identity table, movement history and stop-work request retained without redaction. Stop-work request: **Dr. Adrian Cole**, filed before containment failed; administration did not countersign. Sample-only export: prepared at the client's instruction, not under medical authority. Incident ledger, final entries: **Dr. Adrian Cole**, deceased. Security chief **Marcus Hale**, deceased. Technician **Maya Reed**, deceased. Signed statements attached. Patient outcomes beyond the documented transfers: unresolved. Custody: original under security hold pending independent review.

FILE_09 becomes readable when the squad verifies the original archive. The terminal shows the verification instructions and the FILE_07 cross-reference until then.

### FILE_10 · Unsent Factory Letter · FACTORY · OPTIONAL

Ellie, I traded shifts again. Please do not wait at the bus stop tonight. They keep adding a sealed delivery after the ordinary trucks leave, and somebody has to stay with the temperature recorder until security signs. I used to know every driver by name. Now they speak to a caller before they speak to us. There is soup in the blue container, not the one with the cracked lid. Tell Ben I have not forgotten his Saturday match. I will come home when they let the last truck through.

### FILE_11 · Night Shift Handover · FACTORY · OPTIONAL

To the morning crew: the kettle trips the socket behind the time clock. Use the canteen socket until maintenance replaces it. Do not stack empty pallets against the service door, even if dispatch says the corridor is unused. We had to move all of them during yesterday's alarm. Maya left a proper electrical procedure beside the generator; read it instead of copying the last operator's switch positions. The spare locker keys are with security. If nobody relieves you, write your departure time honestly. We are not signing another complete shift that nobody actually worked.

### FILE_12 · Cold Store Return Memo · FACTORY · OPTIONAL

Security desk — Marcus Hale. The returned T9-17 case remains sealed. Photograph the seal before storage and attach the failed delivery receipt; do not classify it as unused stock. A caller asked whether destroying the temperature strip would simplify the return. I declined and recorded the call reference. Refrigeration is a custody requirement, not proof that the contents are safe. No factory employee is authorized to inspect the sample. If the client sends a replacement manifest, keep both versions. Call reference logged: C-0417.

### FILE_13 · Ward Notice: Visiting Hours · ASYLUM · OPTIONAL

Visiting hours are suspended until further notice. Please leave letters with reception; staff will record the recipient and delivery time. Do not tell families that a patient has been discharged unless a named clinician has signed the discharge sheet. Administrative transfer is not discharge. The new technical observation stamps have caused repeated mistakes at this desk. If an outside caller asks for a room that no longer appears on the ward list, retain the request for review. Families should not have to provide the same name every time someone moves a folder.

### FILE_14 · A Letter Never Delivered · ASYLUM · OPTIONAL

Dear Daniel, the receptionist said your room changed and that visiting would resume next week. I left the photograph anyway. Your brother insists the dog recognizes you in it, which sounds impossible, but I am choosing to believe him. They would not let me leave your own blanket because everything has to be issued by the ward. I have written our number again on the back. You do not need to explain why you missed the call. Just ask someone to tell us which room you are in now. Love, Anna.

### FILE_15 · B2 Lift Maintenance Card · ASYLUM · OPTIONAL

Service entry — Maya Reed. The freight lift answered a lower-floor call after the public closure notice went up. That is not a fault: B2 remains connected to the emergency circuit. I replaced the landing lamp, not the card reader. Stop requesting a master bypass; the card is held by security for a reason. On descent, wait for the receiving door to finish opening before unloading. The cabin cannot safely carry a trolley across a half-open threshold. Leave this card at the panel so the next shift knows what was actually repaired.

### FILE_16 · Night Nurse Audio Transcript · ASYLUM · OPTIONAL

Recorded ward handover, transcript complete. I checked the trolley wristband twice. P046 was breathing when the doors closed. The screen upstairs had already changed to deceased. I asked whether we were taking the patient to emergency care, and security told me the receiving team would explain. Nobody did. I am leaving this recording with the paper handover because the electronic entry no longer accepts corrections from our ward. If you hear this on the next shift, preserve both times. Please do not sign my name under a report I did not write.

### FILE_17 · Operator Shutdown Checklist · LABORATORY · OPTIONAL

Before leaving the operations desk, record the active run, preserve its index and place any unsigned stop-work request with the original archive. Do not mark the trial complete merely because the sample has moved. Completion requires an authorized review of the incident record. Dr. Cole has returned this checklist twice with the same annotation: unresolved patient outcomes are not empty fields. The client export tool offers a clean summary automatically. That summary is a delivery convenience only. It must never replace the underlying record or become the only copy available to the next operator.

### FILE_18 · Contractor Export Email · LABORATORY · OPTIONAL

From: Contract Liaison. Subject: delivery scope. The receiving client expects material identifiers, storage condition and a confirmation of sample custody. Patient names, ward correspondence and internal objections fall outside the requested export. Please use the abbreviated profile already installed on the archive terminal. Reply from Adrian Cole: those fields establish what happened here. Omitting them changes the meaning of the result. I will not certify a sample-only record as the original. Forwarded response: certification can be resolved after collection. Keep this discussion off the public incident channel until our client has reviewed the package.

### FILE_19 · Calibration Bench Note · LABORATORY · OPTIONAL

Bench note — do not discard with consumables. The replacement display arrives with its brightness set to maximum, which makes an unlit warning look active through the scratched cover. Check the diagnostic page before logging a fault. This is a display problem, not evidence that containment is operating. I have tagged the affected unit and attached yesterday's reading so nobody has to reconstruct the comparison from memory. If the archive later shows a perfect sequence with no interruptions, compare it with the paper sheet. Yesterday's paper sheet is clipped to the unit.

### FILE_20 · Emergency Drill Review · LABORATORY · OPTIONAL

Drill review, security copy. Staff reached the freight landing, but two teams waited for contradictory clearance messages while the lift stood open. A local alarm did not reach the outside coordinator. Corrective action: confirm receipt beyond the facility before describing a transmission as delivered. A progress bar is not an acknowledgement. Marcus Hale requested an independent receiving contact and a printed boarding roster. The client declined the additional reporting step as unnecessary delay. This review remains open. Status: open. Next drill: removed from the calendar.

### FILE_21 · Maya's Final Shift Recording · LABORATORY · OPTIONAL

Personal recorder, final intact segment. This is Maya Reed. I have left the power note at the panel and the original maintenance sheets with the archive. Cole is still trying to stop the trial. Hale has ordered security to preserve the records, even if the client calls again. I can hear the shutters closing behind operations. If somebody reaches this desk later, do not trust the small export marked complete. The full directory is still here. Take the names with the numbers. We worked beside these people; they were never just a shipment. End of recovered segment.

## Key items

| ID | Item | Acquired | Consumed | Persistence |
|---|---|---|---|---|
| 1 | T9-17 Factory Evidence Case | FactoryCase | — | secured through ending |
| 2 | Service Fuse | AsylumFuse | AsylumPower (sets AsylumInstall) | removed when fitted |
| 3 | B2 Access Card | AsylumTransfer | AsylumLift | removed after lift authorization |
| 4 | E-02 Laboratory Evidence Case | LabCase | — | secured through ending |

Items are team state derived from objective flags. They cannot be used remotely from Inventory, dropped, or lost when their holder dies.

## Objective truth table

Tracker and interaction prompts share each objective title below. Waypoint labels use the target labels in the following table. Asylum and Laboratory chapter goals show the patient/archive identifiers only after the squad verifies the corresponding objective.

| Objective | Waypoint target |
|---|---|
| 1 | Production lever |
| 2 | Cold-store backup |
| 3 | Generator |
| 4 | Delivery manifest |
| 5 | Shipping terminal |
| 6 | T9-17 case |
| 7 | Service route |
| 8 | Security terminal |
| 9 | Service fuse |
| 10 | Retired |
| 11 | Service fuse box |
| 12 | Intake record |
| 13 | Mortuary transfer form |
| 14 | B2 freight lift |
| 15 | Retired |
| 16 | Archive index |
| 17 | Power console |
| 18 | Archive workstation |
| 19 | E-02 case |
| 20 | BRT transmitter |

- **1 Pull the production lever** — Isolate production at the isolation panel. Follow Utilities Procedure and keep the cold-store circuit connected. Hint: Read Utilities Procedure for the production isolation step. Hint2: Reopen Utilities Procedure in Files and find the production / backup sequence. Hint3: Use Utilities Procedure to identify the isolation control before engaging backup.
- **2 Switch cold store to backup** — Engage the cold-store backup at the backup panel after Isolate. This enables Generator. Hint: Read the backup-feed step in Utilities Procedure. Hint2: Reopen Utilities Procedure in Files and compare the backup-feed sequence. Hint3: Use Utilities Procedure to distinguish the cold-store backup from production.
- **3 Start the generator** — Start the cold-store generator after Backup. Confirm the physical control to restore power. Hint: Read the generator step in Utilities Procedure. Hint2: Reopen Utilities Procedure in Files and check the physical-control warning. Hint3: Use Utilities Procedure to check the generator control rather than relying on its lamp.
- **4 Read the delivery manifest** — Read the Delivery Manifest to record it in team Files and unlock Verify Shipping Release. Hint: Read the Delivery Manifest at its marked interaction body. Hint2: Open Files in team inventory to reread the Delivery Manifest once recorded. Hint3: Use the Delivery Manifest as the source for the shipping release comparison.
- **5 Verify the shipping release** — Compare the shipping release with the recorded Delivery Manifest. Select both groups to verify Logistics. Hint: Read the recorded Delivery Manifest before comparing the two groups. Hint2: Reopen the Delivery Manifest in Files; compare shipment / seal and destination / receiving time separately. Hint3: Use the Delivery Manifest as the source for each group; no choice is selected for you. Choices: AL-03 / K9 | AL-04 / K6 | AL-07 / K2. Secondary: NORTH DEPOT / 06:10 | NORTHBRIDGE / 02:40 | NORTHBRIDGE / 04:20.
- **6 Secure the T9-17 case** — Recover the sealed evidence case and its records after Power, Logistics and the Tank are confirmed. Hint: The case unlocks once the Tank is down. Follow the waypoint to the cold-store vault. Hint2: The case sits low in the refrigerated vault. Aim at the case itself and hold [F]. Hint3: Read the B2 Transfer Addendum after collection to continue the evidence trail.
- **7 Open the service route** — Activate the service-route control cabinet after recovering the case. Prepare for the interlock cycle. Hint: Review the case record before using the service-route control cabinet. Hint2: Reopen the B2 Transfer Addendum in Files to review the recorded route. Hint3: Read the preparation and boarding status after activating the control cabinet.
- **8 Read the security desk log** — Record the technical intake hidden behind the public admissions log. Hint: Read the Security Desk Log; it points to the upper records room and the service fuse.
- **9 Recover the service fuse** — Recover the spare fuse from ground-floor maintenance storage. Hint: The fuse is shared by the squad and can be installed by any living operator.
- **10 Install the service fuse** — Retired. Step 11 fits the fuse and restores power in one hold. The original completion bit remains for saves.
- **11 Fit the fuse and restore power** — Fit the replacement fuse in the lower service box and close its breaker to power the upper records room. Result: Fuse fitted. Upper records room powered. Hint: Bring the spare fuse to the lower service box. Hint2: Follow the waypoint to the fuse box near the maintenance corridor. Hint3: Hold [F] at the lower service box to fit the fuse and restore power.
- **12 Identify the patient** — Read the intake sheet and select the patient received with shipment AL-04, as logged at the security desk. Hint: Go upstairs to the powered records room and read the intake sheet. Hint2: Two patients share Group C12. The desk log's receiving time tells them apart. Choices: Patient P041, group C08, admitted 01:20 | Patient P046, group C12, admitted 02:40 | Patient P064, group C12, admitted 04:20.
- **13 Verify the mortuary transfer** — Compare the mortuary register with the freight lift log and the intake sheet, then record what the entries show. Retain the B2 card with the report. Hint: Read the mortuary and freight lift entries at the mortuary desk. Choices: P046 was moved alive after being logged dead | P046's body was moved to B2 after death | Two patients were logged under one wristband.
- **14 Call the B2 freight lift** — Scan the B2 card. Prepare for the lift cycle and board with the squad. Hint: The card is spent at this panel; it cannot be used remotely from Inventory.
- **15 Trace the B2 transfer** — Retired. Step 16 covers the archive directory. The original completion bit remains for saves.
- **16 Read the archive index** — Record the original-archive directory before searching the terminal. Recording the B2 Archive Index from a registered source completes this step. Hint: Read the B2 Archive Index and keep the original-archive directory in the journal. Hint3: Hold [F] on the B2 Archive Index to record the archive directory.
- **17 Allocate emergency power** — Set the emergency panel so the archive terminal and the exit lift both run within capacity. Hint: Read Emergency Power Allocation before changing the switches.
- **18 Verify the original archive** — Select the original archive that ties lot T9-17 to the patient you traced at Northbridge, using the B2 Archive Index. Hint: With DATA powered, open the Archive Terminal and check the B2 Archive Index in your Journal. Hint2: Reject the earlier lot and the archive without patient identities. Choices: Archive E-01: lot T9-03, group C08 | Archive E-02: lot T9-17, group C12 | Archive E-03: lot T9-17, equipment log.
- **19 Secure the E-02 case** — Secure the original archive in the laboratory evidence case. Retain the factory case as well. Hint: The original must be verified before the sealed case is released.
- **20 Transmit the complete evidence** — Prepare the squad, transmit a complete copy to BRT custody and call the freight lift. Do not delete patient fields. Hint: Keep both original cases. Transmission does not require eliminating every infected.

Utilities answer: production branch off → backup cold store on → generator. Shipping answer: AL-04/K6 and Northbridge/02:40. Patient answer: P046/C12/02:40. Mortuary answer: deceased 03:05 and live transfer 03:50 is a contradiction. Laboratory power answer: mask 13 (SAFETY + DATA + FREIGHT LIFT, load 6; TEST RIG off). Archive answer: E-02/T9-17/C12/P046. Wrong choices only return feedback; they never consume a key item.

## Dialogue IDs

The server selects a dialogue ID; clients resolve the local catalog entry. Priority 2 is objective-critical/radio, 1 is life-state/special warning, 0 is ordinary bark. Equal-priority lines keep trigger order (client order before Command's response). Enemy warning audio is never ducked by campaign radio. Late joiners do not replay old radio; current objective, Files and state remain authoritative.

- **D01 · Command · Insertion · P2** — T9-17 is in the cold store.<br>Bring the case and its paperwork.
- **D02 · Command · Factory/Exploring · P2** — Keep T9-17 cold. Find out where<br>it was meant to go.
- **D03 · Command · Asylum/Exploring · P2** — AL-04 was delivered here.<br>Find out who it was for.
- **D04 · Command · Laboratory/Exploring · P2** — The original archive is here.<br>Find their index at operations.
- **D05 · Command · FactoryGenerator · P2** — Good. Whoever sealed that case<br>wanted it kept.
- **D06 · Command · FactoryShipping · P2** — Then 02:40 is our only thread.<br>The vault's next. Expect company.
- **D07 · Command · FactoryCase · P2** — Bring both. The trail runs back<br>to Northbridge. Open the route.
- **D08 · Command · AsylumAccess · P2** — Someone kept this quiet.<br>Get upstairs. Find who it was for.
- **D09 · Vega · AsylumPower · P2** — Fuse is in, breaker's closed.<br>Records room is live.
- **D10 · Command · AsylumPatient · P2** — Check the mortuary register.<br>See where P046 ended up.
- **D11 · Command · AsylumTransfer · P2** — Then P046 was alive at 03:50.<br>Take the card. Call the B2 lift.
- **D12 · Vega · LabPower · P2** — Six of six. Safety, data, lift.<br>Test rig's dark. Leave it.
- **D13 · Command · LabArchive · P2** — Grab the E-02 case. Keep names<br>off open comms.
- **D14 · Mason · LabCase · P2** — Both cases secured.<br>Ready to move.
- **D15 · Command · Factory/Encounter · P2** — Guard the case. Let them come.<br>Keep someone in that room.
- **D16 · Mason · Asylum/Encounter · P2** — Lift's called. We don't fight<br>that thing. We get on the lift.
- **D17 · Command · Laboratory/Encounter · P2** — Keep someone on that console.<br>The rest of you, keep moving.
- **D18 · Command · AwaitingParty · P2** — Exit's open.<br>Get everyone through.
- **D19 · Command · Asylum/Transitioning · P2** — Find their index first.<br>It'll point you to the archive.
- **D20 · Command · Completed · P2** — BRT holds the full archive.<br>Quarantine stays. Investigators next.
- **D21 · Command · EvidenceTransmitted · P2** — BRT has the full copy.<br>Get both cases to the lift.
- **D22 · Anonymous Client · LabCase · P2** — Strip the names. Nobody needs to<br>know who those numbers were.
- **D23 · Command · LabCase/AfterClientOrder · P2** — They had names. Send every one.<br>On my authority. Not theirs.
- **D24 · Command · LifeState/Downed · P1** — One down!<br>Cover them and get them up.
- **D25 · Command · Special/Tank · P1** — Tank!<br>Don't let it corner you.
- **D26 · Command · Special/Screamer · P1** — Screamer! Watch your flanks.
- **D27 · Command · Special/Infector · P1** — Infector! Keep your distance.
- **D28 · Command · LifeState/Revived · P1** — They're up. Regroup.
- **D29 · Command · Factory/EncounterStalled · P1** — Interlock stalled. Get someone<br>back in the control room.
- **D30 · Command · Laboratory/EncounterStalled · P1** — Uplink's stalled. Get someone<br>back on the console.

## Event and encounter rules

The server publishes state transitions and dialogue IDs. Factory Tank is mandatory after Power and Logistics, in a validated arena, with no conflicting special encounter and at least one controllable living player. Asylum Tank is armed after the mortuary confirmation but may be evaded. Lab Tank starts when transmission begins and is pressure only. The Factory interlock and B2 uplink advance while at least one living, combat-capable operator holds the preparation area. After three seconds without a holder, the countdown pauses and Command calls the stall (D29 or D30). The B2 holder rule ends when BRT confirms receipt. Securing the E-02 case queues D14, followed by the client's order (D22) and Command's refusal (D23). Unsafe spawn points defer the event rather than soft-locking the team.

At extraction, gather connected living players in the boarding zone and revive downed operators. Dead or spectating players do not block boarding. In Factory, after the server boarding timeout, at least one controllable living operator must remain in the zone throughout the departure countdown; the timeout never teleports anyone or counts the Tank as defeated. Other chapters retain their existing server boarding policy. A team wipe fails the campaign. Files and key items survive death. The retry restores the last valid checkpoint and starts a fresh attempt summary.

## Ending

Command confirms that the complete copy reached BRT custody. Vanguard leaves with both cases. The facility remains quarantined and the investigation begins; the story never claims a cure, a total purge or a rescued patient population.
