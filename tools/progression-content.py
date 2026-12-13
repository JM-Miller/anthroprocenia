"""Authored research precursors; names describe practices rather than numbered filler."""
import re
import xml.etree.ElementTree as ET
import zlib

# Original capstone subject | first precursor | second precursor | explanation | yield | icon motif
SUBJECTS = """
AGRICULTURE|Seed Selection|Crop Rotation|Reserve healthy seed and alternate cultivated ground to sustain harvests.|FOOD|grain
POTTERY|Kiln Draughts|Glazed Vessels|Control the fire and seal porous vessels to keep stores fit for transport.|PRODUCTION|kiln
ANIMAL_HUSBANDRY|Fodder Storage|Selective Breeding|Keep winter fodder and breed sound working animals for reliable rural labour.|FOOD|grain
SAILING|Lashed Hulls|Coastal Pilotage|Bind hull timbers securely and learn the landmarks of sheltered coastal passages.|GOLD|sail
WRITING|Scribal Training|Archive Catalogues|Teach a consistent script and arrange records so that knowledge can be recovered.|SCIENCE|book
IRRIGATION|Sluice Gates|Canal Surveying|Measure gradients and regulate channels rather than surrender crops to uneven floods.|FOOD|water
MASONRY|Dressed Stone|Mortar Bonding|Fit quarried blocks and bind their joints to raise enduring public structures.|PRODUCTION|arch
CURRENCY|Assayed Coinage|Market Measures|Verify the metal in coins and the measures used in exchange to reduce uncertainty.|GOLD|coin
BRONZE_WORKING|Alloy Proportions|Annealing Furnaces|Balance copper and tin, then work heat-treated metal into dependable equipment.|PRODUCTION|kiln
WHEEL|Spoked Wheels|Axle Workshops|Reduce the mass of wheels and maintain their bearings to carry loads farther.|PRODUCTION|wheel
NAVIGATION|Sounding Lines|Celestial Bearings|Read water depth and the night sky to guide ships beyond familiar harbours.|GOLD|compass
ENGINEERING|Load-bearing Arches|Water Lifting|Distribute structural loads and lift water with mechanical devices.|PRODUCTION|arch
MILITARY_TRAINING|Formation Drills|Supply Depots|Practise coordinated manoeuvres and provide stores before an army takes the field.|PRODUCTION|shield
MATHEMATICS|Geometric Proofs|Survey Tables|Test relationships between magnitudes and record calculations useful to surveyors.|SCIENCE|compass
IRON_WORKING|Bloomery Control|Tempered Edges|Control reduction in the furnace and harden the edges of tools without making them brittle.|PRODUCTION|kiln
FUTURE_TECH|Experimental Workshops|Technical Compendia|Gather unresolved practical problems and preserve the results of deliberate experiments.|SCIENCE|book
CHIEFDOM|Council Witnesses|Communal Stores|Have trusted witnesses hear obligations and maintain reserves for collective needs.|HAPPINESS|council
MYSTICISM|Ritual Calendars|Sacred Custodians|Coordinate seasonal observances and entrust sacred places to recognised custodians.|HAPPINESS|sun
DISCIPLINE|Watch Rotations|Service Muster|Record watches and assemble those owing service without abandoning the harvest.|PRODUCTION|shield
PUBLIC_LIFE|Assembly Spaces|Public Messengers|Provide places to deliberate and messengers to carry decisions beyond the gathering.|CULTURE|council
CODE_OF_LAWS|Oath Records|Witness Courts|Record sworn agreements and hear competing witnesses before judgement.|HAPPINESS|scales
TACTICS|Signal Standards|Scouting Screens|Relay battlefield orders and screen formations against unseen approaches.|PRODUCTION|shield
ENTERTAINMENT|Festival Stages|Performers' Houses|Prepare communal performances and sustain the artisans who make them possible.|CULTURE|sun
CITIZENSHIP|Civic Registers|Public Duties|Record membership in the community and make obligations legible to its citizens.|HAPPINESS|book
ORG_MILITARY|Quartermasters|Campaign Accounts|Assign the distribution of supplies and account for what campaigning consumes.|PRODUCTION|shield
LITERACY|Copying Schools|Public Reading|Train readers and circulate copied works beyond the small circle of officials.|SCIENCE|book
SKILLED_TRADES|Apprentice Bonds|Workshop Standards|Teach difficult crafts through supervised work and agree standards of workmanship.|PRODUCTION|wheel
PHILOSOPHY|Schools of Debate|Ethical Commentaries|Test arguments in open discussion and examine the duties of rulers and neighbours.|CULTURE|book
COMMERCE|Caravan Contracts|Merchant Arbitration|Define responsibilities along a trading journey and settle disputes without violence.|GOLD|coin
FUTURE_CIVIC|Institutional Review|Public Remembrance|Review the community's institutions and preserve experience for those who will inherit them.|CULTURE|council
CARTOGRAPHY|Plane-table Surveys|Chart Engraving|Combine measured bearings into charts and reproduce them for travellers.|SCIENCE|compass
ASTRONOMY|Instrument Calibration|Ephemeris Tables|Calibrate observations and compare positions across successive nights.|SCIENCE|sun
MACHINERY|Camshaft Mills|Mechanical Linkages|Turn rotary power into repeated tasks through cams and carefully fitted linkages.|PRODUCTION|wheel
GUILDS|Journeyman Trials|Guild Toolhouses|Test acquired skills and keep specialised equipment within organised crafts.|PRODUCTION|wheel
FEUDALISM|Estate Surveys|Manorial Accounts|Survey dependent holdings and record the labour and produce owed by each estate.|FOOD|grain
HERALDRY|Heralds' Rolls|Mounted Retinues|Identify households in formal rolls and organise the mounted followers they support.|PRODUCTION|shield
CASTLES|Gatehouse Design|Fortress Stores|Concentrate defence at controlled entrances and provision enclosed strongholds.|PRODUCTION|arch
EDUCATION|Scholastic Lectures|Manuscript Exchange|Compare arguments in organised teaching and exchange manuscripts between schools.|SCIENCE|book
SHIPBUILDING|Watertight Compartments|Rigging Lofts|Improve hull integrity and prepare the cordage on which long voyages depend.|PRODUCTION|sail
METALLURGY|Water-powered Hammers|Ore Sorting|Apply water power to heavy work and separate promising ore before smelting.|PRODUCTION|kiln
ARCHITECTURE|Measured Elevations|Master Builders|Plan buildings to scale and coordinate the skilled crews who realise the design.|CULTURE|arch
METAL_CASTING|Pattern Moulds|Foundry Inspection|Prepare reusable patterns and inspect castings before committing them to service.|PRODUCTION|kiln
URBAN_PLANNING|Street Drainage|Municipal Surveyors|Carry waste water away from crowded streets and survey space for urban growth.|HAPPINESS|water
GUNPOWDER|Powder Graining|Ordnance Testing|Make propellant burn consistently and test weapons before field deployment.|PRODUCTION|shield
ECONOMICS|Bills of Exchange|Commercial Accounts|Transfer obligations on paper and compare the costs of distant ventures.|GOLD|coin
PIETY|Hospice Endowments|Pilgrim Registers|Endow hospitality along sacred journeys and record those entrusted to its care.|HAPPINESS|sun
MERCANTILISM|Bonded Warehouses|Customs Schedules|Hold goods under supervision and make customs charges predictable.|GOLD|coin
AUTHORITY|Sealed Warrants|Circuit Officials|Authenticate orders and send officials to hear matters outside the court.|HAPPINESS|scales
INSPIRATION|Patronage Workshops|Printed Anthologies|Support artists' work and circulate selections beyond individual patrons.|CULTURE|book
COLONIALISM|Overseas Provisioning|Maritime Jurisdictions|Examine the stores and legal claims required by distant settlements, including their burdens.|GOLD|sail
BUREAUCRACY|Office Registers|Document Chanceries|Assign responsibility to named offices and preserve authenticated decisions.|SCIENCE|book
DIPLOMATIC_SERVICE|Resident Envoys|Treaty Archives|Maintain envoys abroad and consult past agreements before making new commitments.|CULTURE|scales
SOCIETY|Mutual Aid Houses|Urban Associations|Organise assistance among neighbours and give associations recognised meeting places.|HAPPINESS|council
IMPERIALISM|Provincial Audits|Frontier Commissions|Inspect provincial accounts and examine disputed authority at the frontier.|GOLD|scales
SOVEREIGNTY|Constitutional Charters|Jurisdiction Courts|Define the reach of political authority and hear disputes over its limits.|HAPPINESS|scales
SOCIAL_CLASS|Household Surveys|Poor Relief Boards|Study differences in livelihood and organise relief rather than leaving need unrecorded.|FOOD|council
THEOLOGY|Textual Concordances|Teaching Chapters|Compare interpretations and prepare learned instruction within religious institutions.|CULTURE|book
REFORMATION|Vernacular Tracts|Confessional Schools|Publish religious argument in local languages and reorganise instruction around it.|SCIENCE|book
ACADEMICS|Peer Correspondence|Research Seminars|Exchange findings with other scholars and submit methods to organised scrutiny.|SCIENCE|book
STEAM_ENGINE|Pressure Gauges|Condensing Engines|Measure steam pressure and recover heat to make mechanical power dependable.|PRODUCTION|wheel
MILITARY_SCIENCE|Staff Mapping|Field Logistics|Join operational maps to practical calculations of transport and supply.|PRODUCTION|shield
ELECTRICITY|Insulated Circuits|Power Distribution|Isolate conductors safely and distribute electrical power to useful loads.|PRODUCTION|circuit
URBANIZATION|Sanitary Networks|Housing Surveys|Bring sanitation to dense neighbourhoods and measure the conditions of urban households.|HAPPINESS|water
COMBUSTION|Fuel Injection|Engine Workshops|Meter fuel into engines and maintain the precision parts on which they depend.|PRODUCTION|wheel
INDUSTRIALIZATION|Machine Tooling|Factory Inspection|Cut interchangeable components and inspect the workplaces that produce them.|PRODUCTION|wheel
RADIO|Tuned Receivers|Broadcast Networks|Select signals by frequency and connect listeners through scheduled transmission.|CULTURE|signal
FLIGHT|Control Surfaces|Air Navigation|Steer aircraft through movable surfaces and establish bearings beyond ground landmarks.|SCIENCE|wing
MASS_PRODUCTION|Interchangeable Gauges|Assembly Scheduling|Check parts against common gauges and coordinate their arrival at the assembly line.|PRODUCTION|wheel
COMPUTATION|Boolean Circuits|Stored Programs|Represent logical operations in circuits and store instructions alongside data.|SCIENCE|circuit
MOBILIZATION|Transport Timetables|Reserve Registries|Coordinate mass transport and maintain accurate records of trained reserves.|PRODUCTION|shield
ARMOR|Sloped Plating|Tracked Suspensions|Deflect impacts through angled armour and spread vehicle weight over tracks.|PRODUCTION|shield
AERODYNAMICS|Wind-tunnel Testing|Streamlined Airframes|Measure airflow around models and shape structures to reduce drag.|SCIENCE|wing
ROCKETRY|Guidance Gyroscopes|Staged Propulsion|Stabilise a rocket's course and separate spent stages to carry useful payloads farther.|SCIENCE|rocket
NUCLEAR_FISSION|Neutron Measurement|Reactor Control|Measure neutron behaviour and control a chain reaction within engineered safeguards.|SCIENCE|atom
MODERNIZATION|Professional Services|Civil Statistics|Train public professionals and use comparable statistics to examine national needs.|SCIENCE|council
NATURAL_HISTORY|Field Collections|Comparative Catalogues|Record organisms in their habitats and compare specimens without losing their provenance.|SCIENCE|grain
SOCIAL_QUESTION|Labour Surveys|Public Health Boards|Investigate working conditions and coordinate measures against preventable disease.|HAPPINESS|council
POLITICAL_THEORY|Constitutional Debate|Electoral Registers|Compare systems of authority and record the people permitted to participate in them.|CULTURE|scales
GLOBALISM|International Standards|Multilateral Conferences|Make cross-border systems compatible and negotiate obligations between many states.|GOLD|compass
NATIONALISM|Public Archives|Civic Commemorations|Collect records of collective experience and examine how public memory shapes belonging.|CULTURE|book
CAPITALISM|Company Accounts|Competition Inquiries|Disclose commercial performance and investigate concentrations of economic power.|GOLD|coin
MILITARISM|Civil Defence Planning|Procurement Boards|Plan protection for civilians and subject military purchases to accountable review.|PRODUCTION|shield
HEGEMONY|International Arbitration|Reconstruction Agencies|Resolve disputes through agreed procedure and coordinate recovery after destruction.|HAPPINESS|scales
DEMOCRACY|Secret Ballots|Parliamentary Committees|Protect individual votes and examine legislation through representative committees.|HAPPINESS|council
LIBERALISM|Impartial Courts|Civil Liberties Registers|Test executive action before courts and document protections for the individual.|CULTURE|scales
PROGRESSIVISM|Municipal Reform|Public Service Audits|Improve local services and expose failures through transparent examination.|SCIENCE|council
FASCISM|Authoritarian Institutions|Censorship Studies|Study concentrated authority and the suppression of information without endorsing either.|CULTURE|book
RADICALISM|Political Pamphlets|Organising Networks|Trace how demands for fundamental change circulate through print and association.|CULTURE|book
AUTHORITARIANISM|Administrative Centralisation|Institutional Oversight|Examine centralised administration and the safeguards needed against unchecked power.|HAPPINESS|scales
COMMUNISM|Collective Accounts|Economic Planning|Record shared production and examine the information required by planned allocation.|PRODUCTION|wheel
CENTRALISM|Planning Bureaux|Regional Statistics|Compare local needs with central plans through consistent regional records.|SCIENCE|book
SOCIALISM|Cooperative Charters|Social Insurance|Define cooperatives' obligations and share the risks of sickness and interrupted employment.|HAPPINESS|council
FOUNDATION|Settlement Covenants|Ancestral Records|Record the duties of a founding community and preserve accounts of its beginnings.|CULTURE|council
HIERARCHY|Delegated Offices|Provincial Correspondence|Assign responsibilities beyond the ruler's household and maintain communication between offices.|GOLD|book
ADMINISTRATION|Civil Service Training|Administrative Review|Prepare officials for public duties and regularly examine the work of their departments.|SCIENCE|book
SYNCRETISM_CHOICE|Shared Observances|Comparative Traditions|Study how communities exchange practices while retaining distinct histories and beliefs.|CULTURE|sun
""".strip()

