// `node --import ./unity/Tools~/live/count-register.mjs unity/Tools~/live/sessions.mjs --coverage`: installs count-hooks.mjs (the call counter
// of the control files and sim.js) for every module loaded after it.
import { register } from 'node:module';

register('./count-hooks.mjs', import.meta.url);
