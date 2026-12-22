# sheet.py OUT.jpg [-w WIDTH] LABEL=IMAGE ...: the images side by side at WIDTH each (default 960, 16:9; a reference of another shape centre-cropped to it),
# labelled, and each one's sky (rows 13-23% of the height), middle distance (32-46%) and near ground (60-89%) median sRGB, luma and saturation printed
# (the same bands the walk's comparisons have used). The live tuner's look (unity/Docs~/lead/live-tune.md).
import sys
import numpy as np
from PIL import Image, ImageDraw

args = sys.argv[1:]
out = args.pop(0)
w = 960
if args and args[0] == '-w':
    w = int(args[1]); args = args[2:]
h = w * 9 // 16
pairs = [a.split('=', 1) for a in args]
sheet = Image.new('RGB', (w * len(pairs), h + 18), (16, 16, 16))
draw = ImageDraw.Draw(sheet)
L = lambda c: 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]
S = lambda c: (max(c) - min(c)) / max(max(c), 1e-3)
f = lambda c: f"{c[0]:3.0f},{c[1]:3.0f},{c[2]:3.0f} L{L(c):3.0f} S{S(c):.2f}"
for i, (label, path) in enumerate(pairs):
    im = Image.open(path).convert('RGB')
    if abs(im.width / im.height - 16 / 9) > 0.02:
        tw = max(round(im.width * h / im.height), w)
        im = im.resize((tw, max(h, round(im.height * tw / im.width))))
        x0, y0 = (im.width - w) // 2, (im.height - h) // 2
        im = im.crop((x0, y0, x0 + w, y0 + h))
    else:
        im = im.resize((w, h))
    sheet.paste(im, (i * w, 18))
    draw.text((i * w + 6, 3), label, fill=(255, 255, 0))
    a = np.asarray(im.resize((1280, 720))).astype(np.float32)
    reg = lambda y0, y1: np.median(a[y0:y1, 220:1060].reshape(-1, 3), 0)
    print(f"{label[:22]:<22} sky {f(reg(95, 165))} | mid {f(reg(230, 330))} | ground {f(reg(430, 640))}")
sheet.save(out, quality=90)