SUBJECTS = {parts[0]: dict(zip(("first", "second", "history", "yield", "motif"), parts[1:]))
            for line in SUBJECTS.splitlines() for parts in [line.split("|")]}

FOUNDATION_NAMES = dict(line.split("|", 1) for line in """
AGRICULTURE|Early Cultivation
POTTERY|Fired Clay
ANIMAL_HUSBANDRY|Animal Domestication
SAILING|Coastal Seafaring
WRITING|Written Records
IRRIGATION|Managed Waterways
MASONRY|Stone Construction
CURRENCY|Monetary Exchange
BRONZE_WORKING|Bronze Metallurgy
WHEEL|Wheeled Transport
NAVIGATION|Open-water Navigation
ENGINEERING|Practical Mechanics
MILITARY_TRAINING|Organized Warfare
MATHEMATICS|Number and Geometry
IRON_WORKING|Iron Metallurgy
FUTURE_TECH|Experimental Inquiry
CHIEFDOM|Kinship Leadership
MYSTICISM|Sacred Traditions
DISCIPLINE|Collective Service
PUBLIC_LIFE|Communal Deliberation
CODE_OF_LAWS|Customary Law
TACTICS|Battlefield Coordination
ENTERTAINMENT|Public Performance
CITIZENSHIP|Civic Membership
ORG_MILITARY|Military Administration
LITERACY|Written Learning
SKILLED_TRADES|Organized Crafts
PHILOSOPHY|Reasoned Inquiry
COMMERCE|Organized Exchange
FUTURE_CIVIC|Institutional Inquiry
CARTOGRAPHY|Measured Geography
ASTRONOMY|Systematic Astronomy
MACHINERY|Mechanical Power
GUILDS|Craft Associations
FEUDALISM|Landed Obligations
HERALDRY|Military Households
CASTLES|Fortified Strongholds
EDUCATION|Organized Scholarship
SHIPBUILDING|Ocean-going Hulls
METALLURGY|Advanced Smelting
ARCHITECTURE|Architectural Design
METAL_CASTING|Foundry Practice
URBAN_PLANNING|Planned Settlements
GUNPOWDER|Chemical Propellants
ECONOMICS|Commercial Calculation
PIETY|Religious Endowments
MERCANTILISM|Regulated Trade
AUTHORITY|Delegated Authority
INSPIRATION|Artistic Patronage
COLONIALISM|Overseas Expansion
BUREAUCRACY|Recorded Administration
DIPLOMATIC_SERVICE|Permanent Diplomacy
SOCIETY|Civic Association
IMPERIALISM|Provincial Government
SOVEREIGNTY|Constitutional Authority
SOCIAL_CLASS|Social Estates
THEOLOGY|Religious Scholarship
REFORMATION|Confessional Reform
ACADEMICS|Scholarly Institutions
STEAM_ENGINE|Steam Power
MILITARY_SCIENCE|Operational Planning
ELECTRICITY|Electrical Engineering
URBANIZATION|Urban Infrastructure
COMBUSTION|Internal Combustion
INDUSTRIALIZATION|Mechanized Industry
RADIO|Wireless Communication
FLIGHT|Powered Flight
MASS_PRODUCTION|Standardized Production
COMPUTATION|Programmable Machines
MOBILIZATION|National Mobilization
ARMOR|Armored Vehicles
AERODYNAMICS|Applied Aerodynamics
ROCKETRY|Rocket Propulsion
NUCLEAR_FISSION|Controlled Fission
MODERNIZATION|Professional Administration
NATURAL_HISTORY|Empirical Natural History
SOCIAL_QUESTION|Industrial Society
POLITICAL_THEORY|Comparative Government
GLOBALISM|International Cooperation
NATIONALISM|National Institutions
CAPITALISM|Corporate Enterprise
MILITARISM|Military Institutions
HEGEMONY|International Order
DEMOCRACY|Representative Government
LIBERALISM|Constitutional Rights
PROGRESSIVISM|Public-service Reform
FASCISM|Authoritarian Mass Politics
RADICALISM|Mass Political Organization
AUTHORITARIANISM|Centralized Government
COMMUNISM|Collective Production
CENTRALISM|Central Planning
SOCIALISM|Cooperative Institutions
FOUNDATION|Founding Institutions
HIERARCHY|Administrative Hierarchies
ADMINISTRATION|Public Administration
SYNCRETISM_CHOICE|Cultural Exchange
""".strip().splitlines())

for subject, histories in {
    "CURRENCY": ("Assay precious metal so that the value stamped on a coin can be trusted.",
                 "Agree consistent weights and measures so that buyers and sellers can compare their bargains."),
    "PUBLIC_LIFE": ("Set aside assembly spaces where public decisions can be heard and contested.",
                    "Entrust messengers with carrying the assembly's decisions to communities beyond the gathering."),
    "MACHINERY": ("Use cams to turn a mill's rotary power into the repeated stroke of a tool.",
                  "Fit mechanical linkages to carry controlled motion between the working parts of a machine."),
    "FASCISM": ("Examine how authoritarian institutions concentrate power and weaken public accountability.",
                "Study the suppression of information and its effects on public knowledge, without endorsing censorship."),
    "SYNCRETISM_CHOICE": ("Study the shared observances through which neighbouring communities exchange practices.",
                          "Compare traditions without erasing the distinct histories and beliefs of their custodians."),
}.items():
    SUBJECTS[subject]["histories"] = histories

