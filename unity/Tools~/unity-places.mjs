// What Unity's places have otherwise than the web game's frozen tables (src/env/config.js): read by every generator that writes a place's air, plants, land or looks, right after it loads
// the config, so that all of them say the same.
import { load } from './golden/run.mjs';

const { PLACE_ENV } = await load('src/env/config.js');

// Agincourt, 25 October 1415 (3 November by our calendar), some way past nine: the sun 14 degrees up stands 136 degrees round from the north, in the south-east. The French stand in the
// north (-x) and Azincourt lies to the west. The web's stood in the north-east, where no sun is at that hour. (Measured from +x, a page's azimuth goes toward the west.)
const fromNorth = 136.2 * Math.PI / 180;
PLACE_ENV.agincourt.sun.azimuth = Number(Math.atan2(-Math.sin(fromNorth), -Math.cos(fromNorth)).toFixed(3));
