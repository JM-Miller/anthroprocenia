"""Verify painted-scene compatibility using the installed Classic scene resolver."""
import importlib
import json
from pathlib import Path
import subprocess
import sys
import unittest
import xml.etree.ElementTree as ET
from contextlib import closing

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
CLASSIC = native.DEFAULT_BASE.parents[2] / "workshop" / "content" / "1295660" / "3710232290"


class DiplomacyBackgrounds(unittest.TestCase):
    @unittest.skipUnless(CLASSIC.is_dir(), "Classic Leader Screens is not installed")
    def test_missing_native_banners_no_longer_remove_civilization_paintings(self):
        with closing(native.database(age="antiquity")) as db:
            for name in ("sib-cls-schema.sql", "sib-cls-data.sql"):
                db.executescript((CLASSIC / "data" / name).read_text(encoding="utf-8-sig"))
            before = tuple(db.execute(
                "SELECT AliasOf,InheritsFrom,NoInherit FROM SibClsCivScenes WHERE CivilizationType='CIVILIZATION_AKSUM'").fetchone())
            tables = [row[0] for row in db.execute(
                "SELECT name FROM sqlite_master WHERE type='table' AND name LIKE 'SibCls%'")]
            snapshots = []
            for patched in (False, True):
                if patched:
                    db.executescript((native.MOD / "data" / "diplomacy-backgrounds.sql").read_text(encoding="utf-8"))
                snapshots.append({table: [dict(row) for row in db.execute(f'SELECT * FROM "{table}"')] for table in tables})
            self.assertEqual(before, tuple(db.execute(
                "SELECT AliasOf,InheritsFrom,NoInherit FROM SibClsCivScenes WHERE CivilizationType='CIVILIZATION_AKSUM'").fetchone()))
            self.assertFalse(db.execute(
                "SELECT 1 FROM Civilizations AS civ LEFT JOIN SibClsCivScenes AS scene USING(CivilizationType) "
                "WHERE scene.KeepBackground IS NOT 1 OR scene.ForceSkybox IS NOT 0").fetchone())
            resolver = CLASSIC / "ui" / "scripts" / "sib-cls-scene-registry.js"
            script = """
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import assert from 'node:assert/strict';
const { default: registry } = await import(pathToFileURL(process.argv[1]));
const snapshots = JSON.parse(readFileSync(0, 'utf8'));
const env = { detailLevel: 0, skyboxGlobal: false, packOptionOn: false, assetExists: () => false, assetNameSet: new Set() };
for (let i = 0; i < snapshots.length; i++) {
  globalThis.GameInfo = snapshots[i];
  registry.loaded = false;
  const scene = registry.resolveScene('CIVILIZATION_ANTHRO_BRITONS', null, env);
  assert.equal(scene.effectiveSkybox, i === 0);
  assert.equal(scene.assets.some(asset => asset.id === 'background' && asset.asset), i === 1);
}
"""
            result = subprocess.run(["node", "--input-type=module", "-e", script, str(resolver)],
                                    input=json.dumps(snapshots), text=True, capture_output=True, timeout=30)
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        ns = {"m": "ModInfo"}
        manifest = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot()
        group = manifest.find(".//m:ActionGroup[@id='diplomacy-backgrounds']", ns)
        criterion = manifest.find(f".//m:Criteria[@id='{group.get('criteria')}']", ns)
        self.assertEqual(criterion.findtext("m:ModInUse", namespaces=ns), "sib-classic-leader-screens")
        self.assertGreater(int(group.findtext("m:Properties/m:LoadOrder", namespaces=ns)), 1002)


if __name__ == "__main__":
    unittest.main()