DOMAINS = {
    "FOOD": ("Seed Stewardship", "Harvest Agreements",
             "Rural knowledge joins seasonal labour to the careful custody of food.", "grain"),
    "PRODUCTION": ("Craft Apprenticeships", "Works Councils",
                   "Skilled labour is taught through practice and organised around maintained equipment.", "wheel"),
    "GOLD": ("Merchant Ledgers", "Exchange Arbitration",
             "Recorded obligations and trusted mediation make exchange less precarious.", "coin"),
    "SCIENCE": ("Scholarly Correspondence", "Observation Archives",
                "Evidence becomes useful when observations can be compared and recovered.", "book"),
    "CULTURE": ("Recitation Houses", "Patronage Assemblies",
                "Artists and custodians keep inherited knowledge alive through performance and discussion.", "sun"),
    "HAPPINESS": ("Community Compacts", "Mediation Councils",
                  "Agreed duties and accessible mediation sustain trust within a settlement.", "council"),
}

# Locally rooted institutions supply the context of civilization-specific applications.
CONTEXTS = {
    "AKSUM": ("Red Sea Port Registers", "Highland Assembly Witnesses", "Red Sea commerce and highland public life"),
    "EGYPT": ("Nile Survey Houses", "Temple Record Rooms", "Nile cultivation and the custody of temple records"),
    "GREECE": ("Agora Witnesses", "Polis Debate Schools", "the assemblies and public spaces of the polis"),
    "HAN": ("Commandery Registers", "Classical Study Halls", "commandery administration and classical learning"),
    "KHMER": ("Reservoir Custodians", "Temple Service Rolls", "water management and the organisation of temple labour"),
    "MAURYA": ("Provincial Inspectors", "Royal Road Stations", "provincial oversight and communication along royal roads"),
    "MAYA": ("Calendar Keepers", "Plaza Councils", "calendrical learning and the public life of plazas"),
    "MISSISSIPPIAN": ("Mound Stewardship", "River Exchange Councils", "earthwork centres and exchange along river corridors"),
    "PERSIA": ("Satrapal Correspondence", "Royal Relay Houses", "provincial government and long-distance royal communication"),
    "ROME": ("Municipal Tablets", "Public Works Colleges", "municipal record keeping and organised public construction"),
    "ROMAN": ("Municipal Tablets", "Public Works Colleges", "the inheritance of municipal law and public construction"),
    "ABBASID": ("Translation Circles", "Market Inspectors", "learned translation and the regulation of urban exchange"),
    "CHOLA": ("Temple Accountants", "Maritime Merchant Houses", "temple endowments and trading connections across the Indian Ocean"),
    "HAWAII": ("Land Division Stewards", "Voyaging Councils", "land divisions joining uplands to the sea and the knowledge of voyaging"),
    "INCA": ("Quipu Accountants", "Road Storehouses", "recorded obligations and stores along the Andean road system"),
    "INCAN": ("Quipu Accountants", "Road Storehouses", "the Andean inheritance of record keeping and road provisioning"),
    "MAJAPAHIT": ("Harbour Scribes", "Court Performance Houses", "island harbour networks and courtly performance"),
    "MING": ("Examination Registers", "Porcelain Inspectors", "scholarly examinations and the inspection of specialised production"),
    "MONGOLIA": ("Relay Station Stewards", "Pasture Agreements", "mobile pastoral life and communication through relay stations"),
    "NORMAN": ("Estate Inquests", "Castle Household Rolls", "land surveys and the organisation of fortified households"),
    "SONGHAI": ("River Toll Registers", "Scholars' Endowments", "Niger commerce and the endowment of scholarly communities"),
    "SPAIN": ("Municipal Charters", "Maritime Contract Houses", "chartered municipalities and the administration of maritime exchange"),
    "AMERICA": ("Town Meeting Minutes", "Land-grant Colleges", "representative local meetings and practical public education"),
    "AMERICAN": ("Town Meeting Minutes", "Land-grant Colleges", "the development of local representation and practical education"),
    "BUGANDA": ("County Council Records", "Banana Garden Stewardship", "county administration and the cultivation of banana gardens"),
    "FRENCH_EMPIRE": ("Prefectural Reports", "Technical Lyceums", "prefectural administration and state technical education"),
    "MEIJI": ("Technical School Boards", "Prefectural Statistics", "technical instruction and the collection of regional statistics"),
    "MEXICO": ("Municipal Ejido Records", "Civic School Boards", "communal land records and public instruction"),
    "MUGHAL": ("Revenue Survey Offices", "Imperial Atelier Rolls", "measured revenue administration and the organisation of court ateliers"),
    "PRUSSIA": ("Professional Staff Colleges", "Municipal School Inspectors", "professional training and supervised public education"),
    "QING": ("Provincial Gazetteers", "Granary Account Offices", "provincial compilations and the management of grain reserves"),
    "RUSSIA": ("Zemstvo Surveys", "Technical Institute Councils", "regional surveys and technical education"),
    "SIAM": ("Provincial Reform Boards", "Canal Administration", "regional administrative reform and canal-connected settlements"),
    "ASSYRIA": ("Palace Archive Clerks", "Canal Works Overseers", "palace archives and the supervision of large waterworks"),
    "BABYLON": ("Astronomical Diaries", "Contract Witness Houses", "systematic observation and witnessed written contracts"),
    "CARTHAGE": ("Harbour Contract Tablets", "Agronomic Instruction", "maritime contracting and practical agricultural learning"),
    "GAUL": ("Craft Assembly Houses", "River Fair Stewards", "specialised crafts and exchange at river-connected fairs"),
    "HEIAN": ("Court Diary Custody", "Estate Correspondence", "court diaries and correspondence concerning landed estates"),
    "SILLA": ("Monastic Study Houses", "Capital Workshop Records", "monastic learning and specialised work in the royal capital"),
    "TONGA": ("Voyaging Lineages", "Landing-place Custodians", "ocean navigation and the stewardship of island landing places"),
    "BULGARIA": ("Literary School Scribes", "Mountain Market Courts", "written scholarship and market exchange across mountain routes"),
    "DAI_VIET": ("Village Compact Registers", "Dike Steward Councils", "village obligations and the shared upkeep of dikes"),
    "ENGLAND": ("Borough Charters", "Wool Exchange Registers", "chartered boroughs and the organisation of the wool trade"),
    "GORYEO": ("Printing Workshop Rolls", "Monastic Archive Rooms", "the preparation of printed works and monastic record custody"),
    "ICELAND": ("Thing Witness Lists", "Farmstead Agreements", "assembly procedure and agreements among dispersed farmsteads"),
    "PIRATE_REPUBLIC": ("Crew Articles", "Harbour Arbitration", "written crew agreements and disputes in maritime communities"),
    "SENGOKU": ("Castle-town Registers", "Domain Craft Councils", "castle-town administration and specialised work within domains"),
    "SHAWNEE": ("River Council Witnesses", "Seasonal Exchange Gatherings", "river-connected communities and seasonal exchange"),
    "GREAT_BRITAIN": ("Industrial Survey Boards", "Maritime Insurance Offices", "industrial statistics and the management of maritime risk"),
    "JOSEON": ("County Gazetteers", "Scholarly Academy Rolls", "regional compilations and organised scholarly instruction"),
    "NEPAL": ("Valley Craft Assemblies", "Mountain Route Custodians", "valley crafts and the maintenance of mountain trading routes"),
    "OTTOMANS": ("Provincial Register Offices", "Endowment Inspectors", "provincial registers and the oversight of charitable endowments"),
    "QAJAR": ("Bazaar Arbitration Houses", "Provincial Correspondence", "bazaar mediation and communication between provincial centres"),
}

