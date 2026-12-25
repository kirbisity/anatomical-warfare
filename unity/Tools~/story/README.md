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
the light is off him; `wait:S`; `shot:NAME`. A still every few seconds as he goes (walk-NN.png), each step written to proof.txt, and at the end
`walk DONE: in AREA, open ..., never hunted | hunted on the way, never seen | seen`, or `walk FAILED ...`.

Through the Gate by the Lion's Den and the windlass, creeping:
`run,moor-fiddle,creep,fiddle-lionden,lionden-gate,to:81:0,to:84:-3,act,shot:windlass,to:81:6,to:81:30,to:80:33,shot:pends`
The same at a run (to be seen): replace `creep` by `run`.
