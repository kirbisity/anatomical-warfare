"""A kit in the making: the body it is built on, its level of detail, and the bones its pieces ask for beyond the rig's."""
from core import B
from hang import Mix
from shapes import Limb, TrunkShell

HAND_STUB = .034                 # the game's own wrist and the end of its forearm, drawn with the hand (m)
LEVELS = ('near', 'crowd', 'far')


class Kit:
    def __init__(self, body, level='near', hull=.8, boxy=.9):
        self.body, self.level = body, level
        self.near, self.crowd, self.far = (level == l for l in LEVELS)
        self.k = body.H / 1.742                       # his size against the man the pieces' measures are given for
        self.trunk = TrunkShell(body, .80 * self.k, breast=1.2 * self.k, hull=hull, boxy=boxy)
        self.limb = {}
        self.own = []
        self.chains = {}                              # what a piece leaves for the next to hang on
        self.bones = 17

    def of(self, bone):
        if bone not in self.limb:
            near = [bone[0] + 'Clavicle'] if bone.endswith('UpperArm') else []
            L = self.limb[bone] = Limb(self.body, bone, near)
            if bone.endswith('Forearm'):
                # (the game's hand brings its own wrist, which runs back up the forearm on the bone's line: handform.js HAND_WRIST)
                L.hold(HAND_STUB, .135 * self.k, .30 * self.k)
        return self.limb[bone]

    def bone(self, b):
        """Takes one of the kit's own bones in: they follow the rig's 17 in the order they are asked for."""
        b.index = self.bones
        self.bones += 1
        self.own.append(b)
        return b

    def mix(self, a, b, share):
        """The bone that takes a share of the turn between a and b (made once); the ends are the rig's own."""
        if share <= 0 or share >= 1:
            return B[a if share <= 0 else b]
        name = '%s-%s.%02d' % (a, b, round(share * 100))
        have = [x for x in self.own if x.name == name]
        return (have[0] if have else self.bone(Mix(name, a, b, share))).index

    def hinges(self, name):
        return [b for b in self.own if b.name.startswith(name + '.')]

    def pick(self, near, crowd, far):
        return near if self.near else crowd if self.crowd else far
