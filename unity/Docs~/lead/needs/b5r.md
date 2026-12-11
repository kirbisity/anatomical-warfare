# Census needs: slice B5r (a side's orders, end to end: command.js giveOrder, giveFireOrder, the march)

Keys the orders write that no census fight reaches (CENSUS-3's orders:advance, orders:arms, orders:shape and charge:final never give
To me to a formation, never run an advance into a charge, never hold the horse of a side with no wing waiting, and never give a fire
order). B5r declared them COMPILE-ONLY in `Tools~/shape-overrides.mjs` ADDED and regenerated the declarations by gen-shape from the kept
census (`--census scratchpad/b10b/census0.json`, `--check` up to date after): no round trip has checked them. A census fight that gives
these orders would type them from the census (and gen-shape then fails until the ADDED rows are dropped).

| Field path | Source line | JS shape | Declared |
|---|---|---|---|
| world.commands<>.ref | command.js:784 startMarch (To me keeping the formation); :845 marchOn reads it | [x, z] | `double[] Ref` |
| world.commands<>.fromAdvance | command.js:923 becomeCharge (an advance become a charge) | the advance's serial | `double? FromAdvance` |
| world.wings.ordered | command.js:373 orderHorse (Hold to the horse of a side with no wing waiting); :380 reads it | true | `bool? Ordered` |
| world.fireSerial | command.js:623-624 giveFireOrder | { corner: orderCount } | `OrderedMap<string, double> FireSerial` |
| world.fireBy | command.js:626-627 giveFireOrder | { corner: the giver's id } | `OrderedMap<string, double> FireBy` |

Key order: gen-shape's declaration order (sourceOrder, the census' key orders) puts the two new Command keys right after `kind`
(`kind,fromAdvance,ref,final,...`), not where `after` asks (`fromAdvance` after `group`, `ref` after `anchor`: the source's literal
order). A saved Command holding one of them writes its keys in another order than the JS. No hash or digest reads key order; a census
fight that holds them gives the observed order.
