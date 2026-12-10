# How Career Livery Manager works

Career Livery Manager (CLM) builds a small package in your `Community` folder that makes MSFS 2024 Career Mode use the livery you chose. **There is not one single trick that fits every aircraft.** The app uses a *standard recipe* for most aircraft and a handful of *aircraft-specific recipes* for planes that behave differently. This page explains the three layers; the per-aircraft details are in [`docs/aircraft/`](aircraft/README.md).

> The [manual guide](MANUAL_GUIDE.md) describes the **standard recipe only**. It is not a universal procedure for every aircraft. If your aircraft is listed in the [aircraft index](aircraft/README.md) as something other than "Standard", follow its page instead.

## Layer 1 - The standard recipe

Used for any aircraft with no special handling (most single-livery aircraft, for example the Citation Longitude, CJ4, TBM 950, King Air 350i, A330, HondaJet).

1. The app copies the livery into a new Community package under the aircraft's **official vendor folder** (the vendor name read from your `Official2024` content, not the third-party creator's name).
2. The winning livery's folder and its `[GENERAL] Name=` get a `!` prefix, because `!` sorts before letters and numbers and the game picks the first livery of the list.
3. If the livery has a Dynamic Registration (`_DR`) variant, that one wins and the unprefixed base stays beside it as the paint source, with `texture.cfg` `fallback.1` pointed at it.
4. `manifest.json` and `layout.json` are written. Official files and the original livery download are never touched.

## Layer 2 - Aircraft with Career activities

Some aircraft have separate official liveries per Career job (Cargo, Flightseeing, Skydive, Medevac, Commercial...). The game picks by **exact folder name** and by tags, so the `!` trick does not apply. For these aircraft the app:

1. Overwrites the official slot folder by its exact name (for example `cargo_freelance_01`), with no `!`.
2. Adds `[Specialization] dressing_codes` and `[Tags]` (`Freelance` plus the activity's licence tag) to the livery's `livery.cfg`.
3. Lets you install a different livery per activity.
4. If a Dynamic Registration variant is used, nests the base inside the winning folder (`_fallback_base`) so no loose folder competes with it.

Aircraft in this layer: Cessna 172, Cessna 208B Grand Caravan EX, Boeing 737 MAX, AT-802, H125, XCub, CL-415, ES-30. See [Career activity aircraft](aircraft/career-activity-aircraft.md).

## Layer 3 - Aircraft-specific behaviour

A few aircraft need extra work on top of layer 1 or 2. Each fix is **gated on the aircraft's SimObject name** and does not run for any other aircraft:

| Aircraft | What is different | Page |
|---|---|---|
| Boeing 737 MAX | Missing parts are filled in (invisible), `_common` pack folders are copied, activity slots get a label | [737 MAX](aircraft/boeing-737-max.md) |
| Cessna 208B Grand Caravan EX | Missing parts are filled in (invisible), neutral textures substituted | [Caravan](aircraft/cessna-208b-caravan.md) |
| Cessna 172 | G1000 liveries borrow paint from the analog-gauge C172 | [C172](aircraft/cessna-172.md) |
| Cessna Citation X | All aircraft versions of a livery are installed together | [Citation X](aircraft/cessna-citation-x.md) |
| A320neo, A321, LVFR A330-900 | `!000000000_` folder, `!000` name and Career tags | [Airbus](aircraft/airbus-priority.md) |
| Asobo 787-10 | `!000000000_` folder and Career tags, plus an invisible backfill of missing parts | [787-10](aircraft/asobo-787-10.md) |
| Pilatus PC-12 NGX | One livery for the whole aircraft (per-role entries were removed) | [PC-12 NGX](aircraft/pilatus-pc12-ngx.md) |

## What the app never does

- It never edits `Official2024` content.
- It never edits a package it did not create (CLM packages are marked `"creator": "CareerLiveryManager"` in `manifest.json`).
- It never modifies your original livery download; it always works on a copy.
- It refuses to write while MSFS is running.
- Everything non-standard it does (backfills, copies, renames) is written to `app.log` and to the preview, so a bug report does not need the livery attached.

## Experimental work

Work that is not in the stable release lives on separate branches and is described there, not here:

- [`beta`](https://github.com/Acaj0/CareerLiveryManager/tree/beta): liveries for simple aircraft that are not downloaded.
