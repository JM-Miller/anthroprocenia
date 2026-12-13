"""One-off scratch helper: append the Oshara and Apache entries, preserving each file's style and line endings."""
import json
from pathlib import Path

T = Path(__file__).resolve().parent / "tools"

OSHARA_CIV = r'''  {
    "key": "OSHARA", "name": "Oshara", "adjective": "Oshara", "age": "ANTIQUITY", "donor": "MISSISSIPPIAN",
    "attributes": ["EXPANSIONIST", "CULTURAL"], "ability": ["Seasonal Rounds of the Mesa Country", "FOOD", 3],
    "cities": ["Arroyo Cuervo", "Rio Puerco", "Chaco Wash", "San Juan Basin", "Armijo Rockshelter", "En Medio Shelter", "La Bajada", "Gallegos Mesa"],
    "unit": "Oshara Atlatl Hunter", "donors": ["SLINGER", "ARCHER"], "scout": "Oshara Trail Forager",
    "buildings": [["Oshara Storage Cist", "GRANARY", "FOOD"], ["Oshara Basket Makers' Shelter", "MARKET", "CULTURE"]],
    "quarter": "Oshara Canyon-Head Camp", "quarterYield": "CULTURE",
    "civics": ["Seasonal Rounds", "Twined Baskets and Sandals", "Winter Gatherings"],
    "traditions": [["Stored Seeds", "FOOD"], ["Woven Carrying", "CULTURE"], ["Dart Makers", "PRODUCTION"]],
    "motif": "mesa",
    "intro": "Beneath the mesas, families follow a round as old as memory: spring greens along the washes, summer seeds on the open flats, autumn nuts in the uplands, and winter beside a sheltered spring. The atlatl sends a dart farther than any arm alone, and tightly twined baskets carry the harvest home. Read the seasons well, store what the land offers, and let each returning camp grow a little surer than the last.",
    "overview": "Oshara bands follow the seasonal round of the northern Southwest, gathering seeds, nuts, and game across mesa, canyon, and basin. Wooded and brush country feeds widely scattered camps, storage cists carry households through lean months, and fiber crafts furnish both daily work and winter gathering places. Atlatl hunters and trail foragers cross sagebrush country with ease, and small gardens of maize arrive late in a long history of foraging.",
    "note": "Oshara names an archaeological tradition, not a people's own name for themselves: the Archaic foragers of the northern Southwest whose way of life preceded Basketmaker and later Ancestral Puebloan communities. Their languages are unknown, so every label is descriptive English, a scholarly phase name, or the modern name of an archaeological locality, not an ancient town or a recovered Indigenous word; personal names use a neutral fictional palette. Dates, phase boundaries, and the arrival of maize are debated, and descent ran toward many later peoples rather than one. Transition paths to Pueblo and Navajo are regional gameplay options, not claims of exclusive ancestry. Native Mississippian architecture and generic ranged units are visual approximations. Present-day Pueblo nations are living communities whose own accounts of their origins are theirs to tell."
  }'''

