"""Prepare sourced Gall-Peters territory masks; never infer borders from homeland points."""
import argparse
import gzip
import hashlib
import json
import math
from pathlib import Path
import xml.etree.ElementTree as ET
import zipfile

from PIL import Image, ImageChops, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT.joinpath("art-source", "historical-extents")
TARGET = ROOT.joinpath("src", "Anthro.Client.Xna", "Assets", "Civilizations", "Extents")
COMMIT = "04b4e06bb4cce4f4834a057efbd23d4453619256"
SOURCE_HASH = "20d8e38baf8ea958d149883bc9b8e10f72c703bfdc79cb655b4fe16534c2f003"
SOURCE_URL = "https://github.com/Seshat-Global-History-Databank/cliopatria"
WIDTH, HEIGHT, SAMPLES = 512, 326, 16

# Exact historical identities, not fuzzy matches, modern successors or territorial unions.
# A pipe separates alternative source names for the same kit, not areas to merge.
ALIASES = {
    "e0-olmecs": "Olmec Civilization", "e0-xia": "Xia Dynasty",
    "e0-harrapans": "Indus Valley Civilization", "e0-scythians": "Scythia",
    "e0-minoans": "Minoan civilization", "e0-elamites": "Elam",
    "e0-sumerians": "Sumerian City-States",
    "e0-aegyptians": "Upper Egypt|Lower Egypt|Early Dynastic Period of Egypt",
    "e1-maya": "Mayan City-States", "e1-ancestral-pueblo": "Puebloans - Chaco Regional System|Puebloans - Aztec Regional System",
    "e1-shang": "Shang Dynasty", "e1-gojoseon": "Gojoseon",
    "e1-myceneans": "Mycenaean Greece",
    "e1-thracians": "Thracian Kingdom|Odrysian Kingdom",
    "e1-etruscans": "Etruscans", "e1-phoenecians": "Phoenicia",
    "e1-assyrians": "Assyria", "e1-hittites": "Hittites",
    "e1-babylonians": "Babylonia", "e1-medes": "Median Kingdom",
    "e1-kushites": "Kingdom of Kush",
    "e2-zhou": "Zhou Dynasty|Eastern Zhou", "e2-mauryans": "Maurya Empire",
    "e2-huns": "Huns|Hunnic Empire",
    "e2-peloponnesians": "Peloponnesian League", "e2-macedonians": "Macedonian Empire",
    "e2-suebi": "Kingdom of the Suebi", "e2-romans": "Roman Kingdom|Roman Republic",
    "e2-judahites": "Kingdom of Judah", "e2-isrealites": "Kingdom of Israel",
    "e2-lydians": "Lydia", "e2-achaemanids": "Achaemenid Empire",
    "e2-numidians": "Kingdom of Numidia", "e2-nabateans": "Nabataeans",
    "e3-toltecs": "Toltec", "e3-han": "Han Dynasty",
    "e3-goguryeo": "Goguryeo",
    "e3-kushans": "Kushan Empire", "e3-gokturks": "Göktürk Khaganate",
    "e3-seleucids": "Seleucid Empire", "e3-britons": "Brythons",
    "e3-vandals": "Vandals|Vandal Kingdom", "e3-goths": "Goths|Gothia",
    "e3-palmyrene": "Palmyrene Empire", "e3-pontus": "Kingdom of Pontus",
    "e3-parthians": "Parthian Empire", "e3-sassainians": "Sasanian Empire",
    "e3-ptolemaics": "Ptolemaic Kingdom",
    "e4-mexica": "Aztec Triple Alliance|Tenochtitlan", "e4-teotihuacan": "Teotihuacan",
    "e4-javanese": "Mataram Kingdom|Kediri Kingdom|Singhasari",
    "e4-tang": "Tang Dynasty", "e4-kamakura": "Kamakura Shogunate",
    "e4-gupta": "Gupta Empire", "e4-mongols": "Mongol Empire|Great Mongol State",
    "e4-rus": "Kievan Rus'", "e4-norse": "Viking settlements",
    "e4-franks": "Kingdom of the Franks|Carolingian Empire|Merovingian Empire",
    "e4-lombards": "Kingdom of the Lombards|Kingdoms of the Lombards|Lombards",
    "e4-lithuanians": "Grand Duchy of Lithuania",
    "e4-polish": "Kingdom of Poland|Duchies of Poland",
    "e4-papacy": "Papal States", "e4-byzantines": "Byzantine Empire|Eastern Roman Empire",
    "e4-catalans": "Catalonia|County of Barcelona",
    "e4-aragonese": "Crown of Aragon|Kingdom of Aragon",
    "e4-umayyads": "Umayyad Caliphate", "e4-aq-qoyunlu": "Aq Qoyunlu",
    "e4-mali": "Mali Empire",
    "e5-inca": "Inca Empire", "e5-aztecs": "Aztec Triple Alliance",
    "e5-pueblo": "Puebloans - Chaco Regional System|Puebloans - Aztec Regional System",
    "e5-majapahit": "Majapahit", "e5-ming": "Ming Dynasty",
    "e5-ayutthaya": "Ayutthaya Kingdom", "e5-silla": "Silla|Unified Silla",
    "e5-baekje": "Baekje", "e5-mughals": "Mughal Empire",
    "e5-timurids": "Timurid Empire", "e5-poles": "Kingdom of Poland",
    "e5-english": "Kingdom of England|English Colonial Empire",
    "e5-irish": "Irish Catholic Confederation", "e5-scottish": "Kingdom of Scotland",
    "e5-holy-romans": "(Holy Roman Empire)|Holy Roman Empire",
    "e5-austrians": "Habsburg Monarchy",
    "e5-polish-lithuanians": "Polish-Lithuanian Commonwealth",
    "e5-genoans": "Republic of Genoa", "e5-venitians": "Republic of Venice",
    "e5-sicilians": "Kingdom of Sicily", "e5-spanish": "(Spanish Empire)|Spanish Empire|Kingdom of Spain",
    "e5-french": "Kingdom of France|Bourbon Kingdom of France",
    "e5-mamluks": "Mamluk Sultanate", "e5-ottomans": "Ottoman Empire",
    "e5-abbasids": "Abbasid Caliphate", "e5-songhai": "Songhai Empire",
    "e6-louisianans": "French Louisiana",
    "e6-haudenosaunee": "Haudenosaunee", "e6-hawaiins": "Kingdom of Hawaï'i",
    "e6-qin": "Qin Dynasty", "e6-joseon": "Joseon",
    "e6-yedo": "Tokugawa Shogunate", "e6-maratha": "Maratha Empire",
    "e6-georgians": "Kingdom of Georgia|Kingdom of Kartli-Kakheti",
    "e6-russians": "Tsardom of Russia|Russian Empire",
    "e6-dutch": "Dutch Republic", "e6-habsburgs": "Habsburg Monarchy",
    "e6-brandenburg-prussians": "Brandenburg-Prussia|Kingdom of Prussia",
    "e6-austro-hungarians": "Austria-Hungary",
    "e6-tuscans": "Grand Duchy of Tuscany", "e6-sardinians": "Kingdom of Sardinia",
    "e6-portuguese": "(Portuguese Empire)|Portuguese Empire|Kingdom of Portugal",
    "e6-safavids": "Safavid Dynasty", "e6-hejaz": "Kingdom of Hejaz",
    "e6-ayubids": "Ayyubid Sultanate", "e6-morrocans": "Morocco|Saadi Sultanate|Sharifian Empire",
    "e6-algerians": "Regency of Algiers", "e6-tripoli": "Karamanli Dynasty|Ottoman Tripolitania",
    "e6-kongolese": "Kingdom of Kongo",
    "e7-gran-columbians": "Gran Colombia", "e7-brazillians": "Empire of Brazil|Republic of Brazil",
    "e7-mexicans": "Mexico|First Mexican Empire|Second Mexican Empire|Second Federal Republic of Mexico",
    "e7-texans": "Republic of Texas", "e7-american-unionists": "United States of America",
    "e7-american-southerners": "Confederate States of America",
    "e7-austrailians": "Commonwealth of Australia", "e7-khmer": "Kingdom of Cambodia",
    "e7-koreans": "Joseon|Korean Empire", "e7-meiji": "Empire of Japan",
    "e7-napalese": "Kingdom of Nepal", "e7-turks": "Ottoman Empire|Republic of Turkey",
    "e7-austrians": "Austrian Empire|Republic of Austria",
    "e7-british": "(British Empire)|British Empire|United Kingdom",
    "e7-prussians": "Kingdom of Prussia", "e7-swiss": "Swiss Confederation",
    "e7-italians": "Kingdom of Italy", "e7-belgians": "Kingdom of Belgium",
    "e7-afsharids": "Afsharid Iran", "e7-pakistanis": "Islamic Republic of Pakistan",
    "e7-bani-khalid": "Bani Khalid Emirate", "e7-ethiopians": "Ethiopian Empire",
    "e7-zulu": "Zululand",
    "e8-chileans": "Republic of Chile", "e8-argentinians": "Argentine Republic",
    "e8-peruvians": "Republic of Peru", "e8-panamanians": "Republic of Panama",
    "e8-haitians": "Republic of Haiti", "e8-dominicans": "Dominican Republic",
    "e8-cubans": "Republic of Cuba|Communist Cuba", "e8-united-states": "United States of America",
    "e8-canadians": "Canada", "e8-indonesians": "Republic of Indonesia",
    "e8-filipinos": "Republic of the Philippines", "e8-new-zealanders": "New Zealand",
    "e8-chinese": "People's Republic of China|Republic of China",
    "e8-taiwanese": "Republic of China", "e8-vietnamese": "Republic of Vietnam|Democratic Republic of Vietnam|Socialist Republic of Vietnam",
    "e8-japanese": "Japan|Empire of Japan", "e8-thai": "Kingdom of Thailand",
    "e8-indians": "Republic of India", "e8-bangladesh": "People's Republic of Bangladesh",
    "e8-mongolians": "Mongolian People's Republic", "e8-kazakstanis": "Kazakhstan",
    "e8-soviets": "Union of Soviet Socialist Republics", "e8-united-kingdom": "(British Empire)|United Kingdom",
    "e8-germans": "Weimar Republic|Nazi Germany|Federal Republic of Germany",
    "e8-san-marino": "Republic of San Marino", "e8-netherlanders": "Netherlands",
    "e8-israelis": "State of Israel", "e8-palestinians": "Palestinians",
    "e8-saudis": "Kingdom of Saudi Arabia", "e8-afghanistanis": "Kingdom of Afghanistan|Republic of Afghanistan",
    "e8-iraqis": "Kingdom of Iraq|Republic of Iraq|Iraqi Republic",
    "e8-arab-egpytians": "Kingdom of Egypt|Arab Republic of Egypt|Republic of Egypt|United Arab Republic",
    "e8-south-africans": "South Africa",
}

