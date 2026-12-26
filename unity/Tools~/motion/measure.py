"""How men stand, walk, run and strike, from MotionBench's dumps (unity/Assets/Hacs/Sim/Tests/Bench/MotionBench.cs).
   python measure.py FOLDER [FOLDER2]   -> a table for each folder (before, after), by situation."""
import sys, os, csv, glob, math
import numpy as np

P = dict(head=0, neck=1, lsh=2, rsh=3, lel=4, rel=5, lha=6, rha=7, pel=8, lhip=9, rhip=10, lkn=11, rkn=12, lft=13, rft=14)

FELL = {}

def load(path):
    rows = []
    with open(path) as f:
        head = f.readline().strip().split(',')
        nx = len(head) - 1
        for line in f:
            if line.startswith('#fell'):
                c = line.strip().split(','); FELL[c[1]] = FELL.get(c[1], 0) + int(c[2])
            if line.startswith('#'): continue
            c = line.rstrip('\n').split(',')
            rows.append(c)
    return head, rows

def men_of(path):
    head, rows = load(path)
    ix = {k: i for i, k in enumerate(head)}
    by = {}
    for c in rows:
        by.setdefault(int(c[ix['id']]), []).append(c)
    out = []
    for mid, rs in by.items():
        g = lambda k: np.array([float(r[ix[k]]) if r[ix[k]] != '' else np.nan for r in rs])
        s = lambda k: [r[ix[k]] for r in rs]
        X = np.array([[float(v) for v in r[ix['x']:ix['x'] + 45]] for r in rs]).reshape(-1, 15, 3)
        m = dict(id=mid, name=rs[0][ix['name']], corner=rs[0][ix['corner']], t=g('t'), state=s('state'), detail=s('detail'), punch=s('punch'), punchT=g('punchT'),
                 defence=g('defence'), walking=g('walking'), running=g('running'), runPose=g('runPose'), rest=g('rest'), atEase=g('atEase'), mount=g('mount'), crawl=g('crawl'),
                 clinch=g('clinch'), H=g('H'), mass=g('mass'), stamina=g('stamina'), foe=g('foe'), yaw=g('yaw'), vx=g('vx'), vz=g('vz'), floor=g('floor'), downL=g('downL'), downR=g('downR'),
                 slipL=g('slipL'), slipR=g('slipR'), falls=g('falls'), X=X, file=os.path.basename(path))
        out.append(derive(m))
    return out

def derive(m):
    X, H = m['X'], m['H']
    fx, fz = np.cos(m['yaw']), -np.sin(m['yaw'])           # his facing on the floor (x, z)
    lx, lz = -fz, fx                                        # across it
    d = X[:, P['lft']] - X[:, P['rft']]
    m['width'] = np.abs(d[:, 0] * lx + d[:, 2] * lz) / H
    m['split'] = np.abs(d[:, 0] * fx + d[:, 2] * fz) / H
    m['hip'] = (X[:, P['pel'], 1] - m['floor']) / H
    m['headH'] = (X[:, P['head'], 1] - m['floor']) / H
    m['speed'] = np.hypot(m['vx'], m['vz'])
    tr = X[:, P['neck']] - X[:, P['pel']]
    sp = np.maximum(m['speed'], 1e-6)
    use_v = m['speed'] > 0.5
    ax = np.where(use_v, m['vx'] / sp, fx); az = np.where(use_v, m['vz'] / sp, fz)
    m['lean'] = np.degrees(np.arctan2(tr[:, 0] * ax + tr[:, 2] * az, tr[:, 1]))
    sh = X[:, P['lsh']] - X[:, P['rsh']]; hp = X[:, P['lhip']] - X[:, P['rhip']]
    m['shYaw'] = np.arctan2(sh[:, 2], sh[:, 0]); m['hipYaw'] = np.arctan2(hp[:, 2], hp[:, 0])
    for side, hand, shoulder in (('L', 'lha', 'lsh'), ('R', 'rha', 'rsh')):
        a = X[:, P[hand]] - X[:, P[shoulder]]
        m['hand' + side] = (a[:, 0] * fx + a[:, 2] * fz) / H   # fore and aft of his shoulder
        m['handY' + side] = (X[:, P[hand], 1] - m['floor']) / H
    kn = lambda hip, knee, foot: np.degrees(np.arccos(np.clip(np.sum((X[:, P[hip]] - X[:, P[knee]]) * (X[:, P[foot]] - X[:, P[knee]]), axis=1) /
        (np.linalg.norm(X[:, P[hip]] - X[:, P[knee]], axis=1) * np.linalg.norm(X[:, P[foot]] - X[:, P[knee]], axis=1) + 1e-9), -1, 1)))
    m['knee'] = (kn('lhip', 'lkn', 'lft') + kn('rhip', 'rkn', 'rft')) / 2
    up = np.array([s == 'up' for s in m['state']]); full = np.array([d in ('', 'full', 'undefined', 'near') or d is None for d in m['detail']])
    m['up'] = up & (m['mount'] == 0) & (m['crawl'] == 0) & (m['clinch'] == 0)
    m['striking'] = np.array([p != '' for p in m['punch']])
    return m

