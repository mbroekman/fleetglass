---
id: TASK-12
title: Do not send Alt to EVE clients when switching
status: In Progress
assignee: []
created_date: '2026-12-19 14:46'
updated_date: '2026-12-19 14:58'
labels:
  - windows
  - bug
dependencies: []
priority: high
type: bug
ordinal: 12000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
While Fleetglass runs, dragging with the left mouse button in space (undocked) can draw a selection box instead of rotating the camera. It does not happen with Fleetglass closed. `WindowActivator.Activate` sent a synthetic Alt tap to get past the Windows foreground lock, and the EVE clients receive that key on every switch.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 Switching clients sends no keyboard input to any window
- [x] #2 Switching still works while the foreground lock is active
- [ ] #3 Confirmed in EVE: left-drag in space rotates the camera after switching clients
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
- Replaced the Alt tap with one all-zero mouse input (no movement, no buttons), which also lifts the foreground lock.
- Checked on a windows-latest runner with two test windows in separate processes and the foreground lock active. The old code delivered an Alt press and release on every switch; plain `SetForegroundWindow` never switched.
- The test windows did not end up with Alt stuck, so the last step inside EVE is inferred, not reproduced (see #3).
<!-- SECTION:NOTES:END -->
