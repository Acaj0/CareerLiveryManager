# Aircraft with Career activities

Applies to: Cessna 172, Cessna 208B Grand Caravan EX, Boeing 737 MAX, AT-802, H125, XCub, CL-415 and ES-30.

## How the game chooses

The official liveries of these aircraft are named `<activity>_<mode>_<number>`, for example `cargo_freelance_01`. Career picks the livery of the **freelance** slot that matches the job, using the folder name and the tags inside `livery.cfg`. The `!` prefix trick of the [standard recipe](../HOW_IT_WORKS.md#layer-1---the-standard-recipe) does not work here.

## What the app writes

For each activity you choose, the livery is copied over the official folder **by its exact name**, and its `livery.cfg` gets:

```ini
[Specialization]
dressing_codes = "<codes of the activity>"

[Tags]
tag.0 = "Freelance"
tag.1 = "<licence tag of the activity>"
```

| Activity | Licence tag |
|---|---|
| Cargo Transport | `Licence_CargoTransport` |
| Flightseeing | `Licence_Tour` |
| Skydive | `Licence_SkydiveSport` |
| Aerial Advertising | `Licence_AerialAdvertising` |
| Medevac | `Licence_Medevac` |
| Search & Rescue | `Licence_SearchAndRescue` |
| Agricultural | `Licence_AgriculturalAviation` |
| Firefighting | `Licence_Firefighting` |
| Commercial | `Licence_Airline` |
| Private Charter | `Licence_PrivateCharter` |
| Aerial Construction | `Licence_AerialConstruction` |

The generic `official_static` slot (VIP/charter without a pool) is overwritten by its exact name too, but gets no activity tags.

Employee-mode slots (`_static_`, `_adaptivergnl_`, `_adaptiveintl_` without a freelance sibling) are the company's aircraft, not yours, and are never touched.

## Extra handling

Only some of these aircraft need more than the plain copy: see [737 MAX](boeing-737-max.md), [Caravan](cessna-208b-caravan.md) and [C172](cessna-172.md). The AT-802, H125, XCub, CL-415 and ES-30 get the plain copy and have not been individually reported.