CULTURAL_ALIASES = {
    "e0-harrapans", "e0-minoans", "e0-sumerians", "e1-maya", "e1-ancestral-pueblo",
    "e1-myceneans", "e1-phoenecians",
    "e4-norse", "e5-pueblo",
}
NATIVE_HASHES = {
    "native-land-territories.geojson": "1a907c358c5c01caa2cdf25a9e08c1d48a206ff7145a9980fd1b5cb35425aa09",
    "native-land-languages.geojson": "34d14564617819f0693a2278d59eec6419f4154ea02e8d904dd1bf09d8a5026c",
}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def kits():
    return [(c.attrib["Id"], int(era.attrib["StartYear"]), int(era.attrib["EndYear"]))
            for era in ET.parse(ROOT.joinpath("src", "Anthro.Core", "Data", "Civilizations.xml")).getroot()
            for c in era]


def select_peak(features, names, start, end):
    candidates = [f for f in features if f["properties"]["Name"] in names
                  and f["properties"]["Type"] == "POLITY"
                  and f["properties"]["FromYear"] <= end and f["properties"]["ToYear"] >= start]
    return max(candidates, key=lambda f: (f["properties"]["Area"],
               -max(start, f["properties"]["FromYear"])), default=None)


def ring_points(ring, anchor=None):
    points = []
    previous = None
    for lon, lat, *_ in ring:
        if not math.isfinite(lon) or not math.isfinite(lat) or not -90 <= lat <= 90:
            raise ValueError("Invalid geographic coordinate")
        if previous is not None:
            lon += 360 * round((previous - lon) / 360)
        previous = lon
        points.append(((lon + 180) / 360 * WIDTH * SAMPLES - .5,
                       (1 - math.sin(math.radians(lat))) / 2 * HEIGHT * SAMPLES - .5))
    if anchor is not None:
        shift = WIDTH * SAMPLES * round((anchor - points[0][0]) / (WIDTH * SAMPLES))
        points = [(x + shift, y) for x, y in points]
    return points


