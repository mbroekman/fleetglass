---
id: TASK-11
title: Reject non-EVE-X-Preview JSON files in EveXPreviewImporter
status: Done
assignee: []
created_date: '2026-12-18 15:44'
updated_date: '2026-12-18 15:46'
labels:
  - importer
  - bug
dependencies: []
priority: high
type: bug
ordinal: 11000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
`EveXPreviewImporter.Import` previously accepted any valid JSON object (for example Fleetglass's own `settings.json` or an empty `{}` object) without verifying that `global_Settings` or `_Profiles` was present. Because it fell back to creating an empty `Default` profile with zero warnings, selecting a non-EVE-X-Preview JSON file in **Import EVE-X-Preview settings…** silently overwrote the user's settings and reported `"Imported settings from ...: 1 profile(s). Everything was taken over."`.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 `EveXPreviewImporter.Import` throws `InvalidDataException` when neither `global_Settings` nor `_Profiles` (with at least one profile object) is present
- [x] #2 Unit tests verify that `{}` and Fleetglass `settings.json` are rejected with `InvalidDataException`
- [x] #3 Full `dotnet test` suite passes
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
- Added explicit structural guard in `EveXPreviewImporter.Import` requiring `global_Settings` or `_Profiles` to be a `JsonObject`, otherwise throwing `InvalidDataException`.
- Added `RejectsNonEveXPreviewJson` theory in `tests/Fleetglass.Core.Tests/EveXPreviewImporterTests.cs` (verified RED -> GREEN).
- Full `dotnet test Fleetglass.sln` passed (`43 passed, 0 failed`).
<!-- SECTION:NOTES:END -->
