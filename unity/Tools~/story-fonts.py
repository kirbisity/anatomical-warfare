"""The serif the stories are told in (Python 3 with fonttools): the menu title's faces at a weight that reads on black, as two plain files IMGUI can draw (it takes a variable font at its
thinnest: Cormorant Garamond at 300, Noto Serif SC at 200).
    python unity/Tools~/story-fonts.py
Writes Assets/Hacs/Menu/Fonts/cormorantgaramond/CormorantGaramond-Story.ttf (600) and notoserifsc/NotoSerifSC-Story.ttf (500, the characters of subset-cjk-font.py and of every story's words).
Both under the SIL OFL 1.1, whose texts lie beside them. Run it again when a story has new Chinese words."""
import importlib.util, os
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.join(HERE, "..", "Assets", "Hacs", "Menu", "Fonts")
spec = importlib.util.spec_from_file_location("cjk", os.path.join(HERE, "subset-cjk-font.py"))
cjk = importlib.util.module_from_spec(spec); spec.loader.exec_module(cjk)


def make(source, to, weight, keep=None):
    font = instancer.instantiateVariableFont(TTFont(os.path.join(FONTS, source)), {"wght": weight})
    if keep:
        options = subset.Options(); options.layout_features = ["*"]; options.name_IDs = ["*"]
        cut = subset.Subsetter(options); cut.populate(unicodes=[ord(c) for c in keep]); cut.subset(font)
    path = os.path.join(FONTS, to)
    font.save(path)
    print(to, os.path.getsize(path) // 1024, "KB", len(font.getBestCmap()), "characters")


words = set()
for folder, _, files in os.walk(os.path.join(HERE, "..", "Assets", "StreamingAssets", "Content", "stories")):
    for name in files:
        if name.endswith(".json"): words.update(cjk.CJK.findall(open(os.path.join(folder, name), encoding="utf-8").read()))
make("cormorantgaramond/CormorantGaramond[wght].ttf", "cormorantgaramond/CormorantGaramond-Story.ttf", 600)
make("notoserifsc/NotoSerifSC[wght].ttf", "notoserifsc/NotoSerifSC-Story.ttf", 500, cjk.wanted() | words)