def rasterize(geometries):
    size = (WIDTH * SAMPLES, HEIGHT * SAMPLES)
    result = Image.new("L", size)
    for geometry in geometries:
        if geometry["type"] == "Polygon":
            polygons = [geometry["coordinates"]]
        elif geometry["type"] == "MultiPolygon":
            polygons = geometry["coordinates"]
        else:
            raise ValueError(f"Expected a polygon, got {geometry['type']}")
        for polygon in polygons:
            if not polygon or len(polygon[0]) < 4:
                raise ValueError("Empty or unclosed territory polygon")
            outer = ring_points(polygon[0])
            center = sum(x for x, _ in outer) / len(outer)
            rings = [outer] + [ring_points(ring, center) for ring in polygon[1:]]
            component = Image.new("L", size)
            draw = ImageDraw.Draw(component)
            base = round((size[0] / 2 - center) / size[0])
            for copy in range(base - 1, base + 2):
                for index, ring in enumerate(rings):
                    draw.polygon([(x + copy * size[0], y) for x, y in ring], fill=255 if index == 0 else 0)
            result = ImageChops.lighter(result, component)
    return result.resize((WIDTH, HEIGHT), Image.Resampling.BOX).tobytes()


def label_point(mask):
    pixels = [(i % WIDTH, i // WIDTH, value) for i, value in enumerate(mask) if value]
    if not pixels:
        raise ValueError("Sourced polygon disappeared at atlas resolution")
    total = sum(v for _, _, v in pixels)
    # Circular longitude handles island chains and territories spanning the dateline.
    angle = math.atan2(sum(math.sin((x + .5) / WIDTH * math.tau) * v for x, _, v in pixels),
                       sum(math.cos((x + .5) / WIDTH * math.tau) * v for x, _, v in pixels)) % math.tau
    cx, cy = angle / math.tau * WIDTH - .5, sum(y * v for _, y, v in pixels) / total
    candidates = [p for p in pixels if p[2] >= 128]
    if not candidates:
        maximum = max(p[2] for p in pixels)
        candidates = [p for p in pixels if p[2] == maximum]
    x, y, _ = min(candidates, key=lambda p: (min(abs(p[0] - cx), WIDTH - abs(p[0] - cx)) ** 2
                                           + (p[1] - cy) ** 2, -p[2]))
    return [(x + .5) / WIDTH, (y + .5) / HEIGHT]


def build():
    archive = SOURCE.joinpath("cliopatria.geojson.zip")
    if digest(archive) != SOURCE_HASH:
        raise ValueError("Cliopatria archive differs from the pinned source")
    with zipfile.ZipFile(archive) as z:
        with z.open("cliopatria.geojson") as f:
            features = json.load(f)["features"]
    source_names = {f["properties"]["Name"] for f in features}
    roster = kits()
    # Unknown keys are authoring mistakes, not silently ignored aliases.
    unknown = set(ALIASES) - {id for id, _, _ in roster}
    if unknown:
        raise ValueError(f"Unknown civilization aliases: {sorted(unknown)}")
    cultural_root = SOURCE.joinpath("cultural")
    cultural = {entry["id"]: entry for entry in json.loads(cultural_root.joinpath("mappings.json").read_text(encoding="utf-8"))}
    cultural_data = {}
    entries = []
    TARGET.mkdir(parents=True, exist_ok=True)
    for id, start, end in roster:
        names = ALIASES.get(id, "").split("|")
        missing_names = set(names) - source_names - {""}
        if missing_names:
            raise ValueError(f"Unknown source aliases for {id}: {sorted(missing_names)}")
        # Taiwan's post-1949 ROC territory is not the earlier mainland ROC state.
        feature = select_peak(features, names, max(start, 1950) if id == "e8-taiwanese" else start, end)
        entry = {"Id": id, "EraStart": start, "EraEnd": end, "Kind": "Unavailable",
                 "Note": "No sourced, dated extent is available within this kit's era."}
        geometries = []
        if feature is not None:
            p = feature["properties"]
            entry.update(Kind="Culture" if id in CULTURAL_ALIASES or p["Name"] in {"Brythons", "Vandals", "Goths", "Gothia"} else "State",
                         Source="Cliopatria / Seshat Global History Databank",
                         SourceUrl=SOURCE_URL, SourceCommit=COMMIT, SourceSha256=SOURCE_HASH,
                         License="CC BY 4.0", SourceNames=[p["Name"]],
                         FromYear=p["FromYear"], ToYear=p["ToYear"],
                         PeakYear=max(start, p["FromYear"], 1950 if id == "e8-taiwanese" else start), AreaKm2=p["Area"],
                         Wikipedia=p["Wikipedia"], Wikidata=p["Wikidata"],
                         Note="Largest sourced reconstruction overlapping this era; sampling and historical borders are uncertain.")
            geometries = [feature["geometry"]]
        elif id in cultural:
            mapping = cultural[id]
            filename = mapping["file"]
            if filename not in cultural_data:
                path = cultural_root.joinpath(filename)
                if digest(path) != NATIVE_HASHES[filename]:
                    raise ValueError("Native Land data differs from the pinned source")
                cultural_data[filename] = (json.loads(path.read_text(encoding="utf-8"))["features"], digest(path))
            records, sha = cultural_data[filename]
            selected = [f for f in records if str(f["properties"]["id"]) in {str(i) for i in mapping["feature_ids"]}]
            if len(selected) != len(set(mapping["feature_ids"])):
                raise ValueError(f"Missing or duplicate cultural source IDs for {id}")
            entry.update(Kind="Culture", Source="Native Land Digital",
                         SourceUrl="https://native-land.ca/", SourceSha256=sha,
                         License="CC0", SourceNames=mapping["source_names"],
                         Note="Undated cultural territory; not an era-specific maximum or official/legal state boundary. " + mapping["note"])
            geometries = [f["geometry"] for f in selected]
        if geometries:
            mask = rasterize(geometries)
            entry.update(Mask=id + ".mask.gz", MaskSha256=hashlib.sha256(mask).hexdigest(),
                         Label=label_point(mask))
            TARGET.joinpath(entry["Mask"]).write_bytes(gzip.compress(mask, compresslevel=9, mtime=0))
        entries.append(entry)
    manifest = {"Width": WIDTH, "Height": HEIGHT, "Civilizations": entries}
    TARGET.joinpath("catalog.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=True) + "\n", encoding="utf-8")
    counts = {kind: sum(e["Kind"] == kind for e in entries) for kind in ("State", "Culture", "Unavailable")}
    print("Historical extents:", counts)
    print("Unavailable:", ", ".join(e["Id"] for e in entries if e["Kind"] == "Unavailable"))


def validate():
    manifest = json.loads(TARGET.joinpath("catalog.json").read_text(encoding="utf-8"))
    roster = {id: (start, end) for id, start, end in kits()}
    entries = manifest["Civilizations"]
    assert len(entries) == len(roster) and {e["Id"] for e in entries} == set(roster)
    assert (manifest["Width"], manifest["Height"]) == (WIDTH, HEIGHT)
    for entry in entries:
        assert (entry["EraStart"], entry["EraEnd"]) == roster[entry["Id"]]
        if entry["Kind"] == "Unavailable":
            assert "Mask" not in entry and entry["Note"]
            continue
        mask = gzip.decompress(TARGET.joinpath(entry["Mask"]).read_bytes())
        assert len(mask) == WIDTH * HEIGHT and any(mask)
        assert hashlib.sha256(mask).hexdigest() == entry["MaskSha256"]
        x, y = entry["Label"]
        assert 0 <= x < 1 and 0 <= y < 1 and mask[int(y * HEIGHT) * WIDTH + int(x * WIDTH)]
        assert entry["SourceUrl"] and entry["License"] and entry["SourceNames"]
        if "PeakYear" in entry:
            assert entry["EraStart"] <= entry["PeakYear"] <= entry["EraEnd"]
            assert entry["FromYear"] <= entry["PeakYear"] <= entry["ToYear"]
        else:
            assert entry["Kind"] == "Culture" and "Undated" in entry["Note"]
    feature = lambda area, start, end, type="POLITY", name="Test": {
        "properties": {"Name": name, "Type": type, "Area": area, "FromYear": start, "ToYear": end}}
    small, peak = feature(10, -500, -450), feature(20, -449, -400)
    assert select_peak([small, peak, feature(100, -399, 0), feature(200, -500, -450, "RELATION"),
                        feature(300, -500, -450, name="Other")], ["Test"], -500, -449) is peak
    assert select_peak([peak], ["Test"], -600, -500) is None
    def box(left, bottom, right, top):
        return [[left, bottom], [right, bottom], [right, top], [left, top], [left, bottom]]
    geometry = {"type": "MultiPolygon", "coordinates": [
        [box(-20, -20, 20, 20), box(-5, -5, 5, 5)], [box(80, 30, 90, 40)],
        [box(170, -10, -170, 10)]]}
    mask = rasterize([geometry])
    def at(lon, lat):
        x = int((lon + 180) / 360 * WIDTH) % WIDTH
        y = min(HEIGHT - 1, int((1 - math.sin(math.radians(lat))) / 2 * HEIGHT))
        return mask[y * WIDTH + x]
    assert at(10, 0) and not at(0, 0) and at(85, 35)
    assert at(175, 0) and at(-175, 0) and not at(150, 0) and not at(-150, 0)
    assert rasterize([geometry]) == mask
    with zipfile.ZipFile(SOURCE.joinpath("cliopatria.geojson.zip")) as z:
        with z.open("cliopatria.geojson") as f:
            features = json.load(f)["features"]
    cultural_root = SOURCE.joinpath("cultural")
    cultural = {e["id"]: e for e in json.loads(cultural_root.joinpath("mappings.json").read_text(encoding="utf-8"))}
    cultural_data = {}
    for entry in entries:
        if entry.get("Source", "").startswith("Cliopatria"):
            id, start, end = entry["Id"], entry["EraStart"], entry["EraEnd"]
            selected = select_peak(features, ALIASES[id].split("|"), max(start, 1950) if id == "e8-taiwanese" else start, end)
            assert selected is not None and selected["properties"]["Area"] == entry["AreaKm2"]
            assert [selected["properties"]["Name"]] == entry["SourceNames"]
            assert hashlib.sha256(rasterize([selected["geometry"]])).hexdigest() == entry["MaskSha256"]
        elif entry.get("Source") == "Native Land Digital":
            mapping = cultural[entry["Id"]]
            path = cultural_root.joinpath(mapping["file"])
            assert digest(path) == NATIVE_HASHES[mapping["file"]] == entry["SourceSha256"]
            if mapping["file"] not in cultural_data:
                cultural_data[mapping["file"]] = json.loads(path.read_text(encoding="utf-8"))["features"]
            selected = [f for f in cultural_data[mapping["file"]]
                        if str(f["properties"]["id"]) in {str(i) for i in mapping["feature_ids"]}]
            assert len(selected) == len(set(mapping["feature_ids"]))
            assert {f["properties"]["Name"] for f in selected} == set(entry["SourceNames"])
            assert hashlib.sha256(rasterize([f["geometry"] for f in selected])).hexdigest() == entry["MaskSha256"]
    print(f"Verified {len(entries)} sourced-or-explicitly-unavailable historical maps.")
    print("Verified peak selection against source records, projected polygon holes, islands and dateline wrapping.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    if args.validate:
        validate()
    else:
        build()
