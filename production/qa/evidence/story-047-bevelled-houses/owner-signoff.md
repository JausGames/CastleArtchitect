# Story 047 owner look gates

## First gate — walls

Approved 2026-12-18. Owner response: "accepted".

Scope: plaster walls, timber outer corner posts and continuous storey bands. Reviewed compact and L-house captures, with narrow, T, colour and distance views retained alongside them. Approval authorizes slice 2 openings.

Approval views: `01-walls-compact.png`, `03-walls-l.png`; source hashes retained in `stamp-slice1.txt`.

Horizontal cap bevels, procedural border/terrain-step closure coverage, roof-edge shadow artefacts and the remaining story criteria stay open.

## Second gate — complete house

Approved 2026-12-18. Owner response: "accepted, continue".

Views: `complete-door-stairs.png` (door, wall-walk stair, rim and capped chimney), `complete-test-near.png` (warm panes during Test), and `complete-one-level.png` (roof-only appearance inside the wall ring). Build/Test near/far and close details are retained alongside them. Source/assets: `stamp-complete-look.txt`.

This gate approves the complete-house appearance and authorizes slice 4. Performance remains above the paired limits, and final coverage/fit, damage/lifecycle checks and complete evidence remain open. Approval does not waive those criteria.

## AC-7 rubble limit — accepted, story closed

Decided 2026-12-21. Owner response: "Accept limit, close".

Rubble is never drawn on a broken house. A fallen ground house point becomes an access stair at once, and `HealthModel` clears a breach where a stair stands (rule from story 020); upper-storey destruction records no breach. Evidence: `ac7-breach-diagnosis-player.log`, `ac7-wide-breach-diagnosis-player.log` and the `ac7-*` captures. The owner accepts this as a known limit of the existing breach rule and closes story 047; no rule was changed. Drawing rubble on broken houses is left for a later story if wanted.
