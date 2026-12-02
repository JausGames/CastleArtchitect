# Epic: castle-architect

> **Brief**: `design/game-brief.md`
> **Tier**: minimal (no GDD, ADRs or control manifest)

## Goal

Paint a castle onto an organic, irregular grid, watch it assemble itself into walls, towers and gates, then press *Test* and see whether it survives the siege.

## Scope

The 7 MVP items of the brief, in its build order. Out of scope is whatever the brief's "Out of scope" list names.

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | Irregular quad grid | Logic | Ready | N/A |
| 002 | Block placement, undo/redo, orbit camera | Integration | Ready | N/A |
| 003 | Tile solver and placeholder pieces | Logic | Ready | N/A |
| 003a | Mouse controls rework | Integration | Ready | N/A |
| 003b | Vertical stacking and multi-height pieces | Integration | Ready | N/A |
| 003c | Context-driven building shapes | Integration | Complete | N/A |
| 004 | Enemy pathfinding on the quad graph | Logic | Complete | N/A |
| 005 | Build/Test/Review phases and wave spawner | Integration | Complete | N/A |
| 006 | Health, breaches, win/lose | Logic | Complete | N/A |
| 007 | Auto-firing towers | Visual/Feel | Complete | N/A |
| 008 | Art pass — built-world palette and materials | Visual/Feel | Complete | N/A |
| 009 | Art pass — per-state lighting and grading (Build, Test, Review, Menu) | Visual/Feel | Complete | N/A |
| 009a | Art pass — Win and Lose lighting and grading | Visual/Feel | Complete | N/A |
| 010 | Art pass — siege visuals | Visual/Feel | Complete | N/A |
| 011 | Art pass — clay-tile UI/HUD | UI | Complete | N/A |
| 012 | Tower marks — kill notches and crown soot | Visual/Feel | Complete | N/A |
| 013 | Overhangs and automatic support columns | Integration | Complete | N/A |