OSHARA_KIT = r'''  "OSHARA": {
    "ability": [["plot", "FOOD", 1, "vegetated"], ["settlements", 1]],
    "buildings": [[["growth", 15], ["resource", 1]], [["plot", "CULTURE", 1, "vegetated"], ["yield", "HAPPINESS", 2]]],
    "quarter": [["connected", "FOOD", 1], ["connected", "CULTURE", 1]],
    "military": [["combat", 4, "attack"], ["ignore", "SAGEBRUSH_STEPPE"]],
    "scout": [["sight", 2], ["ignore", "SAGEBRUSH_STEPPE"], ["move", 1]],
    "improvement": ["Oshara Grinding Camp", "CAMP", "FOOD", 3, ["plot", "PRODUCTION", 1, "vegetated"]],
    "civics": [
      ["Seasonal Rounds", [], [["plot", "FOOD", 1, "vegetated"]]],
      ["Twined Baskets and Sandals", [1], [["resource", 1]]],
      ["Seed Grinding", [1], [["growth", 15]]],
      ["Atlatl and Dart", [2], [["production", "LAND", 15]]],
      ["First Maize Gardens", [3], [["plot", "FOOD", 1, "farm"]]],
      ["Winter Gatherings", [4, 5], [["connected", "CULTURE", 2], ["growth", 10]]]
    ],
    "traditions": [
      ["Woven Carrying", 2, [["resource", 1]]],
      ["Stored Seeds", 3, [["yield", "FOOD", 2]]],
      ["Dart Makers", 4, [["production", "LAND", 20]]],
      ["Garden Plots", 5, [["plot", "FOOD", 1, "farm"], ["growth", 10]]]
    ],
    "history": "The Oshara tradition is the name archaeologists give to the long Archaic sequence of the northern Southwest, traced across the San Juan Basin, the Rio Puerco, and the upper Rio Grande from roughly 5500 BCE to the first centuries CE. Small, mobile bands moved through a seasonal round of mesas, canyons, and basins, hunting with the atlatl and dart and gathering seeds, nuts, and roots that were ground on stone slabs and roasted in earth ovens. Over many generations camps grew larger and were revisited more often, especially at sheltered canyon heads near dependable springs. Maize reached these communities late in the sequence and was at first one food among many, tended in small plots between gathering journeys. Storage pits, twined baskets, fiber sandals, and shallow shelters mark the closing phases, when the tradition shades into what is called Basketmaker. Later Ancestral Puebloan communities grew from these foundations, and their descendants are the living Pueblo peoples of today. Because no Oshara language survives, the names used here are descriptive rather than recovered, and the phases are scholarly conveniences, not the boundaries of a nation.",
    "elementHistory": {
      "building1": "Pits and slab-lined cists dug into dry shelter floors kept seeds, nuts, and later maize safe between seasons. Stored food let Oshara households return to a favored camp and remain there through the lean months.",
      "building2": "Yucca and other gathered fibers were twined and coiled into baskets, bags, nets, cordage, and sandals. This work became so characteristic that the closing Oshara phases are known as Basketmaker.",
      "quarter": "In the cold months, Oshara bands gathered at sheltered canyon heads close to springs, storing food and renewing ties. These larger seasonal camps were revisited across generations without becoming year-round towns.",
      "improvement": "Grinding slabs and handstones worn smooth by use mark the places where seeds and nuts were processed, often beside cobble-filled roasting pits. Oshara households set such camps where a season's harvest ripened and used them again when it returned.",
      "military": "The atlatl, a wooden spear-thrower, lengthens the arm and sends a stone-tipped dart with great force. Oshara hunters relied on it for game large and small long before the bow reached the Southwest.",
      "scout": "Knowing where water lingers and when each plant ripens guided every journey of the seasonal round. Oshara Trail Forager is a descriptive label for that practical knowledge, not a recorded title."
    },
    "civicHistory": [
      "Oshara bands moved between basin floors, mesa tops, and upland woodlands as foods came into season. Familiar camps and cached supplies made each return easier.",
      "Yucca and other fibers were twined into baskets, bags, nets, and sandals. These light, strong containers suited an Oshara way of life in which most belongings were carried.",
      "Grinding slabs and handstones grow more common through the Oshara sequence as seeds became a larger share of the diet. Roasting in earth ovens made other gathered plants edible and storable.",
      "Oshara hunters made dart points, foreshafts, and throwing boards with care, repairing them at camp between hunts. Changing point styles help archaeologists tell the phases of the tradition apart.",
      "Maize arrived from the south late in the Oshara sequence and was planted in small plots near seasonal camps. For many generations it supplemented gathering and hunting rather than replacing them.",
      "Cold-season gatherings at canyon-head camps brought dispersed Oshara bands together to share stores, work, and news. From these larger, longer-lived camps the settled communities of later centuries would grow."
    ],
    "sources": ["https://en.wikipedia.org/wiki/Oshara_tradition", "https://en.wikipedia.org/wiki/Archaic_Southwest"]
  }'''

