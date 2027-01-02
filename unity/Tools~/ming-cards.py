"""The remade men's pictures (the Ming and the Qing first, then the Europeans and the samurai) in the portrait sheets, from the player's own drawing (12-23: the sheets were baked through the web page, whose Ming dress is the old one).

python ming-cards.py STILLS [--sheet OUT.jpg] [--write] [--light 0.8] [--skip NAME,NAME] [--colour 0.9] [--blue 0.5] [--pick NAME=3,NAME=2] [--only NAME,NAME]
STILLS: the folder of a player run with -hacsWalk cards at 2560x1440 (card-NAME-plain.png). Without --write nothing in the project changes; --sheet draws old beside new.
A rank of an army has only a small cell: it takes the picture of the roster man or set in the same dress (RANKS).
"""
import json, re, sys, os
import numpy as np
from PIL import Image, ImageDraw
from PIL.PngImagePlugin import PngInfo
HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Hacs', 'GameAssets', 'portraits')
stills = sys.argv[1]
MEN = ['mingThreeEyed', 'mingGuandao', 'mingEliteGun', 'mingEliteInfantry', 'mingDangpa', 'mingEliteSpear', 'mingGun', 'mingBrigSpear', 'mingShield', 'mingSpear', 'mingDao', 'mingCrossbow',
       'bannerGuandao', 'bannerSpear', 'bannerArcher', 'bayara', 'greenStandard',
       'odachi', 'nanban', 'hidalgo', 'joan', 'templar', 'doppelsoeldner', 'rodelero', 'arquebusier', 'oyoroi', 'naginata', 'archer', 'tametomo', 'kanabo', 'sohei']
SETS = ['mingGarrison/own', 'mingBrigandine/bell', 'mingBrigandine/tube', 'mingEliteInfantry/own', 'mingElite/brigandine', 'mingIronLamellar/own', 'bannerArmour/own', 'bayara/open',
        'knight/coveredBreast', 'knight/openBascinet', 'footman/mail1200', 'footman/jackPuffed', 'footman/jackMail', 'ashigaru/jingasa', 'ashigaru/headband',
        'conquistadorPlate/cabasset', 'wokouArmoured/do', 'wokouArmoured/sode', 'wokouArmoured/jingasa']
RANKS = {'rank:ming/elite': 'mingGuandao', 'rank:ming/brigandine': 'mingBrigSpear', 'rank:ming/garrison': 'mingSpear', 'rank:ming/eliteInfantry': 'mingEliteInfantry',
         'rank:ming/horse': 'set-mingIronLamellar-own', 'rank:qi/eliteInfantry': 'mingEliteInfantry', 'rank:qi/elite': 'mingGuandao', 'rank:ming1449/garrison': 'mingSpear',
         'rank:ming1449/brigandine': 'mingBrigSpear', 'rank:ming1449/elite': 'mingGuandao', 'rank:ming1449/horse': 'set-mingIronLamellar-own',
         # (the mounted Bayara's small picture, rank:banners/bayara, stays as it was: the walk pictures men on foot)
         'rank:banners/banner': 'bannerSpear', 'rank:banners/bayaraFoot': 'rank-bayaraFoot',
         # (the horsemen on foot, as the Ming horse is: the walk pictures no horses)
         'rank:spanish/hidalgo': 'hidalgo', 'rank:spanish/rodelero': 'rodelero', 'rank:spanish/arquebusier': 'arquebusier', 'rank:spanish/horse': 'set-conquistadorPlate-cabasset',
         'rank:gonzalo/arquebusier': 'arquebusier', 'rank:gonzalo/pike': 'rank-landsknechtPike', 'rank:gonzalo/rodelero': 'rodelero',
         'rank:imperial1525/pike': 'rank-landsknechtPike', 'rank:imperial1525/doppelsoeldner': 'doppelsoeldner', 'rank:imperial1525/arquebusier': 'arquebusier',
         'rank:imperial1525/horse': 'set-conquistadorPlate-cabasset', 'rank:malta1565/spanish': 'arquebusier',
         'rank:crusaders1187/brother': 'templar', 'rank:crusaders1187/sergeant': 'rank-templarSergeant',
         'rank:raiders/samurai': 'rank-raiderSamurai', 'rank:raiders/japanese': 'set-wokouArmoured-do'}

