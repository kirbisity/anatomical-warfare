Sound (the samples, the ambience loops, the stings)
--------------------------------------------------
The game's recorded sound effects and ambience loops are the web game's own files (src/audio/samples/*.mp3, carried into the player by
GameAssets as "samples/<name>"): cut from the project owner's screen recordings (2026-10-29 to 2026-11-18), each labelled on screen,
as src/audio/samples/README.md lists them file by file (source recording, time, label, trim). No third-party licence is recorded for
them there. The victory and defeat stings (music/victory, music/defeat) are recordings supplied to the project (src/audio/music/
manifest.js). The step's heel thud is made by the game itself (a sine, Assets/Hacs/Viewer/Audio/Play/HacsAudioClips.cs).

The take table (Assets/Hacs/Viewer/Audio/Play/Resources/HacsAudioTakes.json) is measured from those files by the project's own tool
(unity/Tools~/audio/cues.mjs --takes, with ffmpeg run at build time of the table only; ffmpeg is not shipped).

If the project adds Steam Audio (Valve Corporation, https://github.com/ValveSoftware/steam-audio) for the 3D rendering, its licence
(Apache License 2.0) and notices go here with it; the sound plays without it (Unity's own panning).

The stories' recorded sounds
----------------------------
150 sounds of the two stories (samples/ step-snow-..., floor-creak-..., loop-ruinwind and so on) are made from the recordings below. All were changed: cut,
mixed to mono, filtered, faded, set to one loudness, some mixed with others or made into a loop. Which file is made from which, and how: unity/Docs~/
story-sounds.md in the project. The authors do not endorse this game.

Under Creative Commons Attribution (credit required):

- "Coughing.wav" by BIGTexan7213 (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/BIGTexan7213/sounds/178997/: cough-7
- "Cough.wav" by CarlosSolano019 (CC BY 3.0, https://creativecommons.org/licenses/by/3.0/), https://freesound.org/people/CarlosSolano019/sounds/132601/: cough-6
- "Church Bell" by CosmicEmbers (CC BY 3.0, https://creativecommons.org/licenses/by/3.0/), https://freesound.org/people/CosmicEmbers/sounds/160689/: churchbell-1
- "Barking dog far away" by dersuperanton (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/dersuperanton/sounds/433697/: dog-2
- "Man cough" by dersuperanton (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/dersuperanton/sounds/433639/: cough-1
- "Writing on a paper" by dersuperanton (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/dersuperanton/sounds/433652/: pen-1
- "20070128.cough.wav" by dobroide (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/dobroide/sounds/30091/: cough-2/3
- "gasp.wav" by drotzruhn (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/drotzruhn/sounds/405203/: gasp-female-2/3
- "Raven Call.wav" by filmmt (CC BY 3.0, https://creativecommons.org/licenses/by/3.0/), https://freesound.org/people/filmmt/sounds/219599/: raven-1/2/3/4, raven-rise-1/2
- "Snapping, Wooden Fence, H.wav" by InspectorJ (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/InspectorJ/sounds/352182/: door-break-4
- "Snapping, Wooden Fence, J.wav" by InspectorJ (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/InspectorJ/sounds/352186/: door-break-2
- "Snapping, Wooden Fence, T.wav" by InspectorJ (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/InspectorJ/sounds/352202/: door-break-3
- "Falling logs 01" by Jagadamba (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/Jagadamba/sounds/258042/: beam-3
- "Snow Footsteps Foley 1222014.flac" by JamesLPlummer (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/THEWULFMAN/sounds/215137/: step-snow-heavy-1/2/3/4/5/6
- "Wind under the roof, Riga, Latvia" by john grzinich (CC BY 3.0, https://creativecommons.org/licenses/by/3.0/), https://archive.org/details/aporee_13138_15368: loop-ruinwind
- "Breaking wood" by jorickhoofd (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/jorickhoofd/sounds/178658/: beam-4
- "Fire Torch_Whoosh 2(medium speed).wav" by kev_durr (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/kev_durr/sounds/426209/: torch-swing-4
- "Fire Torch_whoosh 1 (medium speed).wav" by kev_durr (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/kev_durr/sounds/426208/: torch-swing-3
- "Torch_Swinging_ medium speed 1.wav" by kev_durr (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/kev_durr/sounds/426207/: torch-swing-1/2
- "FootstepWoodCreak01.wav" by kingof_thelab (CC BY 3.0, https://creativecommons.org/licenses/by/3.0/), https://freesound.org/people/kingof_thelab/sounds/340212/: floor-creak-8
- "wind indoors 001 150823_0735.wav" by klankbeeld (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/klankbeeld/sounds/320693/: loop-ruinhowl
- "Snores / Ronquidos" by lebosqui (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/lebosqui/sounds/151255/: snore-6
- "Breath_Scared_04.wav" by LittleRobotSoundFactory (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/LittleRobotSoundFactory/sounds/270512/: gasp-male-1
- "Breath_Scared_05.wav" by LittleRobotSoundFactory (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/LittleRobotSoundFactory/sounds/270511/: breath-fear-male-4
- "Breath_Scared_06.wav" by LittleRobotSoundFactory (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/LittleRobotSoundFactory/sounds/270510/: gasp-male-2
- "Breath_Scared_08.wav" by LittleRobotSoundFactory (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/LittleRobotSoundFactory/sounds/270514/: breath-fear-male-5
- "Breath_Scared_10.wav" by LittleRobotSoundFactory (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/LittleRobotSoundFactory/sounds/270499/: breath-fear-male-2
- "Breath_Scared_13.wav" by LittleRobotSoundFactory (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/LittleRobotSoundFactory/sounds/270498/: breath-fear-male-1
- "Breath_Scared_15.wav" by LittleRobotSoundFactory (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/LittleRobotSoundFactory/sounds/270504/: breath-fear-male-3
- "snow_22.wav" by max_b_jo (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/iujhu/sounds/269864/: step-snow-walk-2
- "snow_24.wav" by max_b_jo (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/iujhu/sounds/269860/: step-snow-walk-4
- "snow_5.wav" by max_b_jo (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/iujhu/sounds/269847/: step-snow-walk-3
- "snow_6.wav" by max_b_jo (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/iujhu/sounds/269855/: step-snow-walk-5
- "snow_9.wav" by max_b_jo (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/iujhu/sounds/269856/: step-snow-walk-1
- "Cough_07.wav" by n_audioman (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/n_audioman/sounds/331061/: cough-4
- "Cough_10.wav" by n_audioman (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/n_audioman/sounds/331063/: cough-5
- "Snow Footsteps Running" by qubodup (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/qubodup/sounds/216570/: step-snow-run-1/2/3/4/5/6
- "Seagull_01.wav" by RSilveira_88 (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/RSilveira_88/sounds/216202/: gull-1/2
- "Seagull_06.wav" by RSilveira_88 (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/RSilveira_88/sounds/216208/: gull-3
- "Floor Squeak" by ScouseMouseJB (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/apolloaiello/sounds/328156/: floor-creak-1/2/3/4
- "Tree stump breaks and falls.wav" by speedygonzo (CC BY 3.0, https://creativecommons.org/licenses/by/3.0/), https://freesound.org/people/speedygonzo/sounds/257650/: beam-2
- "Oshiire.mp3" by Taira Komori (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/Taira%20Komori/sounds/212747/: door-paper-4
- "Corbeau 4.wav" by trouxel (CC BY 3.0, https://creativecommons.org/licenses/by/3.0/), https://freesound.org/people/trouxel/sounds/250810/: crow-2/3
- "Sliding Wooden Door.wav" by yadronoff (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/yadronoff/sounds/320418/: door-paper-1/2/3
- "Lintu, lentoonlähtö, siivet / Bird, takeoff, wings flapping, a big bird, capercaillie" by YleArkisto (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/), https://freesound.org/people/YleArkisto/sounds/388973/: wings-1/2, raven-rise-1/2

The Freesound recordings among them come through the dataset FSD50K by Eduardo Fonseca, Xavier Favory, Jordi Pons, Frederic Font and Xavier Serra
(CC BY 4.0, https://zenodo.org/records/4060432).

CC0 or public domain (no credit required, given with thanks):

- "019-stekani psa z dalky.wav" by 13GPanska_Dubnova_Magdalena (CC0 1.0), https://freesound.org/people/13GPanska_Dubnova_Magdalena/sounds/379181/: dog-1
- "Fire_Wood_Crackle_Dry.WAV" by 29chaza (CC0 1.0), https://freesound.org/people/29chaza/sounds/418274/: embers-4/5/6
- "Thump 2" by _stubb (CC0 1.0), https://freesound.org/people/_stubb/sounds/389630/: mat-1/2
- "The Book of Psalms, King James Version (version 2), section 43 (Psalms 128-134)" by a LibriVox volunteer (not named in the archive's record) (Public domain (Mark 1.0)), https://archive.org/details/bible_kjv_19_psalms_1207_librivox: psalm-1
- "Fire -massive no cracking.wav" by Aegersum (CC0 1.0), https://freesound.org/people/Aegersum/sounds/387924/: loop-torch
- "Utena, Lithuania, snow falls from trees" by alas23/sala (Public domain (Mark 1.0)), https://archive.org/details/aporee_51963_59336: snowfall-1/2/3
- "fire crackling, fireplace, BBQ" by AlexanderChe (CC0 1.0), https://freesound.org/people/AlexanderChe/sounds/410404/: embers-1/2/3
- "Steps on snow passing by" by Aurelon (CC0 1.0), https://freesound.org/people/Aurelon/sounds/422630/: step-snow-walk-6/7/8
- "splitting an old tree trunk, close up, one single crack, H6.wav" by Bini_trns (CC0 1.0), https://freesound.org/people/Bini_trns/sounds/354104/: beam-1
- "151920_carroll27_exhale_mono.aif" by carroll27 (CC0 1.0), https://freesound.org/people/carroll27/sounds/398944/: breath-hold-male-2
- "Clatter wood_01.wav" by deleted_user_2104797 (CC0 1.0), https://freesound.org/people/Adam_N/sounds/349266/: shutter-3
- "Clatter wood_03.wav" by deleted_user_2104797 (CC0 1.0), https://freesound.org/people/Adam_N/sounds/349264/: shutter-2
- "Clatter wood_04.wav" by deleted_user_2104797 (CC0 1.0), https://freesound.org/people/Adam_N/sounds/349263/: shutter-1
- "Clatter wood_07.wav" by deleted_user_2104797 (CC0 1.0), https://freesound.org/people/Adam_N/sounds/349268/: shutter-5
- "Clatter wood_08.wav" by deleted_user_2104797 (CC0 1.0), https://freesound.org/people/Adam_N/sounds/349267/: shutter-4
- "Creak_floorboard 01.wav" by deleted_user_2104797 (CC0 1.0), https://freesound.org/people/Adam_N/sounds/164494/: floor-creak-9
- "Sigh_1_Female" by Drkvixn91 (CC0 1.0), https://freesound.org/people/Drkvixn91/sounds/318084/: breath-hold-female-2
- "Sigh_2_Femal" by Drkvixn91 (CC0 1.0), https://freesound.org/people/Drkvixn91/sounds/318082/: breath-hold-female-1
- "Sigh_3_Female" by Drkvixn91 (CC0 1.0), https://freesound.org/people/Drkvixn91/sounds/318089/: breath-hold-female-4
- "Sigh_5_Female" by Drkvixn91 (CC0 1.0), https://freesound.org/people/Drkvixn91/sounds/318086/: breath-hold-female-3
- "running in grass" by EvanSki (CC0 1.0), https://freesound.org/people/ETM654/sounds/411148/: mat-2/4, straw-stab-1/2/4
- "Cough Cof Cof Cof" by fmceretta (CC0 1.0), https://freesound.org/people/fmceretta/sounds/410493/: cough-8
- "satisfiedSigh.wav" by garynoden (CC0 1.0), https://freesound.org/people/garynoden/sounds/334061/: breath-hold-male-3
- "distant_dog.wav" by Heigh-hoo (CC0 1.0), https://freesound.org/people/Heigh-hoo/sounds/54545/: dog-3
- "leafpilehit.wav" by j1987 (CC0 1.0), https://freesound.org/people/j1987/sounds/106130/: mat-1/3, straw-stab-1/3/4
- "Male Gasp 1.wav" by jawbutch (CC0 1.0), https://freesound.org/people/jawbutch/sounds/344407/: gasp-male-3
- "Mask Breathing Sound " by Kodack (CC0 1.0), https://freesound.org/people/Kodack/sounds/256519/: breath-mask-1/2/3/4/5
- "Anvil - Lokomo 125 kg - Hammer on 16mm steel 1 time" by ldezem (CC0 1.0), https://freesound.org/people/ldezem/sounds/386108/: hammer-4
- "Anvil - Lokomo A 100 kg - Forging extremely hot steel 1 time" by ldezem (CC0 1.0), https://freesound.org/people/ldezem/sounds/386122/: hammer-3
- "Anvil - Lokomo A 100 kg - Forging hot steel 1 time" by ldezem (CC0 1.0), https://freesound.org/people/ldezem/sounds/386116/: hammer-1
- "Anvil - Lokomo A 100 kg - Forging very hot steel 1 time" by ldezem (CC0 1.0), https://freesound.org/people/ldezem/sounds/386119/: hammer-2
- "Hornby Island, BC, Canada - Ravens" by Matt Rogalsky (Public domain (Mark 1.0)), https://archive.org/details/aporee_32986_37899: raven-5, raven-rise-2
- "Male Snore 2.wav" by mattyharm (CC0 1.0), https://freesound.org/people/mattyharm/sounds/432996/: snore-1/2/3/4/5
- "Breath" by mcroce (CC0 1.0), https://freesound.org/people/mcroce/sounds/234335/: breath-fear-female-3/4, gasp-female-1
- "Frightened Breathing.aiff" by nickrave (CC0 1.0), https://freesound.org/people/nickrave/sounds/112557/: breath-fear-female-1/2
- "RockScrape03.wav" by nickyg11p (CC0 1.0), https://freesound.org/people/nickyg11p/sounds/390858/: slab-1
- "Female Breathing Heavily (2)" by OwlStorm (CC0 1.0), https://freesound.org/people/OwlStorm/sounds/151215/: breath-fear-female-5
- "Wooden gate creaks, strong winds, Westwood Marsh, 8J3Q+2H Halesworth, UK - Creaking wooden gate in strong wind, beautiful sunset" by Peter Cusack (Public domain (Mark 1.0)), https://archive.org/details/aporee_55554_63501: loop-woodcreak
- "Klondike Park Lake Ice Booms, Augusta, Missouri, USA - Ice Booms" by Pierrot Desperes (Public domain (Mark 1.0)), https://archive.org/details/aporee_51900_59267: ice-1/2/3/4
- "Exhalacion tranquila" by Pipe98x (CC0 1.0), https://freesound.org/people/Pipe98x/sounds/409864/: breath-hold-male-4
- "Exhale" by SoundsAreGr8 (CC0 1.0), https://freesound.org/people/SoundsAreGr8/sounds/340984/: breath-hold-male-1
- "floorboards creaking" by stondi (CC0 1.0), https://freesound.org/people/stondi/sounds/248258/: floor-creak-5/6/7
- "Corbeau 2.wav" by trouxel (CC0 1.0), https://freesound.org/people/trouxel/sounds/250094/: crow-1
- "Wood Crack 5" by utsuru (CC0 1.0), https://freesound.org/people/corkscr3w/sounds/183450/: door-break-1
- "Dry Grass Crunch.wav" by worthahep88 (CC0 1.0), https://freesound.org/people/worthahep88/sounds/319206/: mat-3/4, straw-stab-2/3
- "Footsteps in snow.wav" by XiiiSamples (CC0 1.0), https://freesound.org/people/XiiiSamples/sounds/382275/: step-snow-creep-1/2/3/4/5/6