APACHE_CIV = r'''  {
    "key": "APACHE", "name": "Apache", "adjective": "Apache", "age": "MODERN", "donor": "AMERICA",
    "attributes": ["MILITARISTIC", "CULTURAL"], "ability": ["Homelands of the Ndé", "CULTURE", 3],
    "cities": ["Whiteriver", "Mescalero", "Dulce", "San Carlos", "Cibecue", "Ojo Caliente", "Bylas", "Camp Verde"],
    "unit": "Ndé Mountain Rifleman", "donors": ["LINE_INFANTRY", "RIFLEMAN", "INFANTRY_COMPANY"],
    "scout": "Ndé Tracker",
    "buildings": [["Gowa", "CITY_PARK", "HAPPINESS"], ["Basket Weavers' Ramada", "MUSEUM", "CULTURE"]],
    "quarter": "Gotah", "quarterYield": "HAPPINESS",
    "civics": ["Mountain Homelands", "Coiled Basketry", "Enduring Nations"],
    "traditions": [["Gathered Provisions", "FOOD"], ["Basket Makers", "CULTURE"], ["Mountain Strongholds", "PRODUCTION"]],
    "motif": "mesa",
    "intro": "From pine-dark mountains to the desert floor, every spring, ridge, and canyon has a name, and every name holds a story worth remembering. Households gather in family camps, roast the mescal harvest, and weave baskets that hold water as surely as memory. Move lightly, guard the high places, and keep your people together on the land that made them, whatever the age demands.",
    "overview": "The Ndé peoples, among them Chiricahua, Mescalero, Jicarilla, Lipan, and Western Apache, sustain family camps across mountain and desert homelands. Wooded and brush country deepens cultural strength, herds and gathered mescal feed households, and skilled riflemen move quickly to defend high ground. Basketry, kinship, and knowledge of place carry distinct living nations through an age of upheaval and renewal.",
    "note": "Apache is an outside name for several distinct peoples who call themselves Ndé, Indé, Ndee, or a related word, including Chiricahua, Mescalero, Jicarilla, Lipan, and Western Apache groups; they were never one centralized state. Gowa, gotah, and nant'an are Western Apache terms recorded in ethnographic and community sources, and other Ndé languages have their own related words. Settlement labels are present-day community seats and historic homelands, not the cities of an empire. The Modern kit spans the nineteenth-century wars of resistance, forced removal and reservation confinement, and twentieth-century cattle associations and self-government. English institution labels avoid sacred ceremonial knowledge. Pueblo and Navajo transition paths are regional gameplay options, not claims of ancestry or absorption. Native American-donor models and rifle tiers are visual approximations; name pools use documented historical names and present-day surnames. The Apache nations remain living, sovereign communities."
  }'''