# a set worn just so by a man already taken
SAME = {'set:greenStandard/brigandine': 'greenStandard', 'set:joan/own': 'joan', 'set:templar/own': 'templar', 'set:landsknecht/own': 'doppelsoeldner', 'set:sohei/own': 'sohei',
        'set:oyoroi/own': 'tametomo', 'set:conquistadorPlate/morion': 'hidalgo', 'set:conquistadorQuilted/morion': 'rodelero', 'set:conquistadorQuilted/cabasset': 'arquebusier'}
# sets of the table that no man of the roster wears and the menu does not show
# (and one still without a large picture: the rodelero's own set)
UNLISTED = ['set:mingElite/lamellar', 'set:footman/rodelero']

# the field's low sun burns a man alone against the dark: his light brought down (linear), and the ground behind him the sheets' own
LIGHT, GROUND = float(sys.argv[sys.argv.index('--light') + 1]) if '--light' in sys.argv else 0.8, np.array([26, 31, 44]) / 255
COLOUR = float(sys.argv[sys.argv.index('--colour') + 1]) if '--colour' in sys.argv else 1.0   # (less than 1: paler dyes)
# (stills of a build with ming-line's 13381f5a8, whose cloth allows for the grading itself: --blue 1, or every blue coat is greyed twice)
BLUE = float(sys.argv[sys.argv.index('--blue') + 1]) if '--blue' in sys.argv else 0.5

def toned(im):
    c = np.asarray(im).astype(float) / 255
    behind = np.median(np.concatenate([c[:, 900:940], c[:, 1620:1660]]).reshape(-1, 3), axis=0)   # (either side of him, inside the picture's edges)
    man = np.clip((np.abs(c - behind).max(axis=2, keepdims=True) - 0.018) / 0.03, 0, 1)
    low = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4) * LIGHT
    grey = (low * [0.2126, 0.7152, 0.0722]).sum(axis=2, keepdims=True)
    # (the picture's grading, on a man alone against the dark, turns indigo and navy to royal blue: the blues brought back to the cloth's own)
    blue = np.clip((low[:, :, 2:] - 1.15 * low[:, :, :2].max(axis=2, keepdims=True)) / (0.35 * low[:, :, 2:] + 1e-6), 0, 1)
    low = np.clip(grey + (low - grey) * COLOUR * (1 - (1 - BLUE) * blue), 0, 1)
    c = np.where(low <= 0.0031308, low * 12.92, 1.055 * np.maximum(low, 1e-9) ** (1 / 2.4) - 0.055)
    return Image.fromarray((np.clip(c * man + GROUND * (1 - man), 0, 1) * 255).round().astype('uint8'))

# (the walk takes four of each man: which one, 1 where none is named)
picks = dict(p.split('=') for p in sys.argv[sys.argv.index('--pick') + 1].split(',')) if '--pick' in sys.argv else {}

