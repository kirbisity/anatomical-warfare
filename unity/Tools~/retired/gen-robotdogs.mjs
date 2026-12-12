// The tables of src/robotdogs.js as typed C# (slice C4d): node unity/Tools~/gen-robotdogs.mjs [--check] -> Core/Horses/RobotDogsTables.g.cs.
// The rules are gen-tables-lib.mjs's; here which objects are dictionaries (ROBOT_DOGS by a breed's key) and the class names. The module's three
// tables are the live values (dogShape, dogHarmAt and dogTurning run at load: their results are the tables, so the port carries no function).
// The three dogs share DOG_GAITS (one array, the same four gait objects): the lib's identity links keep that.
// A horse's `shape` is a dog's DogShape or mounted.js's HORSE_SHAPE (mounted.js:136 `breed.shape ?? HORSE_SHAPE`), one kind (E4a): DogShape
// holds HORSE_SHAPE's `brain` too (a sample of the live table's own), which no dog's shape has; gen-mounted.mjs reads HORSE_SHAPE as a DogShape.

import { generateModule } from '../gen-tables-lib.mjs';
import { HORSE_SHAPE } from '../../../src/physics/mounted.js';

await generateModule({
  generator: 'gen-robotdogs.mjs',
  module: 'src/robotdogs.js',
  moduleClass: 'RobotDogsTables',
  namespace: 'Hacs.Sim',
  out: 'Horses/RobotDogsTables.g.cs',
  dataFile: null,
  summary: 'The tables of src/robotdogs.js (immutable after Load), in the order the module declares them.',
  names: {
    'RobotDogsTables.ROBOT_DOGS.*': 'RobotDog',
    'RobotDog.legs': 'DogKnees',
    'RobotDog.stance': 'DogStance',
    'RobotDog.harm': 'DogHarm',
    'RobotDog.shape': 'DogShape',
    'DogShape.parts[]': 'DogPart',
    'DogShape.legs[]': 'DogLeg',
    'RobotDog.gaits[]': 'DogGait',
    'DogGait.phase': 'DogPhase',
    'RobotDogsTables.DOG_JUMP': 'DogJump',
    'DogJump.angle': 'DogJumpAngle',
    'DogShape.brain': 'HorseBrain',
    'RobotDogsTables.ROBOT_SHELL': 'RobotShell',
    'RobotShell.parts.*': 'RobotShellPart',
  },
  maps: ['RobotDogsTables.ROBOT_DOGS', 'RobotShell.parts'],
  samples: { DogShape: { brain: HORSE_SHAPE.brain } },
});
