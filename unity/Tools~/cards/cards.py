# The menu's battle and ground cards from the pictures the game took of itself (cards.txt, run by: "Anatomical Warfare.exe" -mute -hacsProof OUT -hacsWalk posters -hacsShots cards.txt -hacsShotsOut DIR).
#   python cards.py sheet DIR OUT.jpg        every candidate, with its name
#   python cards.py make DIR picks.txt       picks.txt: a line a card, "agincourt 2"; writes GameAssets/battles and the manifest's hashes
#   python cards.py hashes KEY...            the manifest's hashes alone, for other sheets the game drew: portraits/card portraits/small portraits/index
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


def hashes(keys):
    """The manifest's entries of pictures and texts the game made itself, as the files now are (GameAssetsTests: size, sha256, pixels; a text's over LF line endings)."""
    path = os.path.join(ASSETS, 'manifest.json')
    manifest = json.load(open(path, encoding='utf-8'))
    at = {entry['key']: entry for entry in manifest['assets']}
    for key in keys:
        entry = at.get(key)
        if entry is None:
            print(key, 'is not in the manifest: a new card needs its entry, its .meta and its line in Resources/HacsGameAssetsCatalog.asset')
            continue
        target = os.path.join(ASSETS, '..', '..', '..', entry['target'])
        data = open(target, 'rb').read()
        if entry['kind'] == 'text':
            data = data.replace(b'\r\n', b'\n')
        entry['targetSha256'], entry['bytes'] = hashlib.sha256(data).hexdigest(), len(data)
        if entry.get('sourceFormat') == 'webp':
            picture = Image.open(target).convert('RGBA')
            entry['width'], entry['height'] = picture.size
            entry['pixelsSha256'] = hashlib.sha256(picture.tobytes()).hexdigest()
    open(path, 'w', encoding='utf-8', newline='\n').write(json.dumps(manifest, indent=1, ensure_ascii=False) + '\n')


def make(folder, picks):
    done = []
    for line in open(picks, encoding='utf-8'):
        part = line.split()
        if len(part) != 2:
            continue
        name, which = part
        size = (320, 180) if name.startswith('map-') else (480, 270)
        Image.open(os.path.join(folder, name + '-' + which + '.png')).convert('RGB').resize(size, Image.LANCZOS).save(os.path.join(ASSETS, 'battles', name + '.png'), optimize=True)
        done.append('battles/' + name)
    hashes(done)


if __name__ == '__main__':
    if sys.argv[1] == 'hashes':
        hashes(sys.argv[2:])
    else:
        {'sheet': sheet, 'make': make}[sys.argv[1]](*sys.argv[2:4])
