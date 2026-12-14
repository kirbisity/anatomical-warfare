# Mac lane: neck and trapezius on light bodies (written up, fix waits for the end)

Branch `mac/neck`, from pilot-next a4eac02a. The owner's note: "neck thickness especially around lower weight bodies, right
now the shoulder and neck seemed to be very thick ... fix if the fix is straightforward and obvious, if not we can wait till the
end". **It is not a contained change, so it is written up here.** A prototype of the fix is on the branch, switched off: the
body, the goldens and the parity looks are unchanged.

## What the drawn neck is built from

The drawn body is `Viewer/Body/BaseBody.cs`, a port of `basebody.js` placeBaseBody. It is bit-exact against the JS for 14 men
(`Tests/Golden/basebody.json`, 1e-5). The neck and trapezius go through these steps, in order:

1. **Ratios.** The base mesh is placed on the man's rings. The neck ring comes from the loft's `neckR`.
2. **shoulderPlus (design D2).** This step:
   - lowers the trapezius (`trap` 0.085 m per 1.8 m, `trapKeep` 0.25 at the acromion);
   - drops the shoulder more on wasted bodies (`slope`, `slopeNeck`);
   - draws the neck's middle to the man's own girth, `neckGirth`, which `loftbody.js baseNeckGirth` takes from BMI and
     training (Ben-Noun 2001), times `slim` 0.85.
3. **baseFamily.** Every point is put where the blend of the seven builds has it (E, N, M, F1 to F4). The weights come from
   `baseFamilyWeights`, by fat and lean mass index. The neck and the trunk are scaled by height only: `deep = wide = 1` for the
   neck, while other parts use `across`.
4. neckToHead, then neckUnderHead (the top of the neck run up under the head).

### The cause

- **Step 3 overwrites step 2 on the neck and the trapezius.**
  - baseFamily's `share` is 1 for every trunk point, and for neck points up to t 0.4 (`ease.neck` [0.4, 0.6]).
  - So the girth set by `neckGirth` and shoulderPlus's lowered trapezius only survive above t 0.4 of the neck, which is mostly
    under the head.
  - The drawn neck and trapezius are the blend of the builds' own necks, at the man's height. The JS does the same (basebody.js
    :1120, then :1142).
- **Light trained men take more than the whole muscular build.**
  - M is "the base model itself", the muscular reference. `muscleMost` is 2, so a lean, trained fighter is extrapolated past it.
  - Light fighters in the golden take M at 1.16 to 1.31 and N at -0.29 to -0.47: the duel's samurai, the staff monk, the Spear
    Footman, Du Song and the Muay Thai woman.
  - Even the Starved Rebel (E 0.82) takes M at 0.43.
  - So light bodies inherit the heavy, muscular neck and trapezius: the base flares into a high trapezius.
- **The drawn neck does not follow the physics neck radius.**
  - The sim's neck radius (`BodyRecord`, Sim/Core/Body) only places the joints.
  - The skin's neck is the builds' blend, and its girth target (`neckGirth`) is lost as described above.
  - Nothing here needs the sim changed.

## Measured against references

The reference is the ANSUR II public data (US Army, 4082 men and 1986 women, openlab.psu.edu), averaged by BMI band. It was used
as numbers only, and nothing from it is committed.

| ANSUR II | neck (mid) cm | neck base cm | base / mid | neck / stature | C7 to acromion slope |
|---|---|---|---|---|---|
| men, BMI < 20 (n 68) | 35.3 | 39.2 | 1.11 | 0.20 | 22 deg |
| men, BMI 20-22.5 | 36.6 | 40.6 | 1.11 | 0.21 | 21 deg (BMI 20-25) |
| men, BMI > 30 | 42.4 | 45.9 | 1.08 | 0.24 | 19 deg |
| women, BMI < 20 (n 81) | 30.4 | 34.9 | 1.15 | 0.19 | 20 deg |
| women, BMI > 30 | 35.7 | 39.5 | 1.11 | 0.22 | 17 deg |

The slope is the drop from cervicale to acromion over half the biacromial breadth. Light people have the steeper slope, because
their trapezius is lower and smaller.

The local photos in `reference-images/anatomy/body-weight-range` show the same: lean-*, underweight-sikh-pilgrim and the
lean-marche-des-fiertes man. A light man's neck rises as a column from a low, thin trapezius, with sloping shoulders. The base
flares by about a tenth, not a third.

### The model, before

The model was measured on the golden meshes. The tool is aw-logs/neck/measure: plane cuts of the skin about the neck axis
(skin neck joint to head), at t 0.3 for the base and t 0.45 for the middle, with a 9 cm reach.

