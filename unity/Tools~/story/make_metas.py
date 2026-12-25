"""Unity .meta files for what has none:  python make_metas.py DIR...   (each DIR itself and everything under it)."""
import os, sys, uuid
TAIL = "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
def meta(path):
    if path.endswith(".meta") or os.path.exists(path + ".meta"): return 0
    head = "fileFormatVersion: 2\nguid: %s\n" % uuid.uuid4().hex
    if os.path.isdir(path): body = "folderAsset: yes\nDefaultImporter:\n" + TAIL
    elif path.endswith(".cs"): body = "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    elif path.endswith(".asmdef"): body = "AssemblyDefinitionImporter:\n" + TAIL
    else: body = "TextScriptImporter:\n" + TAIL
    open(path + ".meta", "w", newline="\n").write(head + body); return 1
n = 0
for d in sys.argv[1:]:
    n += meta(d.rstrip("/\\"))
    for root, dirs, files in os.walk(d):
        for name in dirs + files: n += meta(os.path.join(root, name))
print(n, "metas written")