BUILDINGS = {
    "antiquity": [
        ("SEED_HOUSE", "Seed House", "GRANARY", "AGRICULTURE", 1, {"FOOD": 2, "SCIENCE": 1},
         "Stored samples and careful selection preserve the next harvest rather than merely the last."),
        ("POTTERS_COURT", "Potters' Court", "BRICKYARD", "POTTERY", 2, {"PRODUCTION": 2, "GOLD": 1},
         "Shared firing space gives potters a reliable place to prepare vessels for household and market."),
        ("SCRIBAL_HOUSE", "Scribal House", "LIBRARY", "WRITING", 1, {"SCIENCE": 2, "CULTURE": 1},
         "Readers, copyists and record keepers work together to make written knowledge recoverable."),
        ("SURVEYORS_LODGE", "Surveyors' Lodge", "GARDEN", "IRRIGATION", 2, {"FOOD": 2, "PRODUCTION": 1},
         "Measured boundaries and gradients guide the distribution of water and cultivated ground."),
        ("ASSAY_HOUSE", "Assay House", "MARKET", "CURRENCY", 1, {"GOLD": 2, "SCIENCE": 1},
         "Weights, samples and repeated tests allow merchants to judge precious metal consistently."),
        ("MECHANICS_YARD", "Mechanics' Yard", "BLACKSMITH", "ENGINEERING", 2, {"PRODUCTION": 2, "SCIENCE": 1},
         "Builders prepare lifting devices and structural fittings before taking them to the work site."),
    ],
    "exploration": [
        ("CHART_HOUSE", "Chart House", "OBSERVATORY", "CARTOGRAPHY", 1, {"SCIENCE": 3, "GOLD": 1},
         "Surveyors compare measured bearings and prepare reproducible charts for journeys by land and sea."),
        ("MILLWRIGHTS_HALL", "Millwrights' Hall", "KILN", "MACHINERY", 1, {"PRODUCTION": 3, "SCIENCE": 1},
         "Craftspeople fit cams, shafts and gearing to put water and wind to repeated mechanical work."),
        ("MANUSCRIPT_HOUSE", "Manuscript House", "UNIVERSITY", "EDUCATION", 2, {"SCIENCE": 3, "CULTURE": 1},
         "Copyists and scholars exchange manuscripts, compare readings and prepare works for instruction."),
        ("RIGGING_LOFT", "Rigging Loft", "SHIPYARD", "SHIPBUILDING", 2, {"PRODUCTION": 3, "GOLD": 1},
         "Cordage is measured, laid and stored under cover before a ship is fitted for a long passage."),
        ("FOUNDRY_OFFICE", "Foundry Office", "ARMORER", "METAL_CASTING", 2, {"PRODUCTION": 3, "SCIENCE": 1},
         "Pattern records and inspected castings keep foundry work consistent across successive orders."),
        ("DRAINAGE_WORKS", "Drainage Works", "HOSPITAL", "URBAN_PLANNING", 1, {"HAPPINESS": 3, "FOOD": 1},
         "Maintained drains separate standing waste water from the crowded spaces in which people live."),
    ],
    "modern": [
        ("PRESSURE_LAB", "Pressure Laboratory", "SCHOOLHOUSE", "STEAM_ENGINE", 1, {"SCIENCE": 4, "PRODUCTION": 1},
         "Engineers test pressure vessels and compare instruments before steam machinery enters service."),
        ("SANITATION_OFFICE", "Sanitation Office", "CITY_PARK", "URBANIZATION", 2, {"HAPPINESS": 4, "SCIENCE": 1},
         "Neighbourhood surveys guide water, waste and public health work through crowded streets."),
        ("MACHINE_TOOL_SHOP", "Machine Tool Shop", "FACTORY", "INDUSTRIALIZATION", 1, {"PRODUCTION": 4, "SCIENCE": 1},
         "Precision tools cut components against common measurements so that worn parts can be replaced."),
        ("SIGNAL_EXCHANGE", "Signal Exchange", "RADIO_STATION", "RADIO", 2, {"CULTURE": 4, "SCIENCE": 1},
         "Scheduled transmissions and maintained receivers link communities to a shared stream of information."),
        ("COMPUTING_BUREAU", "Computing Bureau", "LABORATORY", "COMPUTATION", 2, {"SCIENCE": 4, "GOLD": 1},
         "Programmed calculations replace repeated clerical arithmetic while preserving a record of the method."),
        ("FLIGHT_TEST_CENTRE", "Flight Test Centre", "LABORATORY", "AERODYNAMICS", 1, {"SCIENCE": 4, "PRODUCTION": 1},
         "Measured trials compare airframes and control surfaces before their designs are adopted."),
    ],
}

UNITS = {
    "antiquity": [
        ("COASTAL_CUTTER", "Coastal Cutter", "GALLEY", "SAILING", 2, "sail"),
        ("SKIRMISH_SPEARS", "Skirmish Spears", "SPEARMAN", "BRONZE_WORKING", 2, "shield"),
        ("MOUNTED_COURIERS", "Mounted Couriers", "HORSEMAN", "MILITARY_TRAINING", 1, "shield"),
        ("FIELD_SLINGERS", "Field Slingers", "SLINGER", "ANIMAL_HUSBANDRY", 2, "shield"),
    ],
    "exploration": [
        ("PATROL_COG", "Patrol Cog", "COG", "CARTOGRAPHY", 2, "sail"),
        ("ROAD_SERJEANTS", "Road Serjeants", "SWORDSMAN", "FEUDALISM", 1, "shield"),
        ("MOUNTED_SCOUTS", "Mounted Scouts", "KNIGHT", "HERALDRY", 2, "shield"),
        ("MATCHLOCK_SCREEN", "Matchlock Screen", "ARQUEBUSIER", "GUNPOWDER", 2, "shield"),
    ],
    "modern": [
        ("DISPATCH_RIDERS", "Dispatch Riders", "CUIRASSIER", "MILITARY_SCIENCE", 2, "shield"),
        ("PATROL_FRIGATE", "Patrol Frigate", "FRIGATE", "STEAM_ENGINE", 2, "sail"),
        ("MOTOR_SCOUTS", "Motor Scouts", "LANDSHIP", "COMBUSTION", 2, "wheel"),
        ("LIGHT_INFANTRY", "Light Infantry", "INFANTRY_COMPANY", "MOBILIZATION", 1, "shield"),
    ],
}

# ---------------------------------------------------------------------------
# Policy effects. Every kind maps onto a modifier shape used by the installed
# game; the generators verify each shape against the Age in which it is loaded.
# ---------------------------------------------------------------------------
AGES = ("antiquity", "exploration", "modern")

# No requirement compares two realms directly, so the greater partner of an
# alliance is recognised by its own size: at or above this many Settlements.
SENIOR_SETTLEMENTS = {"antiquity": 6, "exploration": 10, "modern": 14}

YIELDS = {"FOOD": "Food", "PRODUCTION": "Production", "GOLD": "Gold", "SCIENCE": "Science",
          "CULTURE": "Culture", "HAPPINESS": "Happiness", "DIPLOMACY": "Influence"}
UNIT_CLASSES = {"INFANTRY": "Infantry units", "RANGED": "Ranged units", "CAVALRY": "Cavalry units",
                "NAVAL": "Naval units", "SIEGE": "Siege units", "AIRCRAFT": "Air units",
                "COMBAT": "military units", "COMMAND": "Commanders", "MAKE_TRADE_ROUTE": "Merchants"}
BUILDING_TAGS = {"FOOD": "Food", "PRODUCTION": "Production", "GOLD": "Gold", "SCIENCE": "Science",
                 "CULTURE": "Culture", "HAPPINESS": "Happiness", "WAREHOUSE": "Warehouse"}
IMPROVEMENTS = {
    "FARM": ("Farms", ("IMPROVEMENT_FARM",)),
    "PASTURE": ("Pastures", ("IMPROVEMENT_PASTURE",)),
    "PLANTATION": ("Plantations", ("IMPROVEMENT_PLANTATION",)),
    "CAMP": ("Camps", ("IMPROVEMENT_CAMP",)),
    "QUARRY": ("Quarries", ("IMPROVEMENT_QUARRY",)),
    "MINE": ("Mines", ("IMPROVEMENT_MINE", "IMPROVEMENT_MINE_RESOURCE")),
    "WOODCUTTER": ("Woodcutters", ("IMPROVEMENT_WOODCUTTER", "IMPROVEMENT_WOODCUTTER_RESOURCE")),
    "CLAY_PIT": ("Clay Pits", ("IMPROVEMENT_CLAY_PIT", "IMPROVEMENT_CLAY_PIT_RESOURCE")),
    "FISHING_BOAT": ("Fishing Boats", ("IMPROVEMENT_FISHING_BOAT", "IMPROVEMENT_FISHING_BOAT_RESOURCE")),
}
DIPLOMATIC_GROUPS = {"ENDEAVOR": "Endeavors", "SANCTION": "Sanctions", "ESPIONAGE": "Espionage"}
STRENGTH = "[icon:NAR_REW_COMBAT] Combat Strength"

# Kit civics that describe self-rule keep their meaning without borrowing the
# name of a class of lesser polity.
_SELF_RULE = (
    (re.compile(r"\b[Ii]ndepende[n]t Towns\b"), "Self-governing Towns"),
    (re.compile(r"\b[Ii]ndepende[n]t Newspapers\b"), "Free Newspapers"),
    (re.compile(r"\bIndepende[n]t\b"), "Sovereign"),
    (re.compile(r"\bindepende[n]t\b"), "sovereign"),
)


def neutral(text):
    for pattern, replacement in _SELF_RULE:
        text = pattern.sub(replacement, text)
    return text


def _mod(collection, effect, args, *requirements, preview=False):
    return {"collection": "COLLECTION_" + collection,
            "effect": effect if effect.startswith("TRIGGER_") else "EFFECT_" + effect,
            "args": {name: str(value) for name, value in args.items()},
            "requirements": list(requirements), "preview": preview}


def _req(kind, inverse=False, **args):
    return {"type": "REQUIREMENT_" + kind, "inverse": inverse,
            "args": {name: str(value) for name, value in args.items()}}


def _tier(values, age, depth):
    value = values[depth]
    return value[AGES.index(age)] if isinstance(value, tuple) else value


def _yield(name):
    return f"[icon:YIELD_{name}] {YIELDS[name]}"


def _unit(unit_class):
    if unit_class == "SCOUT":
        return _req("UNIT_TYPE_MATCHES", UnitType="UNIT_SCOUT")
    return _req("UNIT_TAG_MATCHES", Tag="UNIT_CLASS_" + unit_class)


def _units(unit_class):
    return "Scouts" if unit_class == "SCOUT" else UNIT_CLASSES[unit_class]


def _settlements(age, inverse=False):
    return _req("PLAYER_HAS_X_SETTLEMENTS", inverse, RequiredCount=SENIOR_SETTLEMENTS[age],
                CountPerOwnSettlement=1, CountPerConqueredSettlement=1)


def _join(labels):
    return labels[0] if len(labels) == 1 else ", ".join(labels[:-1]) + " and " + labels[-1]


_CITY, _TOWN = _req("CITY_IS_CITY"), _req("CITY_IS_TOWN")
_SCOPES = {"city": ("PLAYER_CITIES", (_CITY,), "in every City"),
           "town": ("PLAYER_CITIES", (_TOWN,), "in every Town"),
           "capital": ("PLAYER_CAPITAL_CITY", (), "in the Capital")}
_LOCAL = ((1, 2, 3), (2, 3, 4), (3, 4, 6))
_UNIT_STEP = ((1, 1, 1), (1, 1, 2), (2, 2, 3))


