# player-settings-calibration Specification

## Purpose
Make local mouse aim and audio levels predictable across gameplay, settings changes and restarts.

## Requirements

### Requirement: Mouse look follows the calibrated sensitivity scale

Mouse sensitivity SHALL default to 0.35 on a range of 0.10 through 2.00 in steps of 0.01. The preference and displayed value SHALL be on the same scale.

#### Scenario: Player aims with mouse or gamepad

- **WHEN** gameplay consumes mouse delta
- **THEN** it applies 0.07 degrees per unit multiplied by the selected sensitivity and the current ADS multiplier.
- **WHEN** gameplay consumes a gamepad stick value
- **THEN** moving the mouse sensitivity slider does not alter gamepad rotation.

#### Scenario: Existing settings and Reset

- **WHEN** a legacy profile with sensitivity 2.0 loads for the first time after calibration
- **THEN** it uses 0.35. Other legacy values are normalized and rescaled relative to that default within the new range.
- **WHEN** a player changes sensitivity and restarts the game
- **THEN** the chosen calibrated value persists. Reset returns it to 0.35.

### Requirement: Volume sliders allow fine control of quiet sounds

Master, Music and SFX SHALL use a monotonic squared gain curve over slider values from 0 to 1.

#### Scenario: Player adjusts volume

- **WHEN** the slider is at zero, 0.10, 0.50 or 1.0
- **THEN** the effective gain from that control is mute, 0.01, 0.25 or 1.0 respectively, subject to the mixer floor.
- **WHEN** audio plays through the mixer or falls back to a local source
- **THEN** each applicable global or category gain is applied once.

#### Scenario: Existing and reset volume levels

- **WHEN** stored preferences from the previous scale are loaded
- **THEN** they are migrated once to retain the same nominal gain or mute state.
- **WHEN** a player resets their settings
- **THEN** all three controls return to the project's baseline gain of 0.5.
