"""The stories' recordings brought to one level by their kind (owner, 12-25: beds low, steps and doors in the middle, shouts and iron high; none may jump out).

   python unity/Tools~/audio/story-levels.py            measures every story recording and prints what is out of its place (exit 1 if any is)
   python unity/Tools~/audio/story-levels.py --set      and brings each to its kind's level; then run story-sounds.mjs (their takes, manifest, catalog)

A file is not encoded again: the MP3's own gain is turned (global_gain of every granule, steps of 1.505 dB), so nothing is lost by it.
Loudness: K-weighted (ITU-R BS.1770), the loudest 50 ms of a short sound or 400 ms of a long one. Needs ffmpeg, numpy, scipy."""
import json, os, re, subprocess, sys
import numpy as np
from scipy.signal import lfilter
HERE = os.path.dirname(os.path.abspath(__file__)); UNITY = os.path.join(HERE, "..", "..")
FILES, WEB = os.path.join(UNITY, "Assets", "Hacs", "GameAssets", "samples"), os.path.join(UNITY, "..", "src", "audio", "samples")
RATE, STEP, NEAR, TOP = 48000, 20 * np.log10(2) / 4, 2.0, -1.0
# set -> (the window it is judged by, ms; the level it stands at, LUFS-like). Low, middle, high.
KIND = {
    "loop-torch": (400, -24), "loop-ruinwind": (400, -22), "loop-ruinhowl": (400, -22), "loop-woodcreak": (400, -21),
    "embers": (50, -29), "snowfall": (50, -26), "pen": (400, -24), "mat": (50, -21),
    "breath-fear-male": (400, -22), "breath-fear-female": (400, -22), "breath-hold-male": (400, -22), "breath-hold-female": (400, -22), "breath-mask": (400, -21), "snore": (400, -21), "psalm": (400, -21),
    "step-snow-creep": (50, -22), "step-snow-walk": (50, -19), "step-snow-run": (50, -17.5), "step-snow-heavy": (50, -17.5), "floor-creak": (50, -19), "wings": (50, -18),
    "straw-stab": (50, -16), "door-paper": (50, -16), "shutter": (50, -16), "beam": (50, -20), "torch-swing": (50, -16), "slab": (50, -15),
    "gasp-male": (400, -18), "gasp-female": (400, -18), "cough": (400, -19), "dog": (50, -14), "raven": (50, -13), "raven-rise": (50, -14), "crow": (50, -13), "gull": (50, -13), "ice": (50, -13),
    "talk-ja": (400, -21), "talk-scots": (400, -21), "shout-ja": (400, -13), "shout-scots": (400, -13), "horn-scrape": (50, -15),
    "door-break": (50, -10), "hammer": (50, -11.5), "churchbell": (50, -10),
}
db = lambda v: 20 * np.log10(max(float(v), 1e-9))
def decoded(path): return np.frombuffer(subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-af", "pan=mono|c0=c0", "-ar", str(RATE), "-f", "f32le", "pipe:1"], capture_output=True, check=True).stdout, np.float32).astype(float)
def loudest(x, ms):
    k = lfilter([1.53512485958697, -2.69169618940638, 1.19839281085285], [1, -1.69065929318241, 0.73248077421585], x)
    k = lfilter([1, -2, 1], [1, -1.99004745483398, 0.99007225036621], k)
    n = min(len(k), RATE * ms // 1000); c = np.cumsum(np.r_[0, k * k])
    return db(np.sqrt((c[n:] - c[:-n]).max() / n)) - 0.691
def turned(data, steps):
    """The MP3 with every granule's gain moved by so many steps (MPEG-1 layer III, one channel, no CRC)."""
    out, at = bytearray(data), 0
    rates, kbps = [44100, 48000, 32000], [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320]
    while at + 4 <= len(out):
        if out[at] != 0xFF or out[at + 1] != 0xFB or out[at + 3] >> 6 != 3: raise ValueError("not one channel of MPEG-1 layer III without a CRC, at %d" % at)
        size = 144000 * kbps[out[at + 2] >> 4] // rates[(out[at + 2] >> 2) & 3] + ((out[at + 2] >> 1) & 1)
        if b"Info" not in out[at:at + 48] and b"Xing" not in out[at:at + 48]:
            side = int.from_bytes(out[at + 4:at + 21], "big")
            for granule in (0, 1):
                shift = 136 - (18 + granule * 59 + 21 + 8); had = (side >> shift) & 255
                if had: side += (max(1, min(255, had + steps)) - had) << shift
            out[at + 4:at + 21] = side.to_bytes(17, "big")
        at += size
    return bytes(out)
def seam(x, seconds, lead):
    """How a loop meets itself: the step at the seam over the loop's own usual step, and the level's change across it over the greatest but one in twenty of the loop's own from one 50 ms to the next."""
    a, b = int(lead * RATE), int((lead + seconds) * RATE); n = RATE // 20
    levels = [db(np.sqrt((x[i:i + n] ** 2).mean())) for i in range(a, b - n, n)]; own = np.percentile(np.abs(np.diff(levels)), 95)
    return abs(x[b] - x[a]) / (np.abs(np.diff(x[a:b])).mean() + 1e-12), abs(levels[-1] - levels[0]) / own
bank = open(os.path.join(UNITY, "Assets", "Hacs", "Viewer", "Audio", "Core", "SampleBank.cs"), encoding="utf-8").read()
loops = {f: (float(s), float(l)) for f, s, l in re.findall(r'\("\w+", "(loop-[\w-]+)", ([\d.]+), ([\d.]+)\)', bank)}
web, wrong = set(os.listdir(WEB)), 0
for name in sorted(f[:-4] for f in os.listdir(FILES) if f.endswith(".mp3") and f not in web):
    path, kind = os.path.join(FILES, name + ".mp3"), re.sub(r"-\d+$", "", name)
    x = decoded(path); ms, want = KIND[kind]
    have, peak = loudest(x, ms), db(np.abs(x).max())
    move = int(round(min(want - have, TOP - peak) / STEP - (0.499 if TOP - peak < want - have else 0)))
    if "--set" in sys.argv and move != 0:
        with open(path, "rb") as f: data = f.read()
        with open(path, "wb") as f: f.write(turned(data, move))
        x = decoded(path); have, peak = loudest(x, ms), db(np.abs(x).max())
    loud = np.nonzero(np.abs(x) > np.abs(x).max() * 0.01)[0]
    faults = []
    if abs(have - want) > NEAR: faults.append("%.1f dB from its kind" % (have - want))
    if peak > TOP + 0.8: faults.append("a peak of %.1f dB" % peak)
    if kind in loops or name in loops:
        jump, change = seam(x, *loops[name])
        if jump > 6 or change > 1.5: faults.append("a seam: a step of %.1f usual ones, a change of %.1f of its own" % (jump, change))
    else:
        if loud[0] > (0.25 if ms > 50 else 0.05) * RATE and kind not in ("embers", "snowfall"): faults.append("%.2f s before it begins" % (loud[0] / RATE))
        if np.abs(x[:48]).max() > 0.2 * np.abs(x).max() or np.abs(x[-48:]).max() > 0.02 * np.abs(x).max(): faults.append("a click at its start or end")
    wrong += bool(faults)
    if faults or "--all" in sys.argv: print("%-22s %5.1f (%5.1f)  peak %5.1f  moved %+d  %s" % (name, have, want, peak, move, "; ".join(faults)))
print(wrong, "out of place")
sys.exit(1 if wrong else 0)