def _train(age, depth, unit_class):
    percent = _tier((10, 20, 30), age, depth)
    return (f"+{percent}% [icon:YIELD_PRODUCTION] Production toward training {_units(unit_class)}.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_UNIT_PRODUCTION",
                  {"UnitClass": "UNIT_CLASS_" + unit_class, "Percent": percent})])


def _strength(age, depth, mode, unit_class=None):
    amount = _tier((1, 2, 3), age, depth) + (mode in ("vs", "wounded"))
    requirement, subject = {
        "fort": (_req("DEFENDER_IS_PLAYER_OWNED_DISTRICT"), "for fortified districts"),
        "attack": (_req("PLAYER_IS_ATTACKING"), "for units when attacking"),
        "defend": (_req("PLAYER_IS_ATTACKING", True), "for units when defending"),
        "fortified": (_req("UNIT_IS_FORTIFIED"), "for fortified units"),
        "wounded": (_req("UNIT_HEALTH_THRESHOLD", Amount=50, BelowAmount="true"),
                    "for units below half health"),
        "class": (unit_class and _unit(unit_class), unit_class and "for " + _units(unit_class)),
        "vs": (unit_class and _req("OPPONENT_UNIT_TAG_MATCHES", Tag="UNIT_CLASS_" + unit_class),
               unit_class and "against " + _units(unit_class)),
    }[mode]
    return (f"+{amount} {STRENGTH} {subject}.",
            [_mod("PLAYER_COMBAT", "ADJUST_UNIT_STRENGTH_MODIFIER", {"Amount": amount}, requirement,
                  preview=True)])


def _mobility(first, second):
    def build(age, depth, unit_class):
        effects = {"move": ("UNIT_ADJUST_MOVEMENT", "[icon:Action_Move] Movement"),
                   "sight": ("ADJUST_UNIT_SIGHT", "Sight")}
        chosen = [first] + ([second] if depth == 2 else [])
        return ("+1 " + " and +1 ".join(effects[key][1] for key in chosen) + f" for {_units(unit_class)}.",
                [_mod("PLAYER_UNITS", effects[key][0], {"Amount": 1}, _unit(unit_class)) for key in chosen])
    return build


def _heal(age, depth, scope=None):
    if scope == "friendly":
        amount = _tier(((5, 5, 8), (8, 8, 12), (12, 12, 18)), age, depth)
        return (f"+{amount} healing each turn for units in friendly territory.",
                [_mod("PLAYER_UNITS", "UNIT_ADJUST_HEAL_PER_TURN",
                      {"Amount": amount, "TerritoryTypes": "FRIENDLY_TERRITORY"})])
    amount = _tier(((3, 3, 5), (5, 5, 8), (8, 8, 12)), age, depth)
    return (f"+{amount} healing each turn for units.",
            [_mod("PLAYER_UNITS", "UNIT_ADJUST_HEAL_PER_TURN", {"Amount": amount})])


def _commander_xp(age, depth):
    percent = _tier((10, 15, 25), age, depth)
    return (f"+{percent}% experience for Commanders.",
            [_mod("PLAYER_UNITS", "ARMY_ADJUST_EXPERIENCE_RATE", {"Percent": percent}, _unit("COMMAND"))])


def _commander_recover(age, depth):
    percent = _tier((15, 25, 50), age, depth)
    return (f"Defeated Commanders return to service {percent}% sooner.",
            [_mod("PLAYER_UNITS", "ARMY_ADJUST_RESPAWN_SPEED", {"Percent": -percent}, _unit("COMMAND"))])


def _upkeep(age, depth, unit_class):
    amount = _tier((1, 1, 2), age, depth)
    return (f"-{amount} [icon:YIELD_GOLD] Gold maintenance for {_units(unit_class)}.",
            [_mod("OWNER", "PLAYER_ADJUST_UNIT_MAINTENANCE_EFFICIENCY",
                  {"UnitTag": "UNIT_CLASS_" + unit_class, "Amount": amount})])


def _buy_unit(age, depth, unit_class):
    percent = _tier((10, 15, 25), age, depth)
    return (f"+{percent}% [icon:YIELD_GOLD] Gold toward purchasing {_units(unit_class)}.",
            [_mod("OWNER", "ADJUST_PLAYER_OR_CITY_UNIT_PURCHASE_EFFICIENCY",
                  {"UnitTag": "UNIT_CLASS_" + unit_class, "Percent": percent})])


def _upgrade(age, depth):
    percent = _tier((10, 15, 25), age, depth)
    return (f"+{percent}% [icon:YIELD_GOLD] Gold toward upgrading units.",
            [_mod("PLAYER_UNITS", "UNIT_PROPERTY",
                  {"Key": "UpgradeDiscount", "Value": percent, "Operation": "SET"})])


def _war_support(age, depth, side):
    sides = ("attack", "defend") if depth == 2 else (side,)
    text = {("attack",): "in wars you declare", ("defend",): "in wars declared against you"}.get(
        sides, "in every war")
    return (f"+1 War Support {text}.",
            [_mod("OWNER", "ADJUST_WAR_SUPPORT_BONUS",
                  {"Amount": 1, "IsAggressor": str(item == "attack").lower()}) for item in sides])


def _fort_health(age, depth):
    amount = _tier(((10, 15, 20), (15, 20, 25), (25, 30, 40)), age, depth)
    return (f"+{amount} health for fortified districts.",
            [_mod("PLAYER_DISTRICTS", "DISTRICT_ADJUST_TOTAL_HEALTH", {"Amount": amount},
                  _req("PLOT_HAS_CONSTRUCTIBLE", Tag="FORTIFICATION", CurrentAgeOnly="false"))])


def _pillage(age, depth):
    percent = _tier((15, 25, 50), age, depth)
    land = _req("UNIT_DOMAIN_MATCHES", UnitDomain="DOMAIN_LAND")
    return (f"+{percent}% yields from pillaging with land units.",
            [_mod("PLAYER_UNITS", "ADJUST_UNIT_PERCENT_PILLAGE_" + target + "_MODIFIER",
                  {"Percent": percent}, land) for target in ("IMPROVEMENT", "BUILDING")])


def _unit_bounty(age, depth, unit_class, yield_name):
    percent = _tier((10, 15, 25), age, depth)
    return (f"Training {_units(unit_class)} grants {_yield(yield_name)} equal to {percent}% of their "
            "[icon:YIELD_PRODUCTION] Production cost.",
            [_mod("OWNER", "TRIGGER_PLAYER_GRANT_YIELD_ON_UNIT_CREATED",
                  {"UnitTags": "UNIT_CLASS_" + unit_class, "YieldType": "YIELD_" + yield_name,
                   "PercentCost": percent, "AcquisitionType": "ACQUISITION_BUILT", "Combat": "true"})])


def _xp_yield(age, depth, yield_name):
    amount = _tier((1, 1, 2), age, depth)
    return (f"+{amount} {_yield(yield_name)} for every point of experience a Commander earns.",
            [_mod("PLAYER_UNITS", "GRANT_YIELD_PER_XP_EARNED",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount}, _unit("COMMAND"))])


def _build(age, depth, tag):
    if tag == "all":
        percent = _tier((5, 8, 12), age, depth)
        return (f"+{percent}% [icon:YIELD_PRODUCTION] Production toward buildings.",
                [_mod("PLAYER_CITIES", "CITY_ADJUST_CONSTRUCTIBLE_PRODUCTION",
                      {"ConstructibleClass": "BUILDING", "Percent": percent})])
    percent = _tier((10, 15, 25), age, depth)
    return (f"+{percent}% [icon:YIELD_PRODUCTION] Production toward {BUILDING_TAGS[tag]} buildings.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_CONSTRUCTIBLE_PRODUCTION", {"Tag": tag, "Percent": percent})])


def _percent(collection, effect, values, sentence, **fixed):
    def build(age, depth):
        percent = _tier(values, age, depth)
        return sentence.format(percent), [_mod(collection, effect, {**fixed, "Percent": percent})]
    return build


def _buy_building(age, depth, tag):
    percent = _tier((5, 10, 15), age, depth)
    args, label = ({}, "buildings") if tag == "all" else ({"BuildingTag": tag}, BUILDING_TAGS[tag] + " buildings")
    return (f"+{percent}% [icon:YIELD_GOLD] Gold toward purchasing {label}.",
            [_mod("OWNER", "ADJUST_PLAYER_OR_CITY_BUILDING_PURCHASE_EFFICIENCY", {**args, "Percent": percent})])


def _growth(age, depth, scope):
    percent = _tier({"city": (5, 10, 15), "town": (10, 15, 20), "capital": (10, 20, 30)}[scope], age, depth)
    collection, requirements, where = _SCOPES[scope]
    return (f"+{percent}% growth rate {where}.",
            [_mod(collection, "CITY_ADJUST_GROWTH", {"Percent": percent}, *requirements)])


def _specialist(age, depth, yield_name):
    amount = _tier(_UNIT_STEP, age, depth)
    return (f"+{amount} {_yield(yield_name)} from Specialists.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_WORKER_YIELD", {"YieldType": "YIELD_" + yield_name, "Amount": amount})])


def _specialist_upkeep(age, depth):
    percent = _tier((5, 10, 20), age, depth)
    return (f"+{percent}% {_yield('FOOD')} and {_yield('HAPPINESS')} toward maintaining Specialists.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_WORKER_MAINTENANCE_EFFICIENCY",
                  {"YieldType": "YIELD_FOOD,YIELD_HAPPINESS", "Percent": percent})])


def _trade_range_mods(amount):
    return [_mod("PLAYER_CITIES", "CITY_ADJUST_TRADE_ROUTE_RANGE", {"DomainType": domain, "Amount": amount})
            for domain in ("DOMAIN_LAND", "DOMAIN_SEA")]


