// The tables of src/robotdogs.js as typed C# (slice C4d): node unity/Tools~/gen-robotdogs.mjs [--check] -> Core/Horses/RobotDogsTables.g.cs.
// The rules are gen-tables-lib.mjs's; here which objects are dictionaries (ROBOT_DOGS by a breed's key) and the class names. The module's three
// tables are the live values (dogShape, dogHarmAt and dogTurning run at load: their results are the tables, so the port carries no function).
// The three dogs share DOG_GAITS (one array, the same four gait objects): the lib's identity links keep that.

import { generateModule } from './gen-tables-lib.mjs';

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
    'RobotDogsTables.ROBOT_SHELL': 'RobotShell',
    'RobotShell.parts.*': 'RobotShellPart',
  },
  maps: ['RobotDogsTables.ROBOT_DOGS', 'RobotShell.parts'],
});