APACHE_KIT = r'''  "APACHE": {
    "ability": [["plot", "CULTURE", 1, "vegetated"], ["plot", "FOOD", 1, "pasture"], ["production", "LAND", 15]],
    "buildings": [[["growth", 15], ["yield", "FOOD", 2]], [["worker", "CULTURE", 2], ["yield", "GOLD", 3]]],
    "quarter": [["connected", "HAPPINESS", 2], ["production", "LAND", 15]],
    "military": [["combat", 5, "defend"], ["move", 1]],
    "scout": [["move", 1], ["sight", 2], ["ignore", "SAGEBRUSH_STEPPE"]],
    "improvement": ["Mescal Roasting Pit", "CAMP", "FOOD", 3, ["plot", "FOOD", 1, "vegetated"]],
    "civics": [
      ["Mountain Homelands", [], [["plot", "CULTURE", 1, "vegetated"]]],
      ["Coiled Basketry", [1], [["worker", "CULTURE", 1]]],
      ["Mescal Harvest", [1], [["growth", 15]]],
      ["Nant'an Leadership", [2], [["production", "LAND", 15]]],
      ["Stock Associations", [3], [["plot", "GOLD", 1, "pasture"]]],
      ["Enduring Nations", [4, 5], [["settlements", 1], ["connected", "PRODUCTION", 1]]]
    ],
    "traditions": [
      ["Basket Makers", 2, [["worker", "CULTURE", 2]]],
      ["Gathered Provisions", 3, [["yield", "FOOD", 2], ["growth", 10]]],
      ["Mountain Strongholds", 4, [["production", "LAND", 25]]],
      ["Cattle Herds", 5, [["plot", "FOOD", 1, "pasture"]]]
    ],
    "history": "Apache is the name outsiders gave to several related peoples of the Southwest and southern Plains who call themselves Ndé or a kindred word meaning the people, among them the Chiricahua, Mescalero, Jicarilla, Lipan, and Western Apache. Their Southern Athabaskan languages are close relatives of Navajo. Families lived in local groups joined by kinship, moving between mountain and desert to gather mescal and other wild foods, hunt, plant small fields, trade, and raid. Leaders held authority through respect and persuasion rather than inherited office. Through the nineteenth century, Mexican and United States expansion brought scalp bounties, broken agreements, and decades of war in which leaders such as Mangas Coloradas, Cochise, Victorio, Nana, Lozen, and Geronimo defended their homelands with great skill. Defeat brought removal, confinement on reservations, and for the Chiricahua twenty-seven years as prisoners of war. Apache communities endured, building cattle herds, tribal governments, and enterprises in the twentieth century while keeping their languages, basketry, and knowledge of place. Today the Apache nations are living, self-governing peoples in Arizona, New Mexico, Oklahoma, and Texas.",
    "elementHistory": {
      "building1": "Gowa is a Western Apache word for the home and its household, commonly a dome of bent poles covered with brush or grass. Raised by the women of a family, it could be built quickly wherever the seasons led.",
      "building2": "Under brush-roofed shades, weavers coil and twine willow, cottonwood, and devil's claw into trays, storage jars, burden baskets, and pitch-sealed water jars. Apache basketry served every household and became prized far beyond it.",
      "quarter": "A gotah is a cluster of related households camped together, the heart of everyday cooperation among the Western Apache. Kin shared food, work, and the raising of children, and several clusters formed a local group under a respected leader.",
      "improvement": "Each spring, families gathered the hearts of the agave and baked them for days in large stone-lined pits. The sweet, lasting food that resulted was dried and stored, and it gave the Mescalero their Spanish name.",
      "military": "Ndé fighters were renowned for endurance, knowledge of the land, and the ability to travel great distances unseen. Small parties defending their mountains held off far larger armies for decades.",
      "scout": "Reading faint sign across rock and sand is a skill learned from childhood. Ndé trackers knew every water source and trail of their country, and that knowledge kept their families safe."
    },
    "civicHistory": [
      "Named places across mountain and desert carry stories that teach how to live well. Knowledge of the land is passed on through those names and the journeys between them.",
      "Weavers gather and prepare their materials through the year, and fine work takes many weeks. Designs and techniques differ among Western Apache, Jicarilla, and Mescalero makers.",
      "Gathering and roasting agave brought relatives together for days of shared labor. Stores of dried mescal supported travel and lean seasons alike.",
      "A nant'an led a local group by example, generosity, and good counsel rather than command. Families were free to follow another leader, so authority had to be earned and kept.",
      "In the twentieth century, Apache stockmen organized cattle associations that built some of the finest herds in the Southwest. Ranching on their own land gave communities income and a measure of independence.",
      "Through war, removal, and confinement, Apache peoples kept their communities and identities. Their governments today exercise sovereignty over homelands they never ceased to know."
    ],
    "sources": ["https://mescaleroapachetribe.com/our-culture/", "https://www.nps.gov/chir/learn/historyculture/index.htm"]
  }'''


def append(name, block, closer):
    path = T / name
    raw = path.read_bytes()
    newline = b"\r\n" if b"\r\n" in raw else b"\n"
    tail = newline + b"  }" + newline + closer + newline
    if not raw.endswith(tail):
        raise SystemExit(f"Unexpected ending: {name}")
    key = json.loads(block)["key"] if closer == b"]" else next(iter(json.loads("{" + block + "}")))
    if ('"' + key + '"').encode() in raw:
        raise SystemExit(f"{key} already present in {name}")
    addition = ("," + "\n" + block).replace("\n", newline.decode()).encode("utf-8")
    updated = raw[:-len(closer + newline)].rstrip(b"\r\n") + addition + newline + closer + newline
    json.loads(updated.decode("utf-8"))
    path.write_bytes(updated)
    print("appended", key, "to", name)


append("civilizations-antiquity-additions.json", OSHARA_CIV, b"]")
append("civilization-kits-antiquity-additions.json", OSHARA_KIT, b"}")
append("civilizations-modern-additions.json", APACHE_CIV, b"]")
append("civilization-kits-modern-additions.json", APACHE_KIT, b"}")
