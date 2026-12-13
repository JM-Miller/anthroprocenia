import importlib.util, sys, json, re
from pathlib import Path
import xml.etree.ElementTree as ET
ROOT = Path.cwd()
spec = importlib.util.spec_from_file_location("bc", ROOT/"tools"/"build-civilizations.py")
bc = importlib.util.module_from_spec(spec); spec.loader.exec_module(bc)
out = bc.generate(bc.DEFAULT_BASE, allow_missing_art=True)
for rel, content in out.items():
    p = bc.MOD/rel
    cur = p.read_text(encoding="utf-8") if p.exists() else None
    print(("SAME " if cur == content else "DIFF ") + rel, len(content))
# modinfo dry run
ns = {"m": "ModInfo"}
ET.register_namespace("", "ModInfo")
man = ET.parse(bc.MOD/"anthroprocenia.modinfo")
removed, added = [], []
for group in man.getroot().findall("m:ActionGroups/m:ActionGroup", ns):
    if group.attrib["id"] not in ["civilizations-shell", "civilizations-shared"]: continue
    imported = group.find("m:Actions/m:ImportFiles", ns)
    for item in list(imported):
        if item.text.startswith("art/civilizations/") and not (bc.MOD/item.text).is_file(): removed.append(item.text)
    existing = {i.text for i in imported}
    for image in sorted((bc.MOD/"art/civilizations").rglob("*.png")):
        r = image.relative_to(bc.MOD).as_posix()
        if r not in existing: added.append(r)
print("modinfo would remove", removed[:10], len(removed), "add", added[:10], len(added))