def _trade_range(age, depth):
    amount = _tier((3, 5, 10), age, depth)
    return f"+{amount} Trade Route range by land and by sea.", _trade_range_mods(amount)


def _trade_yield(age, depth, yield_name):
    amount = _tier(((1, 1, 1), (1, 2, 2), (2, 3, 4)), age, depth)
    return (f"+{amount} {_yield(yield_name)} for every Trade Route.",
            [_mod("OWNER", "PLAYER_ADJUST_YIELD_PER_NUM_TRADE_ROUTES",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount})])


def _trade_capacity(age, depth):
    text = "+1 Trade Route capacity with every other civilization"
    mods = [_mod("OWNER", "PLAYER_ADJUST_TRADE_CAPACITY", {"Amount": 1, "MajorsOnly": "true"})]
    if depth == 2:
        return text + ", and +5 Trade Route range by land and by sea.", mods + _trade_range_mods(5)
    return text + ".", mods


def _import(age, depth, yield_name):
    amount = _tier(_UNIT_STEP, age, depth)
    return (f"+{amount} {_yield(yield_name)} for every imported Resource.",
            [_mod("OWNER", "PLAYER_ADJUST_YIELD_PER_RESOURCE",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount, "Imported": "true"})])


def _resource_cap(age, depth):
    if depth == 2:
        return ("+1 Resource Capacity in every City.",
                [_mod("PLAYER_CITIES", "CITY_ADJUST_RESOURCE_CAP", {"Amount": 1}, _CITY)])
    return ("+1 Resource Capacity in the Capital.",
            [_mod("PLAYER_CAPITAL_CITY", "CITY_ADJUST_RESOURCE_CAP", {"Amount": 1})])


def _settle(age, depth, yield_name, scope):
    amount = _tier(((2, 3, 5), (3, 5, 8), (5, 8, 12)) if scope == "capital" else _LOCAL, age, depth)
    collection, requirements, where = _SCOPES[scope]
    return (f"+{amount} {_yield(yield_name)} {where}.",
            [_mod(collection, "CITY_ADJUST_YIELD", {"YieldType": "YIELD_" + yield_name, "Amount": amount},
                  *requirements)])


def _conditional(requirement, where, values=_LOCAL):
    def build(age, depth, yield_name):
        amount = _tier(values, age, depth)
        return (f"+{amount} {_yield(yield_name)} in {where}.",
                [_mod("PLAYER_CITIES", "CITY_ADJUST_YIELD",
                      {"YieldType": "YIELD_" + yield_name, "Amount": amount}, requirement)])
    return build


def _surplus(age, depth, yield_name):
    divisor = _tier((8, 6, 4), age, depth)
    return (f"+1 {_yield(yield_name)} in every City for each {divisor} surplus {_yield('HAPPINESS')}.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_YIELD_PER_SURPLUS_HAPPINESS",
                  {"YieldType": "YIELD_" + yield_name, "Amount": 1, "Divisor": divisor}, _CITY)])


def _influence(age, depth):
    amount = _tier(((1, 1, 2), (1, 2, 4), (2, 3, 6)), age, depth)
    return (f"+{amount} {_yield('DIPLOMACY')} each turn.",
            [_mod("OWNER", "PLAYER_ADJUST_YIELD", {"YieldType": "YIELD_DIPLOMACY", "Amount": amount})])


def _diplo(age, depth, group):
    percent = _tier((10, 15, 25), age, depth)
    return (f"+{percent}% {_yield('DIPLOMACY')} toward initiating {DIPLOMATIC_GROUPS[group]}.",
            [_mod("OWNER", "DIPLOMACY_ADJUST_DIPLOMATIC_ACTION_TYPE_EFFICIENCY",
                  {"ActionGroupType": "DIPLOMACY_ACTION_GROUP_" + group, "Percent": percent})])


def _support(age, depth):
    percent = _tier((10, 15, 25), age, depth)
    return (f"+{percent}% {_yield('DIPLOMACY')} toward supporting or rejecting the proposals of other leaders.",
            [_mod("OWNER", "DIPLOMACY_ADJUST_DIPLOMATIC_RESPONSE_EFFICIENCY",
                  {"ResponseType": "DIPLOMACY_RESPONSE_SUPPORT,DIPLOMACY_RESPONSE_REJECT",
                   "Percent": percent, "ApplyToTarget": "false"})])


def _mastery(age, depth, system):
    percent = _tier((5, 10, 15), age, depth)
    text = {"TECH": f"{_yield('SCIENCE')} toward Technology Masteries",
            "CULTURE": f"{_yield('CULTURE')} toward Civic Masteries"}[system]
    return (f"+{percent}% {text}.",
            [_mod("OWNER", "PLAYER_ADJUST_PROGRESSION_TREE_MASTERY_EFFICIENCY",
                  {"SystemType": "SYSTEM_" + system, "Percent": percent})])


def _per_mastery(age, depth, yield_name, system):
    amount = _tier((1, 1, 2), age, depth)
    label = {"TECH": "Technology", "CULTURE": "Civic"}[system]
    return (f"+{amount} {_yield(yield_name)} for every {label} Mastery completed in this Age.",
            [_mod("OWNER", "PLAYER_ADJUST_YIELD_PER_COMPLETED_MASTERY",
                  {"SystemType": "SYSTEM_" + system, "YieldType": "YIELD_" + yield_name, "Amount": amount})])


def _per_tradition(age, depth, yield_name):
    amount = _tier((1, 1, 2), age, depth)
    return (f"+{amount} {_yield(yield_name)} for every Tradition kept in your government.",
            [_mod("OWNER", "PLAYER_ADJUST_YIELD_PER_ACTIVE_TRADITION",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount, "CivUnique": "true"})])


def _building_upkeep(age, depth):
    percent = _tier((5, 10, 15), age, depth)
    return (f"+{percent}% {_yield('GOLD')} and {_yield('HAPPINESS')} toward maintaining buildings.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_BUILDING_MAINTENANCE_EFFICIENCY",
                  {"Gold": "true", "Happiness": "true", "Amount": percent})])


def _great_work(age, depth, yield_name):
    amount = _tier(_UNIT_STEP, age, depth)
    return (f"+{amount} {_yield(yield_name)} for every Great Work on display.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_YIELD_PER_GREAT_WORK",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount})])


def _improve(age, depth, yield_name, improvements):
    chosen = improvements.split("+")[:2 if depth == 2 else 1]
    return (f"+1 {_yield(yield_name)} on {_join([IMPROVEMENTS[key][0] for key in chosen])}.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_CONSTRUCTIBLE_YIELD",
                  {"ConstructibleType": ", ".join(t for key in chosen for t in IMPROVEMENTS[key][1]),
                   "YieldType": "YIELD_" + yield_name, "Amount": 1})])


def _quarter(age, depth, yield_name):
    amount = _tier((1, 1, 2), age, depth)
    return (f"+{amount} {_yield(yield_name)} on Quarters.",
            [_mod("PLAYER_PLOT_YIELDS", "PLOT_ADJUST_YIELD",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount}, _req("PLOT_IS_QUARTER"))])


def _capital_per_town(age, depth, yield_name):
    amount = _tier((1, 1, 2), age, depth)
    return (f"+{amount} {_yield(yield_name)} in the Capital for every Town.",
            [_mod("PLAYER_CAPITAL_CITY", "CITY_ADJUST_YIELD_PER_NUM_CITIES",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount, "Cities": "false", "Towns": "true"})])


def _tagged(age, depth, tag, yield_name):
    amount = _tier((1, 1, 2), age, depth)
    return (f"+{amount} {_yield(yield_name)} on {BUILDING_TAGS[tag]} buildings.",
            [_mod("OWNER", "PLAYER_ADJUST_CONSTRUCTIBLE_YIELD",
                  {"Tag": tag, "YieldType": "YIELD_" + yield_name, "Amount": amount})])


def _building(age, depth, yield_name, building, label):
    amount = _tier((1, 2, 3), age, depth)
    return (f"+{amount} {_yield(yield_name)} on the {label}.",
            [_mod("OWNER", "PLAYER_ADJUST_CONSTRUCTIBLE_YIELD",
                  {"ConstructibleType": building, "YieldType": "YIELD_" + yield_name, "Amount": amount})])


def _build_bounty(age, depth, yield_name):
    percent = _tier((5, 10, 20), age, depth)
    return (f"Completing a building grants {_yield(yield_name)} equal to {percent}% of its "
            "[icon:YIELD_PRODUCTION] Production cost.",
            [_mod("PLAYER_CITIES", "TRIGGER_CITY_GRANT_YIELD_ON_CONSTRUCTIBLE_CREATED",
                  {"ConstructibleClass": "BUILDING", "YieldType": "YIELD_" + yield_name, "PercentCost": percent})])


# Alliances between civilizations. Where a requirement on relative size is
# wanted, the holder's own Settlement count stands in for it (see above).
def _ally_mod(yield_name, amount, *requirements):
    return _mod("OWNER", "DIPLOMACY_ADJUST_YIELD_PER_PLAYER_RELATIONSHIP",
                {"UseAlliances": "true", "YieldType": "YIELD_" + yield_name, "Amount": amount}, *requirements)


def _ally(age, depth, yield_name):
    amount = _tier(((1, 2, 3), (2, 3, 5), (3, 5, 6)), age, depth)
    return f"+{amount} {_yield(yield_name)} for each Alliance.", [_ally_mod(yield_name, amount)]


def _ally_senior(age, depth, yield_name):
    amount = _tier(((2, 3, 4), (3, 4, 6), (4, 6, 8)), age, depth)
    return (f"+{amount} {_yield(yield_name)} for each Alliance while you hold at least "
            f"{SENIOR_SETTLEMENTS[age]} Settlements.", [_ally_mod(yield_name, amount, _settlements(age))])


