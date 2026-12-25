"""sweep.py EXE OUT [--seconds 20] [--only KEY,KEY] [--again OLD_OUT]
Every battle of the menu and every ground of the sandbox started once in a player build, one after another, muted and unattended, and what each one's log held:
exceptions, errors, each kind of warning, the sound packets heard and the takes started. For every build before it is landed (12-25: a frame broken off at
Hattin and a silent fight had passed every test and timing). It writes OUT/KEY/ (battle.txt, player.log), OUT/sweep.txt and OUT/kinds.json.
A line is red (exit 1) for a run that did not finish, an exception, an error, no sound started, or a kind of warning that --again's build did not have.
It never starts beside a running player or editor, and puts the player's settings back as they were after each run.
"""
import argparse, json, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = os.path.dirname(os.path.dirname(HERE))
PREFS = r'HKCU\Software\DefaultCompany\Anatomical Warfare'


# (the grounds made in code have no sandbox floor in the engine's table: BigBattle.MadeGrounds fights the custom battle there)
MADE = ['canaltown', 'pyongyang', 'pyongyangtown']


def keys(exe):
    menu = json.load(open(os.path.join(UNITY, 'Assets/Hacs/Menu/Data/catalog.json'), encoding='utf-8'))
    table = os.path.join(os.path.splitext(exe)[0] + '_Data', 'StreamingAssets', 'Content', 'tables', 'sandbox.json')
    places = json.load(open(table, encoding='utf-8'))['tables']['SANDBOX']['places']
    grounds = ['sandbox40@' + p for p in places if p not in MADE] + ['ground-' + p for p in MADE]
    return list(menu['battles']) + grounds + ['custom500', 'versus-plate-tosei']


def running():
    tasks = subprocess.run(['tasklist', '/NH', '/FO', 'CSV'], capture_output=True, text=True, errors='replace').stdout.lower()
    return '"unity.exe"' in tasks or '"anatomical warfare.exe"' in tasks


def reg(*args):
    return subprocess.run(['reg', *args], capture_output=True).returncode


def kind(line):
    return re.sub(r'\d+(\.\d+)?', '#', line)[:160]


def run(exe, out, key, seconds):
    folder = os.path.join(out, re.sub(r'[^A-Za-z0-9-]', '_', key))
    os.makedirs(folder, exist_ok=True)
    text = os.path.join(folder, 'battle.txt')
    if os.path.exists(text):
        os.remove(text)
    kept, after = os.path.join(out, 'prefs.reg'), os.path.join(out, 'after.reg')
    had = reg('export', PREFS, kept, '/y') == 0
    late = False
    try:
        subprocess.run([exe, '-mute', '-hacsProof', folder, '-hacsBattle', key, '-hacsSeconds', str(seconds), '-screen-fullscreen', '0', '-screen-width', '1280',
                        '-screen-height', '720', '-logFile', os.path.join(folder, 'player.log')], timeout=seconds + 150)
    except subprocess.TimeoutExpired:
        late = True
    if had:
        reg('delete', PREFS, '/f')
        reg('import', kept)
        reg('export', PREFS, after, '/y')
        if open(kept, 'rb').read() != open(after, 'rb').read():
            sys.exit('the settings came back different: ' + kept + ' has them as they were')
    told = open(text, encoding='utf-8', errors='replace').read() if os.path.exists(text) else ''
    log = re.search(r'the log: exceptions (\d+), errors (\d+), warnings (\d+)', told)
    sound = re.search(r'sound: (\d+) packets heard, (\d+) takes and (\d+) thuds', told)
    frame = re.search(r'p95 ([\d.]+)', told)
    return {'key': key, 'done': bool(log) and not late, 'exceptions': int(log[1]) if log else -1, 'errors': int(log[2]) if log else -1, 'warnings': int(log[3]) if log else -1,
            'packets': int(sound[1]) if sound else 0, 'started': int(sound[2]) + int(sound[3]) if sound else 0, 'p95': float(frame[1]) if frame else -1,
            'kinds': sorted({kind(k) for k in re.findall(r'^  warned \d+ times: (.*)$', told, re.M)}), 'thrown': (re.findall(r'; thrown: (.*)', told) or [''])[0][:200]}


def main():
    ask = argparse.ArgumentParser()
    ask.add_argument('exe'); ask.add_argument('out'); ask.add_argument('--seconds', type=int, default=20); ask.add_argument('--only'); ask.add_argument('--again')
    a = ask.parse_args()
    a.exe, a.out = os.path.abspath(a.exe), os.path.abspath(a.out)
    os.makedirs(a.out, exist_ok=True)
    known = None
    if a.again:
        known = {k for ks in json.load(open(os.path.join(a.again, 'kinds.json'), encoding='utf-8')).values() for k in ks}
    lines, kinds, red = [], {}, 0
    for key in a.only.split(',') if a.only else keys(a.exe):
        if running():
            lines.append('STOPPED before ' + key + ': a player or the editor is running'); red += 1
            break
        r = run(a.exe, a.out, key, a.seconds)
        kinds[key] = r['kinds']
        fresh = [k for k in r['kinds'] if known is not None and k not in known]
        bad = not r['done'] or r['exceptions'] or r['errors'] or not r['started'] or fresh
        red += bool(bad)
        lines.append(f"{'RED ' if bad else 'ok  '}{key:28} p95 {r['p95']:6.2f}  exceptions {r['exceptions']}  errors {r['errors']}  warnings {r['warnings']}  "
                     f"sound packets {r['packets']}, started {r['started']}{'  THROWN ' + r['thrown'] if r['thrown'] else ''}{'  NEW ' + ' | '.join(fresh) if fresh else ''}")
        print(lines[-1], flush=True)
        open(os.path.join(a.out, 'sweep.txt'), 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    count = {}
    for ks in kinds.values():
        for k in ks:
            count[k] = count.get(k, 0) + 1
    lines += ['', 'kinds of warning, and in how many places:'] + [f'{n:4}  {k}' for k, n in sorted(count.items(), key=lambda x: -x[1])] + ['', f'{red} red']
    open(os.path.join(a.out, 'sweep.txt'), 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    json.dump(kinds, open(os.path.join(a.out, 'kinds.json'), 'w', encoding='utf-8'), indent=1)
    print('\n'.join(lines[-(len(count) + 4):]))
    sys.exit(1 if red else 0)


main()