def wrap(a): return (a + np.pi) % (2 * np.pi) - np.pi

SITS = [
    ('stands, no foe within 15 m', lambda m: m['up'] & ~m['striking'] & (m['speed'] < 0.15) & (m['foe'] > 15)),
    ('stands, foe 6 to 15 m (in line)', lambda m: m['up'] & ~m['striking'] & (m['speed'] < 0.15) & (m['foe'] > 6) & (m['foe'] <= 15)),
    ('stands, foe 2.5 to 6 m', lambda m: m['up'] & ~m['striking'] & (m['speed'] < 0.3) & (m['foe'] > 2.5) & (m['foe'] <= 6)),
    ('in guard, foe under 2.5 m', lambda m: m['up'] & ~m['striking'] & (m['speed'] < 0.6) & (m['foe'] <= 2.5)),
    ('striking', lambda m: m['up'] & m['striking']),
    ('winded in guard (stamina < 0.35)', lambda m: m['up'] & ~m['striking'] & (m['speed'] < 0.6) & (m['foe'] <= 4) & (m['stamina'] < 0.35)),
    ('walks 0.6 to 1.8 m/s, foe > 15 m', lambda m: m['up'] & ~m['striking'] & (m['speed'] > 0.6) & (m['speed'] <= 1.8) & (m['foe'] > 15)),
    ('walks 0.6 to 1.8 m/s, foe < 15 m', lambda m: m['up'] & ~m['striking'] & (m['speed'] > 0.6) & (m['speed'] <= 1.8) & (m['foe'] <= 15)),
    ('runs over 2.5 m/s', lambda m: m['up'] & ~m['striking'] & (m['speed'] > 2.5)),
]

def table(men, title):
    print('\n== ' + title + ': %d men ==' % len(men))
    print('%-36s %7s %6s %6s %6s %6s %6s %6s %7s %7s | between men of one kit: hip sd, width sd' % ('situation', 'samples', 'hip/H', 'width', 'split', 'knee', 'lean', 'head', 'slip', 'cm/s'))
    for name, pick in SITS:
        acc = {k: [] for k in ('hip', 'width', 'split', 'knee', 'lean', 'headH')}
        slip = down = 0.0; n = 0; per = {}
        for m in men:
            k = pick(m)
            if not k.any(): continue
            n += int(k.sum())
            for key in acc: acc[key].append(m[key][k])
            slip += float((m['slipL'][k] + m['slipR'][k]).sum()); down += float((m['downL'][k] + m['downR'][k]).sum())
            if k.sum() >= 15: per.setdefault(m['name'], []).append((float(m['hip'][k].mean()), float(m['width'][k].mean())))
        if n == 0: print('%-36s %7d' % (name, 0)); continue
        c = {key: np.concatenate(v) for key, v in acc.items()}
        sds = [(np.std([a for a, _ in v]), np.std([b for _, b in v])) for v in per.values() if len(v) >= 4]
        between = ('%.3f, %.3f (%d kits)' % (np.mean([a for a, _ in sds]), np.mean([b for _, b in sds]), len(sds))) if sds else '-'
        print('%-36s %7d %6.3f %6.3f %6.3f %6.0f %6.1f %6.3f %7.2f %7.1f | %s' % (name, n, c['hip'].mean(), c['width'].mean(), c['split'].mean(), c['knee'].mean(), c['lean'].mean(), c['headH'].mean(),
              slip, 100 * slip / max(down, 1e-9), between))
    gait(men); strikes(men); falls(men)

def gait(men):
    """Touchdowns of a foot (it was in the air a line ago and is down now): stride length (the same foot's two landings), cadence, by speed."""
    bins = [(0.4, 1.0), (1.0, 1.6), (1.6, 2.5), (2.5, 4.0), (4.0, 9.0)]
    out = {b: dict(stride=[], cad=[], swing=[], lean=[], hip=[], width=[], twist=[], bob=[]) for b in bins}
    for m in men:
        t = m['t']; ok = m['up'] & ~m['striking']
        for side, foot in (('L', 'lft'), ('R', 'rft')):
            dn = m['down' + side] > 0
            td = np.where(dn[1:] & ~dn[:-1])[0] + 1
            for a, b in zip(td[:-1], td[1:]):
                if not ok[a:b + 1].all() or t[b] - t[a] > 2.5 or t[b] - t[a] < 0.2: continue
                v = float(m['speed'][a:b + 1].mean())
                if m['speed'][a:b + 1].std() > 0.25 * max(v, 0.5): continue
                for lo, hi in bins:
                    if lo < v <= hi:
                        o = out[(lo, hi)]
                        o['stride'].append(float(np.hypot(*(m['X'][b, P[foot], [0, 2]] - m['X'][a, P[foot], [0, 2]])) / m['H'][a]))
                        o['cad'].append(2 * 60 / (t[b] - t[a]))
                        o['swing'].append(float((m['handL'][a:b + 1].max() - m['handL'][a:b + 1].min() + m['handR'][a:b + 1].max() - m['handR'][a:b + 1].min()) / 2))
                        o['lean'].append(float(m['lean'][a:b + 1].mean())); o['hip'].append(float(m['hip'][a:b + 1].mean())); o['width'].append(float(m['width'][a:b + 1].mean()))
                        o['twist'].append(float(np.degrees(np.ptp(wrap(m['shYaw'][a:b + 1] - m['hipYaw'][a:b + 1])))))
                        o['bob'].append(float(np.ptp(m['hip'][a:b + 1])))
    print('  gait, by speed (m/s):   strides  stride/H  steps/min  v/(stride*cad)  arm swing/H  lean deg  hip/H  width/H  shoulder-hip twist deg  hip bob/H')
    for b in bins:
        o = out[b]
        if len(o['stride']) < 3: print('   %.1f-%.1f: %d strides' % (b[0], b[1], len(o['stride']))); continue
        md = lambda k: float(np.median(o[k]))
        print('   %.1f-%.1f:              %7d   %6.2f    %6.0f     sd %.2f        %6.3f    %6.1f   %5.3f  %5.3f   %6.1f                 %5.3f' % (b[0], b[1], len(o['stride']), md('stride'), md('cad'), float(np.std(o['stride'])), md('swing'), md('lean'), md('hip'), md('width'), md('twist'), md('bob')))

