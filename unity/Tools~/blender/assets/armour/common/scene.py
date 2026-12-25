"""Hands meshes to Blender's worker (blender.sh) through an npz, and lays pictures side by side."""
import json
import os
import subprocess
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/')
SH = HERE + '/../../../blender.sh'
BASH = r'C:\Program Files\Git\bin\bash.exe'


def free_gb():
    r = subprocess.run(['powershell', '-NoProfile', '-Command', '(Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1MB'], capture_output=True, text=True)
    return float(r.stdout.strip().replace(',', '.'))


def unity_runs():
    r = subprocess.run(['tasklist'], capture_output=True, text=True, errors='replace').stdout.lower()
    return any(n in r for n in ('unity.exe', 'il2cpp', 'anatomical', 'bee_backend'))      # (the game itself too: its timings)


def blender(*args):
    r = subprocess.run([BASH, SH, *args], capture_output=True, text=True, env={**os.environ, 'BLENDER_TIMEOUT': '900'})
    if r.returncode:
        raise RuntimeError((r.stdout + r.stderr).replace('\\n', '\n')[-3000:])
    return r.stdout


def save(meshes, path):
    d = {}
    for n, m in meshes.items():
        d['s_' + n], d['b_' + n] = m.sway.astype(np.float32), m.side == 2
        if getattr(m, 'vn', None) is not None:              # (normals of its own: kitfile.corners)
            d['n_' + n] = m.vn.astype(np.float32)
        d['v_' + n], d['f_' + n], d['z_' + n], d['u_' + n] = m.v.astype(np.float32), m.f.astype(np.int32), m.zone.astype(str), m.uv.astype(np.float32)
    np.savez(path, **d)


def shoot(meshes, out, views, least=7.0, keep=False, **more):
    """Draws the meshes from `views` [(name, azimuth, elevation)] into `out`. Refuses under `least` GB free, and
    stops the worker after (`keep`: leaves it for the next picture)."""
    gb = free_gb()
    up = os.path.exists(HERE + '/../../../../../Live/blender/pid')
    if unity_runs() or gb < (least - 1.5 if up else least):
        if up:
            blender('stop')
        raise RuntimeError('Unity is running, or only %.1f GB free' % gb)
    os.makedirs(out, exist_ok=True)
    npz = out + '/_scene.npz'
    save(meshes, npz)
    blender('start')
    blender('send', 'run', json.dumps({'file': HERE + '/blend.py', 'params': {'npz': npz, 'out': out, 'views': views, **more}}))
    if not keep:
        blender('stop')
    return [out + '/' + v[0] + '.png' for v in views]


def sheet(path, pictures, cols, height=1440, titles=None, gap=12, bg=(24, 26, 28)):
    """Pictures at one height in rows, each with its title."""
    from PIL import Image, ImageDraw, ImageFont
    ims = []
    for p in pictures:
        im = p if isinstance(p, Image.Image) else Image.open(p).convert('RGB')
        ims.append(im.resize((round(im.width * height / im.height), height), 3))
    band = 44 if titles else 0
    rows = [ims[i:i + cols] for i in range(0, len(ims), cols)]
    w = max(sum(i.width + gap for i in r) - gap for r in rows)
    s = Image.new('RGB', (w, len(rows) * (height + band + gap) - gap), bg)
    d = ImageDraw.Draw(s)
    font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 28)
    k = 0
    for r, row in enumerate(rows):
        x = 0
        for im in row:
            y = r * (height + band + gap)
            if titles:
                d.text((x + 10, y + 3), titles[k], fill=(225, 225, 220), font=font)
            s.paste(im, (x, y + band))
            x += im.width + gap
            k += 1
    s.save(path)
    return path
