# Settings calibration design

## Context

Mouse delta and the gamepad stick share the Look action. The same sensitivity number currently drives rotation and appears on the settings row. 2.0 is also hardcoded in Reset. Music and SFX convert a normalized gain to decibels. The current conversion leaps from −80 dB at 0.01 to almost −40 dB immediately above it.

## Goals / Non-Goals

Use a familiar numeric scale with predictable physical mouse travel. Allow usable control over quiet audio and keep the existing volume balance for stored settings and fresh installations.

Use measured values to propose a later pass for combat, movement and campaign timing. Their current behavior is the baseline for that report.

## Decisions

- A mouse value of 0.35 applies 0.0245 degrees per input unit before the weapon's ADS multiplier, using 0.07 degrees per unit per slider point. This is about 46.7 cm per turn at 800 DPI when each reported unit is one mouse count.
- Use 0.10–2.00 in 0.01 increments and display two decimal places. Use the same default, range and migration in all load and reset paths. Version the mouse preference. Normalize older values once, map the old 2.0 to 0.35 and scale other old values proportionally to that point within the new range.
- Apply the scale to mouse delta and keep gamepad rotation independent of the mouse slider. Preserve the stick's existing reference behavior at the old default and apply the existing weapon ADS rule in both cases.
- Keep the three volume sliders at normalized 0.00–1.00. Map the slider to gain using its square. Zero mutes, 0.10 gives −40 dB, 0.50 gives approximately −12 dB and 1.00 gives 0 dB. Use the mixer floor where needed. Apply each global and category gain once per source path. Convert saved gains with the inverse curve once so their effective level carries forward. Preserve the nominal existing gain of 0.5 for fresh and reset settings.
- Check camera and ADS behavior, movement, weapon reload and time to kill, and co-op pressure and revive timing. Record which values were measured or read from assets and which still need playtesting.

## Risks / Trade-offs

Existing mouse settings change physically during calibration. A versioned migration avoids reapplying the conversion on subsequent launches. Compare mouse rotation, stick input, existing ADS multipliers and old mixer levels across the load, apply and reset paths.
