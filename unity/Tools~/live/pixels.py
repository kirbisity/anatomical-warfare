"""How far two stills differ: pixels.py A.png B.png. The share of pixels past 2 of 255 in any channel, the greatest difference, and where."""
import sys
import numpy as np
from PIL import Image

a, b = (np.asarray(Image.open(p).convert('RGB')).astype(int) for p in sys.argv[1:3])
d = np.abs(a - b).max(2)
y, x = np.unravel_index(int(d.argmax()), d.shape)
print('%.4f%% of pixels differ by more than 2; most %d at %d,%d' % (100 * (d > 2).mean(), d.max(), x, y))