def strikes(men):
    """Each blow (a run of lines with the same stroke): how far the hips and shoulders turn, how far the pelvis goes toward the foe, whether a foot stepped, how fast the hand and the pelvis."""
    rows = {}
    for m in men:
        p = m['punch']; i = 0; n = len(p)
        while i < n:
            if p[i] == '': i += 1; continue
            j = i
            while j + 1 < n and p[j + 1] == p[i] and m['t'][j + 1] - m['t'][j] < 0.1 and (m['punchT'][j + 1] >= m['punchT'][j] - 1e-6): j += 1
            if j - i >= 4 and m['up'][i:j + 1].all():
                X = m['X'][i:j + 1]; H = m['H'][i]; dt = np.diff(m['t'][i:j + 1])
                fx, fz = math.cos(m['yaw'][i]), -math.sin(m['yaw'][i])
                pel = X[:, P['pel']]; adv = float(((pel[-1, 0] - pel[0, 0]) * fx + (pel[-1, 2] - pel[0, 2]) * fz) / H)
                peak = float(np.max(((pel[:, 0] - pel[0, 0]) * fx + (pel[:, 2] - pel[0, 2]) * fz)) / H)
                hipT = float(np.degrees(np.ptp(np.unwrap(m['hipYaw'][i:j + 1])))); shT = float(np.degrees(np.ptp(np.unwrap(m['shYaw'][i:j + 1]))))
                stepped = bool(((m['downL'][i:j + 1] <= 0) | (m['downR'][i:j + 1] <= 0)).any())
                feetmove = max(float(np.hypot(*(X[-1, P[f], [0, 2]] - X[0, P[f], [0, 2]]))) for f in ('lft', 'rft')) / H
                hs = max(float(np.max(np.linalg.norm(np.diff(X[:, P[h]], axis=0), axis=1) / dt)) for h in ('lha', 'rha'))
                ps = float(np.max(np.linalg.norm(np.diff(pel, axis=0), axis=1) / dt))
                kind = 'kick/knee' if any(k in p[i].lower() for k in ('kick', 'knee', 'teep', 'stomp')) else 'blow'
                rows.setdefault(kind, []).append((hipT, shT, adv, peak, 1.0 if stepped else 0.0, feetmove, hs, ps, m['t'][j] - m['t'][i], float(np.ptp(m['hip'][i:j + 1]))))
            i = j + 1
    for kind, r in rows.items():
        a = np.array(r); md = np.median(a, axis=0)
        print('  %s: %d   hips turn %.0f deg, shoulders %.0f deg, pelvis ends %+.3f H ahead (peak %.3f), a foot leaves the floor in %.0f%%, feet move %.2f H, hand peak %.1f m/s, pelvis peak %.2f m/s, lasts %.2f s, hips rise/sink %.3f H'
              % (kind, len(r), md[0], md[1], md[2], md[3], 100 * a[:, 4].mean(), md[5], md[6], md[7], md[8], md[9]))

def falls(men):
    f = sum(float(m['falls'].max()) for m in men); mins = sum(float(m['t'][-1] - m['t'][0]) for m in men) / 60
    print('  falls: %d in %.1f man-minutes = %.2f a man-minute' % (f, mins, f / max(mins, 1e-9)))

if __name__ == '__main__':
    for folder in sys.argv[1:]:
        files = sorted(glob.glob(os.path.join(folder, '*.csv')))
        duels = [m for f in files if '-' in os.path.basename(f) for m in men_of(f)]
        battles = [m for f in files if '-' not in os.path.basename(f) for m in men_of(f)]
        print('  every fall in the folder, by its reason (all men, not only those written):', FELL); FELL.clear()
        if duels: table(duels, folder + ' duels')
        if battles: table(battles, folder + ' battles')
