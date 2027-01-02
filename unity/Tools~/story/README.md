# The story's data, and what writes it

The story module (Assets/Hacs/Story) reads Unity-owned files under Assets/StreamingAssets/Content/stories/<id>/:
`level.json` (areas, links, things, deeds, endings, triggers, settings, minds), `words.json` (English and Chinese), `place.json` (the ground).
They are written by the scripts here, so a change of the design costs minutes. Run from unity/Assets/StreamingAssets/Content:

    python ../../../Tools~/story/make_story_data.py ../../../Tools~/story/routes.json stories/dunnottar   # level.json, words.json
    python ../../../Tools~/story/make_dunnottar_place.py stories/dunnottar                                # place.json (slice 1's ground)
    python ../../../Tools~/story/make_yard.py stories/yard                                                # the tests' small yard
    python ../../../Tools~/story/make_metas.py stories                                                    # a .meta for any new file
    python ../../../Tools~/story/routes_check.py                                                          # the design's own proof of routes.json

`routes.json` is Dunnottar's graph as designed (40 areas, 59 links). A place is written in the picture's true plan: every pair on the ground
is [east, north] in metres, every facing counter-clockwise from east; the module turns it into the simulation's space in StorySpace.cs alone.
The tests: `dotnet test unity/dotnet-story/Hacs.Story.Tests.csproj`.

## Walking a way in the drawn game

`-hacsStory dunnottar -hacsSeconds 0 -hacsWalk "<steps>"` walks the player by proof (PlayerProof.Story.cs, Walk): steps comma by comma. A link's name walks
its proof points from the place's data (`-name` backward); `to:E:N` a point; `run`, `walk`, `creep` the pace; `act` uses what is at hand; `dark` waits until
the light is off him; `unseen` (or `unseen:S`) waits until nobody of the watch would see him at the next point, by the story's own rule (the light there, each
man's distance, facing and line), and fails after S s (90) saying who still would; `careful` asks that before every point (`bold` ends it); `wait:S`; `shot:NAME`.
He is steered along each leg two metres ahead of himself, and a man who makes no step for 15 s fails the walk with where he stands. A still every few seconds as he goes (walk-NN.png), each step written to proof.txt, and at the end
`walk DONE: in AREA, open ..., never hunted | hunted on the way, never seen | seen`, or `walk FAILED ...`.

Through the Gate by the Lion's Den and the windlass, unseen (the corporal's lantern is waited out at the court and at the guardroom):
`run,moor-fiddle,creep,fiddle-lionden,to:42:-10,unseen:120,to:42:-4,to:46:0,to:74:0,unseen:120,to:76.3:1.8,to:77.5:4,unseen:120,to:84:3.6,act,shot:windlass,wait:14,shot:after`
(unseen to the windlass; passed 12-25 at 2a37d4cf0, before the rounds were tightened). Seen and hunted:
`run,moor-fiddle,walk,fiddle-lionden,run,lionden-gate,to:36:0,wait:8,shot:hunted,wait:25,shot:woke`
`creep` is the quiet step (the held key: half a walk's pace, heard a third as far; an `act` under it is done slowly).

A second story: its data in `StreamingAssets/Content/stories/<id>/` and one row in `StoryHost.Settings` (Player/Story/StorySetting.cs); `-hacsStory <id>` opens it.
`rounds.py` (offline): how often a careless man crossing a corporal's round is caught, and how long the crossing lies dark.
Seen (he runs in): `run,moor-fiddle,fiddle-lionden,lionden-gate,to:60:0,wait:30,shot:hunted`

## Where a man can come to rest and not get out

    python ../../../../../Tools~/story/traps.py place.json place-top.json place-sea.json [--open]      # from stories/dunnottar; 10 s

The castle's first rule: fall and climb out, or fall and die, never stuck. Every standing place reached from the start by walking and by drops under 9 m
must have a way back by walking and by drops a man lets himself down (3.5 m). Run it after any change of a place's ground; it must say `traps: 0`.
