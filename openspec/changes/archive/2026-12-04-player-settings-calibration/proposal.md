# Calibrate local player settings

## Why

Mouse look currently uses the slider value as degrees per mouse input unit. The old default of 2 turns the camera too far on small movements. The audio controls have an abrupt change near the bottom and some one-shots can receive gain twice.

## What Changes

- Show a conventional FPS sensitivity scale with a default of 0.35 and minimum of 0.10. Convert the slider value to angular motion in the mouse input path.
- Improve fine control across the Master, Music and SFX sliders and apply each applicable gain once.
- Measure additional player and encounter values and record which ones warrant a later balance pass.

## Capabilities

- `player-settings-calibration` covers the saved and reset settings for local look and audio.

## Impact

Mouse look, input source selection, Settings, local preferences, mixer and legacy audio playback are affected. Settings label example for approval: `Mouse Sensitivity   0.35` on the existing row.