def _ally_junior(age, depth, yield_name):
    amount = _tier(_LOCAL, age, depth)
    return (f"+{amount} {_yield(yield_name)} in every Settlement while you are in an Alliance and hold "
            f"fewer than {SENIOR_SETTLEMENTS[age]} Settlements.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_YIELD", {"YieldType": "YIELD_" + yield_name, "Amount": amount},
                  _req("PLAYER_HAS_X_ALLIANCES", Amount=1), _settlements(age, True))])


def _ally_patron(age, depth, yield_name):
    own = _tier(((1, 1, 2), (1, 2, 3), (2, 3, 4)), age, depth)
    gift = _tier(((1, 2, 3), (2, 4, 6), (3, 6, 9)), age, depth)
    return (f"+{own} {_yield('DIPLOMACY')} for each Alliance. While you hold at least "
            f"{SENIOR_SETTLEMENTS[age]} Settlements, every civilization allied with you gains "
            f"+{gift} {_yield(yield_name)} each turn.",
            [_ally_mod("DIPLOMACY", own),
             _mod("OWNER", "ADJUST_YIELD_FOR_ALLIES", {"YieldType": "YIELD_" + yield_name, "Amount": gift},
                  _req("PLAYER_HAS_X_ALLIANCES", Amount=1, IsRepeatable="true"), _settlements(age))])


def _ally_war(age, depth):
    amount = _tier((1, 1, 2), age, depth)
    return (f"+{amount} War Support in every war while you are in an Alliance.",
            [_mod("OWNER", "DIPLOMACY_ADJUST_DIPLOMATIC_ACTION_TOKEN_BONUS",
                  {"ActionType": "DIPLOMACY_ACTION_DECLARE_WAR", "Amount": amount},
                  _req("PLAYER_HAS_X_ALLIANCES", Amount=1))])


def _ally_pact(age, depth):
    percent = _tier((15, 25, 50), age, depth)
    return (f"+{percent}% {_yield('DIPLOMACY')} toward forming Alliances.",
            [_mod("OWNER", "DIPLOMACY_ADJUST_DIPLOMATIC_ACTION_TYPE_EFFICIENCY",
                  {"ActionType": "DIPLOMACY_ACTION_FORM_ALLIANCE", "Percent": percent})])


def _ally_industry(age, depth):
    percent = _tier((3, 5, 8), age, depth)
    return (f"+{percent}% {_yield('PRODUCTION')} in every City for each Alliance.",
            [_mod("PLAYER_CITIES", "DIPLOMACY_ADJUST_CITY_YIELD_PER_PLAYER_RELATIONSHIP",
                  {"Percent": percent, "UseAlliances": "true", "YieldType": "YIELD_PRODUCTION"}, _CITY)])


def _ally_court(age, depth, yield_name):
    amount = _tier(((2, 2, 3), (3, 3, 5), (5, 5, 8)), age, depth)
    return (f"+{amount} {_yield(yield_name)} on the Palace and every City Hall for each Alliance.",
            [_mod("PLAYER_CITIES", "CITY_ADJUST_CONSTRUCTIBLE_YIELD_PER_PLAYER_ALLIANCE",
                  {"YieldType": "YIELD_" + yield_name, "Amount": amount,
                   "ConstructibleType": "BUILDING_CITY_HALL, BUILDING_PALACE"})])


KINDS = {
    "train": _train, "strength": _strength, "move": _mobility("move", "sight"),
    "scout": _mobility("sight", "move"), "heal": _heal, "commander_xp": _commander_xp,
    "commander_recover": _commander_recover, "upkeep": _upkeep, "buy_unit": _buy_unit, "upgrade": _upgrade,
    "war_support": _war_support, "fort_health": _fort_health, "pillage": _pillage,
    "unit_bounty": _unit_bounty, "xp_yield": _xp_yield, "build": _build,
    "wonder": _percent("PLAYER_CITIES", "CITY_ADJUST_WONDER_PRODUCTION", (5, 10, 15),
                       "+{}% [icon:YIELD_PRODUCTION] Production toward Wonders."),
    "project": _percent("PLAYER_CITIES", "CITY_ADJUST_PROJECT_PRODUCTION", (10, 15, 25),
                        "+{}% [icon:YIELD_PRODUCTION] Production toward city projects."),
    "overbuild": _percent("PLAYER_CITIES", "CITY_ADJUST_OVERBUILD_PRODUCTION_MOD", (10, 15, 25),
                          "+{}% [icon:YIELD_PRODUCTION] Production toward replacing the buildings of earlier Ages."),
    "trade_income": _percent("PLAYER_CITIES", "CITY_ADJUST_TRADE_YIELD", (10, 15, 25),
                             "+{}% income from Trade Routes."),
    "celebration": _percent("OWNER", "PLAYER_ADJUST_GOLDEN_AGE_DURATION", (10, 15, 25),
                            "Celebrations last {}% longer."),
    "town_upgrade": _percent("PLAYER_CITIES", "CITY_ADJUST_TOWN_UPGRADE_DISCOUNT", (10, 15, 25),
                             "+{}% [icon:YIELD_GOLD] Gold toward raising a Town to a City."),
    "buy_building": _buy_building, "growth": _growth, "specialist": _specialist,
    "specialist_upkeep": _specialist_upkeep, "trade_range": _trade_range, "trade_yield": _trade_yield,
    "trade_capacity": _trade_capacity, "import": _import, "resource_cap": _resource_cap, "settle": _settle,
    "coastal": _conditional(_req("PLOT_IS_COASTAL_LAND"), "coastal Settlements"),
    "wonder_city": _conditional(_req("CITY_HAS_ANY_WONDER"), "Settlements that hold a Wonder",
                                ((1, 2, 3), (2, 3, 4), (3, 5, 6))),
    "walled": _conditional(_req("CITY_HAS_BUILDING", Tag="FORTIFICATION"), "Settlements with fortifications"),
    "distant": _conditional(_req("CITY_IS_DISTANT_LANDS"), "Settlements in Distant Lands"),
    "surplus": _surplus, "influence": _influence, "diplo": _diplo, "support": _support, "mastery": _mastery,
    "per_mastery": _per_mastery, "per_tradition": _per_tradition, "building_upkeep": _building_upkeep,
    "great_work": _great_work, "improve": _improve, "quarter": _quarter,
    "capital_per_town": _capital_per_town, "tagged": _tagged, "building": _building,
    "build_bounty": _build_bounty, "ally": _ally, "ally_senior": _ally_senior, "ally_junior": _ally_junior,
    "ally_patron": _ally_patron, "ally_war": _ally_war, "ally_pact": _ally_pact,
    "ally_industry": _ally_industry, "ally_court": _ally_court,
}


def resolve(spec, age, depth, *context):
    """Return (sentence, modifiers) for a policy; depth 0 is an opening card, 2 a mastered policy."""
    kind, *parameters = spec.split(":")
    return KINDS[kind](age, depth, *parameters, *context)


def alliance(spec):
    return spec.startswith("ally")


def native_contracts(native, base, age):
    """Modifier and requirement shapes used by the installed base game in one Age (no DLC)."""
    effects, requirements, values = {}, {}, {}
    for path in native.native_paths(base, age, dlc=False):
        for element in ET.parse(path).getroot().iter():
            if element.tag.rsplit("}", 1)[-1] != "Modifier" or not element.get("effect"):
                continue
            names = effects.setdefault((element.get("collection"), element.get("effect")), set())
            for child in element:
                tag = child.tag.rsplit("}", 1)[-1]
                if tag == "Argument":
                    names.add(child.get("name"))
                    values.setdefault(child.get("name"), set()).update(
                        token.strip() for token in (child.text or "").split(","))
                elif tag in ("SubjectRequirements", "OwnerRequirements"):
                    for requirement in child:
                        if requirement.tag.rsplit("}", 1)[-1] != "Requirement":
                            continue
                        arguments = requirements.setdefault(requirement.get("type"), set())
                        for argument in requirement:
                            arguments.add(argument.get("name"))
                            values.setdefault(argument.get("name"), set()).update(
                                token.strip() for token in (argument.text or "").split(","))
    return {"effects": effects, "requirements": requirements, "values": values}


def unsupported(modifiers, contracts):
    """Name the first part of a policy that the Age's installed data does not exercise."""
    for modifier in modifiers:
        signature = (modifier["collection"], modifier["effect"])
        if signature not in contracts["effects"]:
            return signature
        if set(modifier["args"]) - contracts["effects"][signature]:
            return signature, sorted(set(modifier["args"]) - contracts["effects"][signature])
        for requirement in modifier["requirements"]:
            known = contracts["requirements"].get(requirement["type"])
            if known is None or set(requirement["args"]) - known:
                return requirement["type"], sorted(set(requirement["args"]) - (known or set()))
    return None


def available(spec, age, contracts, *context):
    return not any(unsupported(resolve(spec, age, depth, *context)[1], contracts) for depth in (0, 1, 2))


