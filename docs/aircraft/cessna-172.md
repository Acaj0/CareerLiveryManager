# Cessna 172 (`asobo_c172sp`, G1000 variant `asobo_c172sp_g1000`)

**Recipe:** [Career activities](career-activity-aircraft.md) plus the cross-aircraft fallback below.

## Why it differs

Some C172 liveries (the G1000 variant) ship only part of the texture set and rely on a `texture.cfg` `fallback.1` that points at a **different SimObject** (the analog-gauge C172) for the rest of the paint. Community packages do not inherit that sibling, so without it the plane renders solid white.

## What the app does

- Copies that sibling folder from the **third-party livery download** (never from Official content) into the package when the fallback needs it.
- No part backfill and no display-name label: the C172 has not been reported to need them.

## Status

Tested in-game, including different liveries per activity at the same time.
