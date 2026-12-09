# Cessna 208B Grand Caravan EX (`asobo_c208b`)

**Recipe:** [Career activities](career-activity-aircraft.md) plus a part backfill.

## Why it differs

The Caravan is also split into several modelled parts (airframe, backdoor, backdoor_right, tail, wing_left, wing_right). A third-party livery that skips some of them shows the official activity scheme's branding through the gaps, the same symptom as the [737 MAX](boeing-737-max.md).

## What the app does

- Same invisible part backfill as the 737 MAX, with the Caravan's own company-decal material names hidden.
- Neutral textures come from the plain `<category>_static_01` scheme of the same activity category when it exists (for example `cargo_static_01`). The generic `official_static_01` is the float variant and is not used.
- Unlike the 737 MAX, the display name is **not** relabelled.

## Status

Fixed in v1.2.4 after a user report.
