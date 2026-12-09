# Airbus A320neo, A321 and LVFR A330-900

SimObjects: `microsoft-a320neo`, `microsoft-a321`, `a330-900` (LVFR A339).

**Recipe:** standard, plus a stronger priority.

## Why it differs

On these aircraft, reports showed Career picking another livery over the one installed with a plain `!`. Career's documented selection prefers liveries tagged `Freelance` with a licence, and store packs that win name their folder `000000001_...`.

## What the app does

- The winning folder is named `!000000000_<name>` and its `Name=` becomes `!000 <name>`.
- Adds `dressing_codes = "COF-PCC, PRC-PCC"` and the tags `Freelance` and `Licence_Airline` to its `livery.cfg`.
- A Dynamic Registration base stays unprefixed so the fallback still resolves.

The official Microsoft A330 (`microsoft-a330`) is **not** in this list: it worked with the standard recipe.

## Status

Added in v1.3.5. A tester reported the A320neo, A321LR and A330 working after the change. The LVFR A330-900 is still under investigation: its liveries do not ship a readable `livery.cfg` of their own.