| man | H m | neckGirth target | base cm | mid cm | base / mid | mid / H |
|---|---|---|---|---|---|---|
| Starved Rebel (E .82 M .43) | 1.69 | 23.9 | 42.2 | 29.6 | **1.43** | 0.175 |
| Muay Thai woman (M 1.22) | 1.68 | 29.6 | 46.5 | 37.2 | **1.25** | 0.22 |
| Lady Ashford (M .89) | 1.61 | 27.7 | 44.6 | 36.7 | 1.22 | 0.23 |
| staff monk (M 1.18) | 1.70 | 33.6 | 48.7 | 37.8 | **1.29** | 0.22 |
| duel samurai (M 1.31) | 1.64 | 34.9 | 46.1 | 37.3 | 1.24 | 0.23 |
| Spear Footman (M 1.16) | 1.70 | 34.1 | 48.0 | 36.3 | 1.32 | 0.21 |
| Noble Knight (M .86) | 1.76 | 38.2 | 50.7 | 37.0 | 1.37 | 0.21 |
| Heavyweight Boxer | 1.91 | 40.1 | 51.8 | 41.1 | 1.26 | 0.22 |
| Sumo (F3 .95) | 1.83 | 46.5 | 53.4 | 47.7 | 1.12 | 0.26 |

- **Middle of the neck.** The heavy men sit near their own girth: the boxer is 41.1 against 40.1, the sumo 47.7 against 46.5.
  The light men are 7 to 26% over theirs. Every light man's neck middle is 36 to 38 cm, whatever he weighs. That is the
  muscular build's neck. Lean men in the survey are 35 cm at 1.76 m, so about 34 cm at 1.70 m.
- **Base of the neck, where the thickness is seen.** Base over middle is 1.24 to 1.43 on every fed man and on the starved man.
  The survey has 1.08 to 1.15. The base is 27% over a lean man's from the survey (about 38 cm at 1.70 m against 48 to 49 drawn).
  The trapezius climbs the neck as a cone, so front-on the neck looks as broad as the jaw. The cause is the M build's high
  trapezius.
- **Slope.** The model's shoulder line, from the side of the neck to the acromion, is 22 to 25 deg on all the men. It does not
  get steeper on light men, as the survey's does (22 against 19 deg).

## The prototype (on the branch, off)

`BaseBody.SlimNeck` runs after baseFamily, only when `BaseBody.NeckSlim` is on. It is on for a Unity run started with
`-neckSlim`; it is off by default and in every test except one.

- It measures the drawn ring at the neck's middle (t 0.38 to 0.52) and at its base over the trapezius (t 0.22 to 0.36). It uses
  the same 24-bin ring as shoulderPlus.
- It scales the middle in to the man's `neckGirth` and never out: `k` = clamp(girth / ring, 0.75, 1).
- It scales the base in to ANSUR's base-over-middle of the middle as drawn (1.12 for a man, 1.14 for a woman), and never out.
- The scaling acts only on neck and trunk points:
  - along the neck, from t -0.3 to 0.75;
  - out from the axis, from 1.4 to 2.6 radii of the middle.
  - The trapezius' climb up the neck comes down with it, and the shoulders, chest and back beyond stay as they are.
- It is one rule for every body, with no per-unit numbers. The sim's radii are not touched.

### After, with the prototype on

These numbers are from the C# pass itself. The positions were dumped by a throwaway test with `-neckSlim`, which is not committed,
and measured as above.

| man | target | base cm before > after | mid cm before > after | base / mid after | neck-side-to-acromion slope before > after |
|---|---|---|---|---|---|
| Starved Rebel | 23.9 | 42.2 > 33.1 | 29.6 > 23.9 | 1.38 | 32 > 25 deg |
| Muay Thai woman | 29.6 | 46.5 > 43.9 | 37.2 > 31.2 | 1.41 | 29 > 24 deg |
| Lady Ashford | 27.7 | 44.6 > 39.1 | 36.7 > 28.0 | 1.40 | 32 > 26 deg |
| staff monk | 33.6 | 48.7 > 47.7 | 37.8 > 34.6 | 1.38 | 23 > 20 deg |
| duel samurai | 34.9 | 46.1 > 46.1 | 37.3 > 35.0 | 1.32 | 22 > 18 deg |
| Spear Footman | 34.1 | 48.0 > 46.1 | 36.3 > 33.4 | 1.38 | 23 > 19 deg |
| Noble Knight | 38.2 | 50.7 > 42.5 | 37.0 > 33.5 | 1.27 | 24 > 18 deg |
| Heavyweight Boxer | 40.1 | 51.8 > 45.5 | 41.1 > 37.8 | 1.20 | 25 > 21 deg |
| Sumo | 46.5 | 53.4 > 53.9 | 47.7 > 45.5 | 1.18 | 24 > 23 deg |

- **What it does well.**
  - Light necks come to their own girth: the starved man is now 23.9 cm and the Muay Thai woman 31 cm, against the survey's
    lean woman at 30.4.
  - The heaviest man barely moves.
  - The front-on width at the base drops 1 to 3 cm on light men. This is the "neck as broad as the jaw" the owner saw.
