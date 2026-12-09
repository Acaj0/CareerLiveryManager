# Boeing 737 MAX (`asobo_b737max`)

**Recipe:** [Career activities](career-activity-aircraft.md) plus the extras below. This is the aircraft that shaped most of the app's special handling.

## Why it differs

The 737 MAX has separate official liveries for each Career activity and its exterior is split into several modelled parts (airframe, wing_l, wing_r, wing_c, tail, landing gear left and right). Official activity folders (for example `commercial_freelance_01`) carry a demo scheme with its own branding. A third-party livery almost never covers every part, and whatever it leaves out shows the official demo scheme through the gap, even though the same livery looks fine in Free Flight.

## What the app does

- Overwrites the official activity slot folder by exact name and adds the activity tags (see [Career activity aircraft](career-activity-aircraft.md)).
- **Part backfill:** for every `model.*` part the livery does not cover, the matching official part is copied in with every material made invisible, so the gap is clear instead of branded. Parts the livery already has are untouched.
- **Neutral textures:** loose branded textures of the official slot are replaced by the plain `official_static_10` scheme's.
- **`_common` folders:** some creators ship several registrations that share a `_common` asset folder. Same-vendor sibling folders the livery depends on are detected and copied, otherwise the plane shows up blank.
- **Label:** the display name becomes `! [<Activity>] <Livery name>`, so installing the same livery for two activities gives two distinguishable entries.
- Every backfill and copy is logged and shown in the preview.

## Status

Tested in-game. Fixes: v1.2.1 (flicker with Dynamic Registration), v1.2.2 (missing parts, `_common`, labels). See the [changelog](../../CHANGELOG.md).

## Unknown or limited

Official geometry cannot be used as the donor shape directly (the game rejected it); the invisible copy of a real livery part is what the merge system accepts.
