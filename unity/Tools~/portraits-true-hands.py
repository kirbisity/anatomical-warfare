# The portrait sheets as the page draws them hold every man's mirror image (his sword in his left hand). Turn each cell over, so the men of the menu hold their arms as the men of the game do.
# Once after each redrawing of the sheets by the page (tools/portraits.mjs); a mark in the picture's own text keeps it from being done twice.
#   python unity/Tools~/portraits-true-hands.py
import json, os
from PIL import Image, ImageOps
from PIL.PngImagePlugin import PngInfo

here = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Hacs', 'GameAssets', 'portraits')
index = json.load(open(os.path.join(here, 'index.json'), encoding='utf-8'))
sets = json.load(open(os.path.join(here, 'sets.json'), encoding='utf-8'))
# (bare hands and a jacket that closes left over right in the page's own picture: these are left as they were)
LEFT = {'taekwondo', 'judo', 'set:dobok/own', 'set:judogi/own'}
keys = {'small.png': index['small'].get('keys', []), 'card.png': index['card'].get('keys', []), 'sets.png': sets.get('keys', [])}
cells = {'small.png': (index['small']['w'], index['small']['h']), 'card.png': (index['card']['w'], index['card']['h'])}
s = sets.get('card') or sets.get('sets') or sets
cells['sets.png'] = (s['w'], s['h'])
for name, (w, h) in cells.items():
    path = os.path.join(here, name)
    sheet = Image.open(path)
    if sheet.info.get('hands') == 'true':
        print(name, 'is turned already')
        continue
    sheet.load()
    out = sheet.copy()
    for y in range(0, sheet.height, h):
        for x in range(0, sheet.width, w):
            n = y // h * (sheet.width // w) + x // w
            if n < len(keys[name]) and keys[name][n] in LEFT:
                continue
            box = (x, y, min(x + w, sheet.width), min(y + h, sheet.height))
            out.paste(ImageOps.mirror(sheet.crop(box)), box[:2])
    note = PngInfo()
    note.add_text('hands', 'true')
    out.save(path, optimize=True, pnginfo=note)
    print(name, sheet.size, 'cells', w, h)
