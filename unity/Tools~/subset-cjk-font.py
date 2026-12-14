"""Subsets the menus' Chinese font to the characters the game can show (Python 3 with fonttools: `pip install fonttools`).

    python unity/Tools~/subset-cjk-font.py            (reads Assets/StreamingAssets/Fonts/NotoSansSC-{Regular,Bold}.otf,
                                                       writes NotoSansSC-{Regular,Bold}-Subset.otf beside them)
    python unity/Tools~/subset-cjk-font.py --list     (only prints how many characters the subset keeps)

setup-cjk-font.mjs runs this after fetching, so a checkout ends up with the small files CjkFonts.cs loads.

The characters kept:
  1. every CJK character written in the game's own text: the string tables (Menu/Data), the code's word tables (HudWords, SetupWords, ...),
     the roster's names and every other .cs, .json, .uxml and .uss file under Assets/Hacs (so a name added tomorrow is kept by running this again);
  2. the 3,755 level-1 characters of GB 2312 (the most common Simplified Chinese ones, about 99.5% of everyday text), for names a player types
     (a saved fighter, a custom battle, a pasted code's title);
  3. the CJK and full-width punctuation blocks, and Basic Latin, so a line of mixed text is drawn whole.
The SIL OFL 1.1 allows modified and subset versions to be embedded; the subset is for the game's own use and is not renamed or sold apart.
"""
import os
import re
import sys

try:
    from fontTools import subset
    from fontTools.ttLib import TTFont
except ImportError:  # the caller (setup-cjk-font.mjs) reads this exit code and keeps the full fonts
    print('fonttools is not installed: pip install fonttools', file=sys.stderr)
    sys.exit(3)

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, '..', 'Assets')
FONTS = os.path.join(ASSETS, 'StreamingAssets', 'Fonts')
SCAN = os.path.join(ASSETS, 'Hacs')
CJK = re.compile(r'[㐀-䶿一-鿿豈-﫿]')
TEXT_FILES = ('.cs', '.json', '.uxml', '.uss', '.txt')


def written_characters():
    found = set()
    for folder, _dirs, files in os.walk(SCAN):
        for name in files:
            if not name.endswith(TEXT_FILES):
                continue
            with open(os.path.join(folder, name), encoding='utf-8', errors='ignore') as handle:
                found.update(CJK.findall(handle.read()))
    return found


def gb2312_level_one():
    # GB 2312 rows 16-55 (lead bytes 0xB0-0xD7) are the 3,755 level-1 hanzi.
    found = set()
    for lead in range(0xB0, 0xD8):
        for trail in range(0xA1, 0xFF):
            try:
                found.add(bytes([lead, trail]).decode('gb2312'))
            except UnicodeDecodeError:
                pass
    return found


def wanted():
    keep = written_characters() | gb2312_level_one()
    keep.update(chr(c) for c in range(0x20, 0x7F))
    keep.update(chr(c) for c in range(0x3000, 0x3040))     # CJK symbols and punctuation
    keep.update(chr(c) for c in range(0xFF00, 0xFFF0))     # half- and full-width forms
    keep.update(chr(c) for c in range(0x2010, 0x2030))     # general punctuation (dashes, quotes, bullets, ellipsis)
    keep.update('·×°→←•…')
    return keep


def main():
    keep = wanted()
    print(f'{len(keep)} characters kept ({len(written_characters())} written in the game, the rest the common ones and punctuation)')
    if '--list' in sys.argv:
        return 0
    for style in ('Regular', 'Bold'):
        source = os.path.join(FONTS, f'NotoSansSC-{style}.otf')
        target = os.path.join(FONTS, f'NotoSansSC-{style}-Subset.otf')
        if not os.path.exists(source):
            print(f'missing {source}: run node unity/Tools~/setup-cjk-font.mjs first', file=sys.stderr)
            return 2
        options = subset.Options()
        options.layout_features = ['*']
        options.name_IDs = ['*']
        options.notdef_outline = True
        options.glyph_names = False
        options.hinting = False
        font = TTFont(source)
        maker = subset.Subsetter(options)
        maker.populate(text=''.join(sorted(keep)))
        maker.subset(font)
        font.save(target)
        print(f'{os.path.basename(target)}: {os.path.getsize(source):,} -> {os.path.getsize(target):,} bytes')
    return 0


if __name__ == '__main__':
    sys.exit(main())
