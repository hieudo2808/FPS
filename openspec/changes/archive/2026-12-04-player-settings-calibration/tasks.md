# Tasks

## 1. Calibrate settings

- [x] 1.1 Trace input to camera rotation and implement the calibrated mouse scale, range, precision, default and versioned migration through the existing Settings.
- [x] 1.2 Separate the mouse scale from stick input and verify how the existing ADS multiplier composes with both.
- [x] 1.3 Implement the volume curve once, apply each gain once on mixer and fallback paths, and align preference load, display and reset.

## 2. Verify settings and review balance

- [x] 2.1 Run targeted Unity Edit Mode and Play Mode tests for the default, boundaries, migration, reset, restart, input source and audio gain. Apply the Save Gate before and after each Editor test.
- [x] 2.2 Exercise aim and audio in gameplay. Record objective results and any limitation of physical mouse or listening checks.
- [x] 2.3 Record the baseline and recommended adjustments for camera and ADS, movement and weapons, and co-op encounter and revive timing in a Vietnamese report under Reports/.
