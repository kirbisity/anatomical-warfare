"""A showcase shader's forward pass compiled without Unity: Microsoft's compiler over Unity's own URP library, so a wrong name or type is found before an editor slot is spent on it.

  python shader-compile.py NAME[,NAME...] [KEYWORD...] [--urp FOLDER]      e.g.  python shader-compile.py Kit,Face _ADDITIONAL_LIGHTS _MAIN_LIGHT_SHADOWS

FOLDER: a Unity project's Library/PackageCache (this project's own by default; another worktree's will do). Needs the Windows SDK (fxc.exe, dxc.exe).
What it does not see: other passes, instancing's variants (left off), other platforms, and how it looks. Exit code 1 if anything failed."""
import glob
import os
import re
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/')
SHADERS = os.path.normpath(HERE + '/../Assets/Hacs/Viewer/Showcase/Shaders').replace('\\', '/') + '/'
OUT = tempfile.gettempdir().replace('\\', '/') + '/hacs-shader-compile/'


def tool(name):
    found = sorted(glob.glob('C:/Program Files (x86)/Windows Kits/10/bin/*/x64/' + name))
    if not found:
        sys.exit(name + ' is not here: the Windows SDK is needed')
    return found[-1]


def packages(cache):
    os.makedirs(OUT + 'Packages', exist_ok=True)
    if not os.path.isdir(cache):
        sys.exit('no package cache at ' + cache + ' (--urp FOLDER)')
    for n in os.listdir(cache):
        link = OUT + 'Packages/' + n.split('@')[0]
        if n.startswith('com.unity.render-pipelines') and not os.path.exists(link):
            subprocess.run(['cmd', '/c', 'mklink', '/J', link.replace('/', '\\'), os.path.join(cache, n).replace('/', '\\')], capture_output=True)


def compiled(name, keywords):
    text = open(SHADERS + name + '.shader', encoding='utf-8-sig').read()
    body = re.search(r'HLSLPROGRAM(.*?)ENDHLSL', text, re.S)[1].replace('#include_with_pragmas', '#include')
    body = re.sub(r'^\s*#pragma .*$', '', body, flags=re.M)
    good = True
    for stage, entry, target in (('VERTEX', 'ForwardVertex', 'vs'), ('FRAGMENT', 'ForwardFragment', 'ps')):
        first = '%s%s.%d.%s' % (OUT, name, os.getpid(), target)
        with open(first + '.hlsl', 'w', encoding='utf-8') as f:
            f.write(''.join('#define %s 1\n' % k for k in ['SHADER_API_D3D11', 'UNITY_COMPILER_FXC', 'SHADER_STAGE_' + stage] + keywords) + '#define SHADER_TARGET 45\n#define UNITY_VERSION 60006012\n' + body)
        # (dxc reads the macros without arguments, which fxc cannot; fxc is what Unity compiles for D3D11 with)
        p = subprocess.run([tool('dxc.exe'), '-nologo', '-T', target + '_6_0', '-P', '-Fi', first + '.i.hlsl', '-I', OUT, '-I', SHADERS, first + '.hlsl'], capture_output=True, text=True, errors='replace')
        said = p.stdout + p.stderr
        if p.returncode == 0:
            p = subprocess.run([tool('fxc.exe'), '/nologo', '/T', target + '_5_0', '/E', entry, '/Gec', '/Fo', first + '.cso', (first + '.i.hlsl').replace('/', '\\')], capture_output=True, text=True, errors='replace')
            said = p.stdout + p.stderr
        good &= p.returncode == 0
        print(name, entry, 'ok' if p.returncode == 0 else 'FAILED', ' '.join(keywords))
        for line in [x for x in said.splitlines() if 'error' in x][:8]:
            print('   ', line)
    return good


if __name__ == '__main__':
    args = sys.argv[1:]
    if not args:
        sys.exit(__doc__)
    cache = HERE + '/../Library/PackageCache'
    if '--urp' in args:
        at = args.index('--urp')
        cache = args[at + 1]
        del args[at:at + 2]
    packages(cache)
    sys.exit(0 if all([compiled(n, args[1:]) for n in args[0].split(',')]) else 1)
