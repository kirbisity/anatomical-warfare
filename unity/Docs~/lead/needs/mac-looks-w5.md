# Mac lane looks-w5: Carrhae's blank head, Mobei's reins

Branch `mac/looks-w5` (from `unity-port/pilot-next` 0971866a). Two look notes from the hub's battle stills. Only Mac folders were
changed (`Viewer/Face`, `Viewer/Render`, `Viewer/Showcase/Editor`, `Viewer/Tests`); nothing in the hub's folders.

## (1) Carrhae 0:47: the near fighter with a blank head

**Who he is.** A Parthian horse archer, `parthianArcher` design 0 ("Ochre tunic, felt cap": the yellow `deel`, a cream felt
bashlyk `#c8bc9e`). He is a crowd man (his own template).

**Why his head is blank.** A crowd man is drawn in his template's *painted* head (the coarse far head, coloured from the face's
thumbnail: no eyes, no brows, a smooth pale mask) until his template's *photo* head is made. The photo head is asked for the first
time he comes near (`CrowdFacePixels`, 24 px), shaped on a worker, at most two at a time, its maps loaded, then made one a frame.
In a fight these waits run about 20 frames on average and up to 60-70 (over a second) (proof runs below), and longer after a camera
cut that brings many men near at once. The shapes were started in the men's order as met, not by how near they are, so a man right
by the camera could wait behind farther men. Under the cream bashlyk, which hides his hair and is drawn plain (no felt detail),
the painted face reads as a blank mannequin head.

It is **not** the head bank: `-hacsHeadBank 0` draws the same painted head (carrhae4 vs carrhae4nb near shots), and the bank's
paint packing is exact to 0.125 of an 8-bit step. It is not `_SHOE_PAINT` (feet only), nor a missing face map (every face set's
maps are in `Resources/Faces`), nor a missing helmet (the bashlyk look is baked and drawn).

**Measured (Carrhae, 46 s, five near shots each; -hacsPhotoBySize 0 = old order):** photo heads of men who came close (3x
`CrowdFacePixels`): carrhae8a old order longest 17 / mean 9.3 frames; carrhae8b new longest 73 / mean 16.6 in the busiest still (a
camera cut that brought 13 men close at once), 7 frames in the others. The wait is bounded by the two-builds cap, not the order;
the fix makes the nearest come first but a cut into a crowd still shows painted heads for up to ~1 s. A real cure would be a
cheaper first face (the photo albedo on the painted lattice) - not done.

**Fix (e1884ec9b, 69b8dc1e7, and the last commit on the branch).**
- The waiting photo heads are started after each frame's men, the largest on screen first (`StartPhotoShapes`); a man close by
  (3x `CrowdFacePixels` or more) may take one build beyond the two-at-a-time cap.
- A shape that is done is made into its head in the same order: the man who came largest first.
- Its face maps' loads start with the shape, not after it.
- `-hacsPhotoBySize 0` gives the old order (A/B). `HeadRenderer.NearPainted`, `PhotoWaitLongest/Mean` and `CloseWait*` report it;
  BigBattleProof writes them in each still's men list.

**Other units.** The same holds for every crowd man of every battle (it is the crowd's near-face path, not a Parthian thing); the
fix is general. Seen in the proof runs also at Mobei (xiongnu riders near the camera with painted heads for the first frames).

**Left for later (not done here, worth a look):**
- The helmet looks draw soft headgear plain: the web's `detailmaps.js` gave the bashlyk, bork, felt hats etc. a `felt` detail map,
  the Unity look has none, so a cream felt cap reads as a smooth white shell in desert light.
- `FigureRenderer` draws the corner's bobble (a blue or red ball) over every bare-headed crowd man (`crowd && crowdMan && !_helmDrawn`);
  near the camera it floats over his hair (carrhae3 20 s near shot). Probably meant for far crowds only.

## (4) Mobei 0:29: horses without bridles or reins

**Was tack meant to be drawn?** Yes, and it is. The web's `horsemesh.js` builds a bridle (browband, noseband, cheekpieces,
throatlatch, bit and rings) on every horse model, baked into `hacs-horsetack(-roster).bytes` (every roster template has its head
pieces: 362 soft + 100 metal vertices) and drawn by `HorseTackRenderer` on the head bone. The reins were the page's `LineSegments`:
a Lines-topology mesh a horse in a call of its own, one pixel wide at any distance and nearly invisible on a dark coat. The bridle's
leather is near-black (`[0.08, 0.055, 0.04]`, as on the web), so on a dark horse at battle distance it does not read either.