- **Where it falls short.**
  - The base is still 1.3 to 1.4 times the middle on the light men, against the survey's 1.11. Their base ring is measured high
    on the trapezius cone, so the clamp at 0.75 and the 2.6-radii reach stop it short.
  - It slims the cone; it does not lower the M build's trapezius. My slope measure reads flatter, not steeper, because the point
    beside the neck drops as the neck narrows.
  - Two side effects need a look before it goes live:
    - The middle cut also slims the heavyweight boxer (41.1 to 37.8, against his 40.1 girth). His middle ring is read wider than
      the plane cut.
    - Women come out thin (Lady Ashford 28.0, against the survey's 31 to 32). `neckGirth` carries the JS's `slim` 0.85, and that
      is a matter of taste.
  - So the prototype is a start, not the finished fix: see the options below.

### Proof

The proof is in `unity/Docs~/lead/proof/mac-neck/`. It was made with UnitSheets on the field in the official look, rendered twice,
once with `-neckSlim`. Each pair is before on the left and after on the right, front-on and three-quarter, cropped on the pixels
that changed.

- `0-average-archer-and-man-at-arms-gorget.jpg`: an average man, and a man-at-arms with a plate gorget. The gorget follows the
  slimmer neck and still closes.
- `1-knights-mail-and-plate.jpg`:
  - Knight, long sword: plate. **The throat under the bevor changes**: more of the arming collar shows. This is a change to the
    armour fit.
  - English Knight: a mail aventail and collar, which follows the neck.
- `2-light-starved-and-monk-clothed.jpg`: the lightest man (rags) and the staff monk (robe). The clothes hide most of the
  change.
- `3-heaviest-sumo-and-light-kickboxer.jpg`: the heaviest man, nearly unchanged, and a light man unarmoured.
- `4-heavy-boxer-and-light-muaythai.jpg`: a heavy man, and the light woman, whose neck base is drawn in the most.

The full cells are in aw-logs/neck/before and aw-logs/neck/after (not committed).

The change is real but modest at battle distance. The bigger part of the "thick" look is the M build's trapezius shape itself,
and the prototype only draws it in near the neck.

## Why this is not the contained fix

- **The JS goldens.** Turning the prototype on moves the skin of every family body, so BaseBodyTests' 14 men fail at 1e-5
  against `basebody.json`. With `-neckSlim` on, the run filtered to the body, loft and armour classes has 37 failures out of 121. One is the prototype's own
"off by default" check, which is expected. The other 36 are golden failures:

- `BaseBodyTests.SkinIsTheJsBaseBody` (all 14 men);
- `TheNeckRunsUpUnderThePhotoHeadAsInTheJs`;
- `LoftPipelineTests.TheCensusManFromTheReplayIsTheJs` (9 men) and `TheArmourFromTheReplayIsTheJs`;
- `ArmourDrawTests.TheCensusManIsPaintedAndSplitFromTheReplayAsThePageDoes` (9 men) and `TheDuelMenArePainted...`;
- `LoftFitTests.TheBaseSkinIsAddedLikeTheSource`.
- **Armour fit.** FitBaseSkin fits the lofted armour to `BaseBody.DrawnForLoft`. Armour round the neck moves for every armoured
  man (see the knight's bevor above), and so do the fit goldens that read the base skin.
- **The parity looks.** The classic and official looks draw the same mesh. G-COMMON says their captures must not change, and a
  body change that applies only in the Unity-native look would mean building two skins a man.
- Each of these is a policy call for the hub, not a Mac-lane edit.

## Options, with their cost

| option | what | cost | risk |
|---|---|---|---|
| A. Tune the prototype and turn it on | Widen the base reach so the base meets the survey's ratio, measure the middle as the plane cut does so the boxer keeps his girth, then `NeckSlim = true` | 1 line. Then re-baseline basebody.json and the fit goldens from C# (they stop being JS oracles for the neck region), and re-capture the parity looks. About half a day with the gate | Modest change. Some armour throats shift: the knight's bevor gap needs a look |
| B. Fix the builds' weights | Clamp M's weight for the neck and trapezius points only (for example `muscleMost` 1 there), or ease the family off the neck below t 0.4 so shoulderPlus's `neckGirth` and lowered trapezius survive (`ease.neck` from about [-0.2, 0.1]) | Small code change. The same golden, fit and parity cost as A | The seam where the family ends: the JS notes a "toothed seam down its side" when the ease began at 0.2 |
| C. Re-model the M build's neck and trapezius in Blender | `tools/blender/family`: lower and thin the muscular build's trapezius and neck base, then re-bake `hacs-basebody.bytes` | The most work: Blender plus a re-bake (the hub's gen-basebody.mjs) plus all the goldens | The best result: every light man inherits a natural neck at the source |
| D. Wait | Leave it as it stands until the end, as the owner said | None now | None |

**Recommendation.** Do D now. At the end, do A (after tuning), possibly with B's clamp on M for the neck. Do C only if the owner still finds the
trapezius heavy after A. A and B are both one rule for every body, fitted to the survey's base-over-middle ratio and each man's
own `neckGirth`.