def picture(name):
    n = picks.get(name, '1')
    im = toned(Image.open(os.path.join(stills, f"card-{name}-plain{'' if n == '1' else n}.png")).convert('RGB'))
    w, h = im.size
    # (the grass at his feet left out)
    top, foot = round(h * 0.02), round(h * 0.86)
    cw = round((foot - top) * 300 / 380)
    return im.crop(((w - cw) // 2, top, (w - cw) // 2 + cw, foot))

index = json.load(open(os.path.join(HERE, 'index.json'), encoding='utf8'))
sets = json.load(open(os.path.join(HERE, 'sets.json'), encoding='utf8'))
jobs = [(m, m) for m in MEN] + [('set:' + s, 'set-' + s.replace('/', '-')) for s in SETS] + list(RANKS.items()) + list(SAME.items())
sheets = {n: (Image.open(os.path.join(HERE, n + '.png')), i) for n, i in (('small', index['small']), ('card', index['card']), ('sets', sets))}
# (a set the sheets have no cell for yet is given the next free one of both, and stands for itself from then on)
added = []
for key, name in jobs:
    if not key.startswith('set:'): continue
    for i in (index['small'], sets):
        if key in i['keys']: continue
        if len(i['keys']) >= i['columns'] * (i['height'] // i['h']):  # (full: one more row at its foot)
            i['height'] += i['h']
            for n, (im, of) in list(sheets.items()):
                if of is i:
                    wide = Image.new(im.mode, (im.width, i['height']))
                    wide.paste(im, (0, 0))
                    sheets[n] = (wide, of)
        i['keys'].append(key)
        added.append((key, i is sets))
    index['standIns'].pop(key, None)
# (every set the menu lists shows itself in its pop-up at the large size: by its own cell, or the set's it is shown by)
listed = json.load(open(os.path.join(HERE, '..', '..', '..', 'StreamingAssets', 'Content', 'tables', 'outfitsets.json'), encoding='utf8'))['tables']['OUTFIT_SETS']
lacking = [k for k in (f"set:{kind}/{one['key']}" for kind, ones in listed.items() for one in ones) if index['standIns'].get(k, k) not in sets['keys'] and k not in UNLISTED]
if lacking: sys.exit('no large picture for the sets ' + ', '.join(lacking) + ': add them to SETS here and to the cards\' walk (PlayerProof.Men.cs MingCards), or to SAME')
pairs = []
skip = sys.argv[sys.argv.index('--skip') + 1].split(',') if '--skip' in sys.argv else []   # (men whose old picture stays)
only = sys.argv[sys.argv.index('--only') + 1].split(',') if '--only' in sys.argv else []
for key, name in jobs:
    if name in skip or only and name not in only: continue
    new = picture(name)
    for n, (sheet, i) in sheets.items():
        if key not in i['keys']: continue
        at = i['keys'].index(key)
        x, y = at % i['columns'] * i['w'], at // i['columns'] * i['h']
        cell = new.resize((i['w'], i['h']), Image.LANCZOS)
        if n != 'small': pairs.append((key, sheet.crop((x, y, x + i['w'], y + i['h'])).convert('RGB'), cell))
        sheet.paste(cell.convert(sheet.mode), (x, y))
if '--sheet' in sys.argv:
    cols = 6
    out = Image.new('RGB', (cols * 310, -(-len(pairs) // cols) * 410), (12, 11, 9))
    d = ImageDraw.Draw(out)
    for n, (key, old, new) in enumerate(pairs):
        x, y = n % cols * 310, n // cols * 410
        d.text((x + 4, y + 2), key + '   (old, new)', fill=(236, 229, 211))
        out.paste(old.resize((152, 193)), (x, y + 18)); out.paste(new.resize((300, 380)).resize((152, 193)), (x + 154, y + 18)); out.paste(new.resize((152, 193)), (x + 78, y + 213))
    out.save(sys.argv[sys.argv.index('--sheet') + 1], quality=90)
if '--write' in sys.argv:
    for n, (sheet, i) in sheets.items():
        note = PngInfo()                  # (what the sheet says of itself, `hands`: without it portraits-true-hands.py would turn every man over again)
        for k, v in sheet.info.items():
            if isinstance(v, str): note.add_text(k, v)
        sheet.save(os.path.join(HERE, n + '.png'), optimize=True, pnginfo=note)
if '--write' in sys.argv and added:
    path = os.path.join(HERE, 'index.json')
    text = open(path, encoding='utf8', newline='').read()
    for key, large in added:
        if not large:
            end = text.index(']', text.index('"keys"'))   # (the small sheet's keys, the first of the file)
            text = text[:end].rstrip() + ',\n   "' + key + '"\n  ' + text[end:]
        text = re.sub(r'\n?[ ]*"' + re.escape(key) + r'": "(?:set:)?[A-Za-z/]+",?(?=[^{}]*\}\s*\}\s*$)', '', text)
    text = re.sub(r',(\s*\})', r'\1', text)
    assert json.loads(text)['small']['keys'] == index['small']['keys'] and json.loads(text)['standIns'] == index['standIns']
    open(path, 'w', encoding='utf8', newline='').write(text)
    open(os.path.join(HERE, 'sets.json'), 'w', encoding='utf8', newline='').write(json.dumps(sets, separators=(',', ':'), ensure_ascii=False))
print(len(pairs), 'large cells,', len(jobs), 'men', 'written' if '--write' in sys.argv else 'not written')