**Done (cc375db88): reins as straps, no extra calls.** Each rein is two 2.2 cm leather straps at right angles (so it has width from
the side and from above), laid each frame from the hang's rein line (`HorseHang.UpdateReins`, unchanged) into the tail's mesh:
one call fewer per mounted horse than before (mane, tail+reins). `HorseReinStrapTests` checks the straps (middle on the rein,
width, at right angles, the world bone, triangles).

**Not done (a bigger job, if wanted):** making the bridle itself read at battle distance means wider straps or a lighter leather,
which is a re-bake of the tack (`Tools~/horsetackbake.mjs`, hub's, and `Bake~/horsetack-roster.mjs`) or a viewer-side recolour in
`TackLooks`. Reference (`reference-images/armour/european-armour/napoleonic-cavalry-rider-reenactment-23`): black bridle and
reins read by their width and sheen, not by colour.

## Proof (unity/Docs~/lead/proof/mac-looks-w5/)
- `01-carrhae-near-archer-painted-vs-photo.jpg`: the archer's head before (painted head while his photo head waits) and after.
- `02-mobei-reins-lines-vs-straps.jpg`: a xiongnu rider's horse near the camera, reins as lines (before) and straps (after), with
  the bridle close up.

Tool: `BigBattleProof -proofNear kind[/design] [-proofNearAt horse] [-proofNearDistance m] [-proofNearFrames n]` moves the battle's
own camera next to the nearest man of that outfit after each still (via `AfterCameraPlaced`), focuses the depth of field on him,
and writes `name-near.jpg` and `name-near.txt`.

## Handover (2026-12-18): lane closed, work moves to the Windows hub

**Status.**
- Carrhae blank head: cause found (painted far head shown while a crowd man's photo head waits; not the head bank). Fix shipped as a
  mitigation (by-size order, maps loaded with the shape, one extra build slot for a man close by, made largest-first). Measured, it
  does not reliably shorten the wait after a camera cut into a crowd (see the numbers above): that needs a cheaper first face. Open.
- Crowd photo heads: `-hacsPhotoBySize 0|1` A/B switch; wait stats in BigBattleProof's men lists; `-proofNear` near-shot tool.
- Reins: done (straps in the tail mesh, one call fewer per mounted horse, tested). Bridle colour left as the web's; not re-baked.

**Deadliest Warrior (not started).** Coordinator asked to merge `origin/unity-port/cand-w5c` (VersusFighters / VersusKits /
FighterKits, roster-notes.json) and render each fighter on the Colosseum at phone and PC quality against the web's. Not merged and
not rendered here; no findings yet.

**Sekigahara on the phone (found, not fixed; dropped by priority).** The tiered blocky "stands" behind the camp curtains in the owner's
iPhone shots are the ring's crowd (`PlaceDressing.RingCrowd`: seat boxes, a cloth box and a skin box per person, cloth names
linen/redcloth/bluecloth/hessian/felt/dark/steel), stood by `ShowcaseDirector.StandRingCrowd` when `ShowcaseLooks.PlaceOf` is "ring".
The web's `buildSengoku` has no crowd. Suspect: the ring crowd from an earlier ring fight (or the menu's) is not taken down when the
sengoku duel opens through `OpenShowcase`'s retune branch (it returns right after `Retune`, which skips every Stand call while
`!_begun`). Check that path first; the fix is to call `StandRingCrowd(v)` (and the other Stands) on every open. The bamboo fence
is `SengokuCamps`' palisade (the owner's no-fences rule; coordinate with mac/natural-edges).

**Known issues.**
- Soft headgear (bashlyk, felt hats) has no felt detail map in Unity (web: detailmaps.js 'felt'); a cream cap reads as a white shell.
- `FigureRenderer` draws the corner's bobble ball over bare-headed crowd men even near the camera.
- Far body LOD looks naked when forced near (only seen with the proof tool's near camera).
