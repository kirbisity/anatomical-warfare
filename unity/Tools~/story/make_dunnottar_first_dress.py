"""The look of Dunnottar's first area that is not walked (the Black Hill and the gate), as a "dress" list in the Scottish kit's form
(ScotsKit.Dress): python make_dunnottar_first_dress.py OUT.json. The first area's own generator (make_dunnottar_place.py) appends the list to
its place.json's "dress"; nothing here is ground, so no way and no check changes.

The Black Hill, March 1652: rough grazing, gorse, a path worn to the brink by eight months of watching, and the trace of the leaguer: a
breastwork of thrown-up earth with gabions on its castle side either hand of the road, two wet tents behind it, a fire long out. The brink
falls away in the same pudding stone as the rock opposite, so the gap is felt. The gate: its margin, the corbels of its wall head, Benholm's
corners, and the living rock under all of it in place of boxes' sides."""
import json, math, sys

HILL = 48.0
path = [[-204, 16], [-186, 10], [-168, 5], [-152, 3.4], [-138, 1.2], [-122, -1], [-110, 0]]
dress = []
def add(kind, id, **more): dress.append(dict(kind=kind, id=id, **more))

# the way worn to the brink and on down the road, and the moor either side of it
add("path", "hill-way", points=path, width=1.5)
add("path", "road-way", points=[[-110, 0], [-84, 0.8], [-56, -0.6], [-24, 0]], width=2.6)
add("moor", "hill-moor", at=[-160, 0], size=[98, 78], y=HILL, points=path + [[-110, 0], [-146, 0]], width=1.3)
# the hill's edges: no ruled line and no wall, a turf dyke grown over and gorse along it
add("bank", "hill-edge-north", points=[[-209, 38.6], [-186, 39.4], [-160, 38.2], [-134, 39.6], [-111, 38.4]], width=5, high=1.5, y=HILL)
add("bank", "hill-edge-south", points=[[-209, -38.4], [-182, -39.5], [-155, -38.3], [-130, -39.4], [-111, -38.6]], width=5, high=1.5, y=HILL)
add("bank", "hill-edge-west", points=[[-208.4, 38], [-209.2, 14], [-208.2, -12], [-209, -38]], width=5, high=1.7, y=HILL)
for i, (x, z, w, d, h) in enumerate([(-196, 36, 22, 5, 1.9), (-160, 36.5, 30, 4, 1.7), (-124, 36, 20, 5, 2.0), (-190, -36, 26, 5, 1.8), (-150, -36.5, 28, 4, 1.9),
                                     (-120, -36, 16, 5, 1.7), (-206, 20, 4, 24, 1.9), (-206, -18, 4, 28, 1.8),
                                     (-175, -22, 8, 5, 1.5), (-131, 26, 6, 6, 1.4), (-190, 25, 7, 4, 1.5), (-163, 21, 4, 3, 1.2), (-180, -8, 3, 3, 1.1)]):
    add("gorse", "gorse-%d" % i, at=[x, z], size=[w, d], y=HILL, high=h)
# the leaguer's trace: a breastwork toward the castle either hand of the road, gabions on its far side, two tents and a dead fire behind
for name, line, baskets in (("south", [[-121, -30], [-119.4, -20], [-120.6, -9.5]], [[-119.4, -29], [-117.9, -20], [-119.0, -10]]),
                            ("north", [[-120.6, 9.5], [-119.0, 18], [-121, 27]], [[-119.0, 10], [-117.5, 18], [-119.4, 26]])):
    add("bank", "leaguer-work-" + name, points=line, width=3.4, high=0.95, stone="earth", y=HILL)
    add("gabions", "leaguer-gabions-" + name, points=baskets, y=HILL)
add("tent", "leaguer-tent-a", at=[-134, 17], size=[3.4, 2.4], y=HILL, high=1.9)
add("tent", "leaguer-tent-b", at=[-128.5, 22.5], size=[2.4, 3.2], y=HILL, high=1.8, axis="z")
add("deadfire", "leaguer-fire-out", at=[-131.5, 13.5], y=HILL)
# the neck the road goes down: its sides fall away in turf and rock, not as a wall (each line's right hand is its outside)
add("scarp", "neck-south", points=[[-110, -6], [-24, -6]], y=[HILL, 18], eave=2, out=30)
add("scarp", "neck-north", points=[[-24, 6], [-110, 6]], y=[18, HILL], eave=2, out=30)
# the brink: the hill's east face in the rock's own stone, either hand of the road (rock on the left hand of each line)
add("crag", "brink-south", points=[[-109.6, -40.5], [-109.6, -8.5]], y=[4, HILL - 0.3])
add("crag", "brink-north", points=[[-109.6, 8.5], [-109.6, 40.5]], y=[4, HILL - 0.3])

# the gate: the rock it stands on, its margin and wall head, Benholm's corners
add("crag", "fiddle-south", points=[[-24, -7.4], [2, -7.4]], y=[-9, 17.7], sea=-7)
add("crag", "fiddle-north", points=[[10, 7.4], [-24, 7.4]], y=[-9, 17.7], sea=-7)
add("crag", "ledge-west", points=[[9.6, -7.4], [9.6, -24.4]], y=[-9, 21.7], sea=-7)
add("crag", "ledge-south", points=[[9.6, -24.4], [45, -25.4]], y=[-9, 21.7], sea=-7)
add("crag", "shelf-north", points=[[39.4, 14.4], [9.6, 14.4]], y=[-9, 21.7], sea=-7)
add("crag", "shelf-west", points=[[9.6, 14.4], [9.6, 7.4]], y=[-9, 23.7], sea=-7)
# the rock wrapped round the boxes a player meets first, so no box shows: face, corners and top edge (sides of each box: s, e, n, w)
# (the stair's south cheek is a rubble retaining wall now, in the place's generator: a fin of rock two metres thick and nine high was a box whatever was hung on it)
add("rockwrap", "shelf-wrap", at=[20, 8], size=[20, 12], y=[18, 24], sides="ws", out=0.35, width=0.3)   # the shelf north of the stair: little lean, the stair runs beside it
add("rockwrap", "cleft-wrap", at=[35, -9.5], size=[10, 9], y=[22, 33], sides="nw", out=0.7, width=0.8)  # the rock south of the court
add("rockwrap", "fiddle-lip", at=[-7, 0], size=[34, 14], y=[16.6, 18], sides="sn", out=0.5, stone="turf")   # the Fiddle Head's long edges
add("rockwrap", "ledge-lip", at=[20, -14], size=[20, 20], y=[20.6, 22], sides="ws", out=0.5, stone="turf")  # the keeper's ledge
add("path", "fiddle-way", points=[[-24, 0], [-8, 0.5], [10, 0]], width=2.4)
add("doorframe", "gate-margin", at=[28.4, 0.0], y=[26, 29.4], width=2.6, facing=math.pi, lit=0.0)
add("corbels", "gate-corbels", at=[29.0, 0.0], size=[1.2, 10.0], y=34.6, out=0.25)
for sx, sz, x, z in ((-1, -1, 30, 5), (1, -1, 39.4, 5), (-1, 1, 30, 14), (1, 1, 39.4, 14)):
    add("quoins", "benholm-quoins", at=[x, z], y=[22, 40], size=[sx, sz])
add("corbels", "benholm-corbels", at=[34.7, 9.5], size=[9.4, 9.0], y=39.6, out=0.25)

json.dump(dress, open(sys.argv[1], "w"), indent=1)
print("dunnottar first dress:", len(dress), "pieces")
