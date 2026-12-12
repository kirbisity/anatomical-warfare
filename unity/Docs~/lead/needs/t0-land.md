# Needs from T0+T2 (land field)

- **EnvLie.Levelled is skipped on the land path.** `Worlds.ArenaOnItsGround` lays `LandField.ToGround()` as is; a place whose arena has `Works.Soft` (mud, water) is not levelled to 0 under it as `EnvLie.Of` does. T4 must make the recipe level its soft areas, or add the levelling at the seam, before opting a place with soft ground in.
- **`Ground.Base` is 0 on the land path** (EnvLie.Field sets the mean it took off). Nothing in Physics reads it; a snapshot or probe that compares `ground.base` would differ for an opted-in place.
- **`PlaceLandRow.HalfX/HalfZ` are the intended arena, not enforced.** PlaceArenas' agincourt is still 50 x 11.5 (pinned by `LandAgincourtTests.TheFloorIsStillTheWebs...`); T4 changes the arena and the row opts in together.
