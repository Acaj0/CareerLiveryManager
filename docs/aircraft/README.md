# Aircraft notes

The app's [standard recipe](../HOW_IT_WORKS.md#layer-1---the-standard-recipe) works for most aircraft. This folder documents every aircraft that **deviates** from it, what the app does differently and why.

If your aircraft is not in the table below, it uses the standard recipe. "Tested" means a real in-game test by the author or a reporter, not a guarantee.

| Aircraft | SimObject | Recipe | Status |
|---|---|---|---|
| [Boeing 737 MAX](boeing-737-max.md) | `asobo_b737max` | Career activities + part backfill | Tested |
| [Cessna 208B Grand Caravan EX](cessna-208b-caravan.md) | `asobo_c208b` | Career activities + part backfill | Backfill reported fixed |
| [Cessna 172](cessna-172.md) | `asobo_c172sp`, `asobo_c172sp_g1000` | Career activities + G1000 fallback sibling | Tested |
| [AT-802, H125, XCub, CL-415, ES-30](career-activity-aircraft.md) | various | Career activities (plain copy) | Not individually tested |
| [Cessna Citation X](cessna-citation-x.md) | `c750` | Standard, all versions together | Fixed in v1.3.4 |
| [Airbus A320neo, A321, LVFR A330-900](airbus-priority.md) | `microsoft-a320neo`, `microsoft-a321`, `a330-900` | Standard + `!000000000_` prefix and Career tags | Partly confirmed |
| [Pilatus PC-12 NGX](pilatus-pc12-ngx.md) | `microsoft_pc12_ngx` | Standard (single livery) | Tested |
| [Asobo 787-10](asobo-787-10.md) | `asobo_b787` | `!000000000_` prefix and Career tags + invisible part backfill | Fixed in v1.3.6 |

## Aircraft that are not downloaded

The stable app only lists aircraft whose package is in your Official folder. Applying liveries to simple aircraft that are not downloaded is being tested on the [`beta` branch](https://github.com/Acaj0/CareerLiveryManager/tree/beta).

## Adding or changing a page

Keep one page per aircraft (or per family sharing one recipe). Each page states: what is different, why, what the app writes, how it was verified, and what is still unknown. If a fix only applies to one SimObject, say so, and keep it gated in code (see principle 4 in the [roadmap](../../ROADMAP.md)).
