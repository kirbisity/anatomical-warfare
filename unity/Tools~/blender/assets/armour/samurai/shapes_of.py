"""What the samurai's pieces share: his bare limbs as clean ovals (nothing he wears under them is the game's), and the do's outline."""
import numpy as np
from around import cut
from joint import Sleeve
from kit import HAND_STUB
from shapes import Limb

# The do's own outline from the hips to the neck: how far before, behind and to each side of the middle (m on the 1.742 m man). A barrel, widest at the breast.
LINE = [(.80, .146, .160, .196), (.90, .138, .156, .182), (.96, .126, .144, .164), (1.00, .116, .130, .148), (1.04, .111, .118, .134), (1.07, .117, .117, .1320), (1.11, .137, .123, .1355), (1.16, .1565, .133, .1405), (1.21, .1630, .1405, .1460), (1.26, .1595, .1450, .1490), (1.30, .1485, .1460, .1525),
        (1.34, .1310, .1435, .1440), (1.38, .1090, .1370, .1320), (1.42, .086, .124, .112), (1.46, .07, .10, .09)]


def trunk(kit):
    return cut(kit, LINE, 2.05)


def bare(kit, bone):
    key = bone + ' bare'
    if key not in kit.limb:
        L = kit.limb[key] = Limb(kit.body, bone, [bone[0] + 'Clavicle'] if bone.endswith('UpperArm') else [], under=('skin',))
        if bone.endswith('Forearm'):
            L.hold(HAND_STUB, .135 * kit.k, .30 * kit.k)
    return kit.limb[key]


def sleeve(kit, bone, **more):
    return Sleeve(bare(kit, bone), **more)