# Capstone subject | policy of the first precursor | policy of the second precursor
SUBJECT_EFFECTS = {parts[0]: tuple(parts[1:]) for line in """
AGRICULTURE|improve:FOOD:FARM+PLANTATION|growth:town
POTTERY|build:WAREHOUSE|resource_cap
ANIMAL_HUSBANDRY|improve:FOOD:PASTURE+CAMP|train:CAVALRY
SAILING|train:NAVAL|scout:NAVAL
WRITING|specialist:SCIENCE|mastery:TECH
IRRIGATION|growth:city|build:FOOD
MASONRY|improve:PRODUCTION:QUARRY+CLAY_PIT|fort_health
CURRENCY|import:GOLD|buy_building:all
BRONZE_WORKING|train:INFANTRY|upgrade
WHEEL|trade_range|build:PRODUCTION
NAVIGATION|coastal:GOLD|move:NAVAL
ENGINEERING|wonder|growth:capital
MILITARY_TRAINING|strength:class:INFANTRY|heal:friendly
MATHEMATICS|build:SCIENCE|town_upgrade
IRON_WORKING|improve:PRODUCTION:MINE+WOODCUTTER|strength:attack
FUTURE_TECH|project|per_mastery:SCIENCE:TECH
CHIEFDOM|influence|settle:FOOD:town
MYSTICISM|celebration|build:HAPPINESS
DISCIPLINE|strength:fort|upkeep:INFANTRY
PUBLIC_LIFE|settle:HAPPINESS:city|ally_pact
CODE_OF_LAWS|ally:CULTURE|surplus:GOLD
TACTICS|commander_xp|scout:SCOUT
ENTERTAINMENT|build:CULTURE|specialist:CULTURE
CITIZENSHIP|settle:GOLD:city|building_upkeep
ORG_MILITARY|buy_unit:COMBAT|xp_yield:GOLD
LITERACY|great_work:SCIENCE|settle:SCIENCE:city
SKILLED_TRADES|specialist:PRODUCTION|build:all
PHILOSOPHY|mastery:CULTURE|ally_junior:SCIENCE
COMMERCE|trade_yield:GOLD|ally_senior:GOLD
FUTURE_CIVIC|per_tradition:CULTURE|great_work:CULTURE
CARTOGRAPHY|trade_range|scout:NAVAL
ASTRONOMY|specialist:SCIENCE|mastery:TECH
MACHINERY|build:WAREHOUSE|train:SIEGE
GUILDS|specialist:PRODUCTION|build:all
FEUDALISM|improve:FOOD:FARM+PASTURE|capital_per_town:FOOD
HERALDRY|commander_xp|train:CAVALRY
CASTLES|strength:fort|fort_health
EDUCATION|build:SCIENCE|great_work:SCIENCE
SHIPBUILDING|train:NAVAL|upkeep:NAVAL
METALLURGY|improve:PRODUCTION:MINE+QUARRY|upgrade
ARCHITECTURE|wonder|overbuild
METAL_CASTING|train:INFANTRY|strength:class:SIEGE
URBAN_PLANNING|growth:city|town_upgrade
GUNPOWDER|strength:class:RANGED|strength:attack
ECONOMICS|trade_income|buy_building:all
PIETY|settle:HAPPINESS:town|celebration
MERCANTILISM|resource_cap|import:GOLD
AUTHORITY|support|building_upkeep
INSPIRATION|specialist:CULTURE|great_work:CULTURE
COLONIALISM|distant:FOOD|coastal:GOLD
BUREAUCRACY|per_tradition:SCIENCE|mastery:CULTURE
DIPLOMATIC_SERVICE|ally_pact|ally:CULTURE
SOCIETY|specialist_upkeep|quarter:HAPPINESS
IMPERIALISM|ally_senior:GOLD|war_support:attack
SOVEREIGNTY|ally_junior:CULTURE|surplus:CULTURE
SOCIAL_CLASS|growth:town|settle:FOOD:city
THEOLOGY|build:CULTURE|settle:CULTURE:city
REFORMATION|influence|tagged:HAPPINESS:SCIENCE
ACADEMICS|specialist:SCIENCE|mastery:TECH
STEAM_ENGINE|build:PRODUCTION|train:NAVAL
MILITARY_SCIENCE|commander_xp|heal
ELECTRICITY|building_upkeep|specialist:PRODUCTION
URBANIZATION|growth:city|quarter:FOOD
COMBUSTION|move:CAVALRY|upgrade
INDUSTRIALIZATION|build:all|resource_cap
RADIO|influence|settle:CULTURE:city
FLIGHT|train:AIRCRAFT|trade_range
MASS_PRODUCTION|buy_unit:COMBAT|overbuild
COMPUTATION|build:SCIENCE|trade_yield:SCIENCE
MOBILIZATION|ally_war|upkeep:INFANTRY
ARMOR|strength:class:CAVALRY|train:CAVALRY
AERODYNAMICS|strength:class:AIRCRAFT|buy_unit:AIRCRAFT
ROCKETRY|strength:class:SIEGE|project
NUCLEAR_FISSION|tagged:PRODUCTION:SCIENCE|settle:PRODUCTION:city
MODERNIZATION|specialist_upkeep|town_upgrade
NATURAL_HISTORY|great_work:SCIENCE|build:CULTURE
SOCIAL_QUESTION|specialist:HAPPINESS|growth:town
POLITICAL_THEORY|mastery:CULTURE|per_tradition:HAPPINESS
GLOBALISM|trade_capacity|ally:CULTURE
NATIONALISM|great_work:CULTURE|celebration
CAPITALISM|trade_income|buy_building:all
MILITARISM|fort_health|ally_industry
HEGEMONY|ally_senior:HAPPINESS|ally_patron:SCIENCE
DEMOCRACY|settle:HAPPINESS:city|support
LIBERALISM|surplus:CULTURE|specialist:CULTURE
PROGRESSIVISM|building_upkeep|quarter:SCIENCE
FASCISM|train:INFANTRY|diplo:ESPIONAGE
RADICALISM|influence|diplo:SANCTION
AUTHORITARIANISM|capital_per_town:PRODUCTION|war_support:defend
COMMUNISM|improve:FOOD:FARM+PLANTATION|build:PRODUCTION
CENTRALISM|settle:PRODUCTION:capital|settle:SCIENCE:town
SOCIALISM|settle:FOOD:town|specialist_upkeep
FOUNDATION|capital_per_town:PRODUCTION|wonder_city:CULTURE
HIERARCHY|capital_per_town:GOLD|settle:GOLD:town
ADMINISTRATION|per_mastery:GOLD:CULTURE|settle:GOLD:city
SYNCRETISM_CHOICE|ally:HAPPINESS|diplo:ENDEAVOR
""".strip().splitlines() for parts in [line.split("|")]}

# Civilization-specific applications draw from the field of their own civic.
POOLS = {
    "FOOD": ("improve:FOOD:FARM+PLANTATION", "growth:town", "improve:FOOD:PASTURE+CAMP", "settle:FOOD:town",
             "growth:city", "improve:FOOD:FISHING_BOAT+FARM", "build:FOOD", "capital_per_town:FOOD",
             "specialist_upkeep", "coastal:FOOD", "surplus:FOOD", "growth:capital", "buy_building:FOOD",
             "specialist:FOOD", "settle:FOOD:city", "quarter:FOOD"),
    "PRODUCTION": ("build:PRODUCTION", "improve:PRODUCTION:MINE+QUARRY", "train:INFANTRY", "wonder",
                   "improve:PRODUCTION:WOODCUTTER+CLAY_PIT", "project", "train:RANGED", "specialist:PRODUCTION",
                   "build:all", "train:CAVALRY", "capital_per_town:PRODUCTION", "fort_health", "train:NAVAL",
                   "upgrade", "settle:PRODUCTION:town", "overbuild", "build:WAREHOUSE", "strength:fort",
                   "train:SIEGE", "unit_bounty:INFANTRY:CULTURE", "settle:PRODUCTION:capital", "pillage"),
    "GOLD": ("trade_yield:GOLD", "import:GOLD", "buy_building:all", "trade_range", "ally:GOLD", "build:GOLD",
             "resource_cap", "trade_income", "settle:GOLD:town", "buy_unit:COMBAT", "coastal:GOLD",
             "specialist:GOLD", "ally_senior:GOLD", "town_upgrade", "building_upkeep", "per_mastery:GOLD:TECH",
             "trade_capacity", "move:MAKE_TRADE_ROUTE", "capital_per_town:GOLD", "xp_yield:GOLD",
             "upkeep:NAVAL"),
    "SCIENCE": ("specialist:SCIENCE", "build:SCIENCE", "mastery:TECH", "great_work:SCIENCE",
                "settle:SCIENCE:city", "trade_yield:SCIENCE", "tagged:SCIENCE:SCIENCE",
                "per_mastery:SCIENCE:TECH", "ally:SCIENCE", "surplus:SCIENCE", "wonder_city:SCIENCE",
                "quarter:SCIENCE", "scout:SCOUT", "ally_junior:SCIENCE", "commander_xp",
                "settle:SCIENCE:capital", "build_bounty:SCIENCE", "per_tradition:SCIENCE"),
    "CULTURE": ("specialist:CULTURE", "build:CULTURE", "great_work:CULTURE", "wonder", "ally:CULTURE",
                "celebration", "mastery:CULTURE", "settle:CULTURE:city", "wonder_city:CULTURE", "influence",
                "per_tradition:CULTURE", "diplo:ENDEAVOR", "trade_yield:CULTURE", "ally_senior:CULTURE",
                "quarter:CULTURE", "tagged:CULTURE:CULTURE", "ally_pact", "settle:CULTURE:capital",
                "unit_bounty:INFANTRY:CULTURE", "ally_patron:CULTURE"),
    "HAPPINESS": ("settle:HAPPINESS:town", "celebration", "specialist_upkeep", "settle:HAPPINESS:city",
                  "ally:HAPPINESS", "building_upkeep", "surplus:GOLD", "influence", "heal", "support",
                  "ally_junior:HAPPINESS", "per_tradition:HAPPINESS", "walled:HAPPINESS", "war_support:defend",
                  "import:HAPPINESS", "build:HAPPINESS", "surplus:CULTURE", "strength:defend",
                  "ally_patron:HAPPINESS", "commander_recover", "wonder_city:HAPPINESS"),
}


def draw(domain, age, contracts, seed, used):
    """Choose a field-appropriate policy that the same tree has not already granted."""
    pool = [spec for spec in POOLS[domain] if available(spec, age, contracts)]
    start = zlib.crc32(seed.encode()) % len(pool)
    pool = pool[start:] + pool[:start]
    kinds = {spec.split(":")[0] for spec in used}
    return next((spec for spec in pool if spec not in used and spec.split(":")[0] not in kinds),
                next((spec for spec in pool if spec not in used), pool[0]))
