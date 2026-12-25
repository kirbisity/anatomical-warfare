# The menu's battle and ground cards from the pictures the game took of itself (cards.txt, run by: "Anatomical Warfare.exe" -mute -hacsProof OUT -hacsWalk posters -hacsShots cards.txt -hacsShotsOut DIR).
#   python cards.py sheet DIR OUT.jpg        every candidate, with its name
#   python cards.py make DIR picks.txt       picks.txt: a line a card, "agincourt 2"; writes GameAssets/battles and the manifest's hashes
import glob, hashlib, json, os, sys
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'Hacs', 'GameAssets'))


def sheet(folder, out, columns=8, w=320, h=180):
    names = sorted(glob.glob(os.path.join(folder, '*.png')), key=lambda p: (os.path.basename(p).startswith('map-'), p))
    page = Image.new('RGB', (columns * w, -(-len(names) // columns) * (h + 16)), (16, 16, 18))
    pen = ImageDraw.Draw(page)
    for n, path in enumerate(names):
        x, y = n % columns * w, n // columns * (h + 16)
        page.paste(Image.open(path).convert('RGB').resize((w - 2, h - 2), Image.LANCZOS), (x, y))
        pen.text((x + 4, y + h), os.path.basename(path)[:-4], fill=(230, 230, 230))
    page.save(out, quality=88)
    print(len(names), 'pictures', page.size)


def make(folder, picks):
    manifest_path = os.path.join(ASSETS, 'manifest.json')
    text = open(manifest_path, encoding='utf-8').read()
    for line in open(picks, encoding='utf-8'):
        part = line.split()
        if len(part) != 2:
            continue
        name, which = part
        target = os.path.join(ASSETS, 'battles', name + '.png')
        size = (320, 180) if name.startswith('map-') else (480, 270)
        old = hashlib.sha256(open(target, 'rb').read()).hexdigest() if os.path.exists(target) else None
        Image.open(os.path.join(folder, name + '-' + which + '.png')).convert('RGB').resize(size, Image.LANCZOS).save(target, optimize=True)
        new = hashlib.sha256(open(target, 'rb').read()).hexdigest()
        if old and old in text:
            text = text.replace(old, new)
        else:
            print(name, 'is not in the manifest: a new card needs its entry and the catalog built again in the editor')
    open(manifest_path, 'w', encoding='utf-8', newline='\n').write(text)


if __name__ == '__main__':
    {'sheet': sheet, 'make': make}[sys.argv[1]](*sys.argv[2:4])
