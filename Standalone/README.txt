ANTHROPROCENIA STANDALONE - FIRST CHRONICLE
=========================================

This is a runnable independent MonoGame/C# strategy prototype.
It is NOT full Civilization VII or Anthroprocenia feature parity.
It uses no Civilization VII artwork, runtime, installation, accounts or saves.

RUN
---
Open dist\win-x64\Anthroprocenia.exe after publishing.
Keep the entire win-x64 folder together: the EXE needs its DLLs and Assets.
The published build is Windows x64 and self-contained for .NET.
It still requires compatible graphics drivers and its included native libraries.
The ordinary bin build instead needs a compatible installed .NET runtime.

Build and publish from the repository root:
    powershell -NoProfile -ExecutionPolicy Bypass -File .\Standalone\publish.ps1

The script prepares supplied audio, runs the independent campaign checks and
compile-checks the disabled 3D example, then publishes the executable and documentation.
It does not install or change Civilization VII.
Focused monthly-calendar, production and autoplay checks:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --monthly-checks
Strict peace, border, contact, population, Founder, naval and subjugation checks:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --council-checks
Strict production queue, placement, defense, route and treaty checks:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --expansion-checks
Strict active-civilization switching, AI handoff and save integrity checks:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --active-civilization-checks
Measured 2500-player opening turn and autosave benchmark:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --turn-benchmark
The local opening benchmark improved from 65.646 seconds / 22964.5 MiB allocated
to about 7.7 seconds / 913 MiB with the expanded systems, with autosave measured
separately (~0.32 seconds).
Names are batched once per turn, feature yields update incrementally, diplomatic
lookups avoid per-pair closures, and peaceful guards skip unnecessary path sets.
Movement filters by occupied plot before consulting diplomatic relations;
settlement-defense queries avoid allocating closures for each inspected plot.
Compact saves omit constructor defaults while preserving explicit zero values;
the expanded opening autosave is 8.1 MiB rather than the former 21.1 MiB.
These are measured local results, not a guarantee on every machine or late save.
Order grouping, known-contact council and cursor tile rendering checks:
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=commands
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=contacts
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=tiles
These bounded checks do not change campaign saves.
Additional bounded views: deals, endeavors, diplomatic-inbox, construction-placement,
production-queue, panel-corners and movement-path. Additional focused UI checks:
advanced-setup, gamepad-keyboard, gamepad-help, research-turns and lineage-zoom.
Artwork/panel checks: civilization-art (loads every kit with bounded caches),
diplomacy-art, unit-panel, settlement-panel and connected-roads.
connected-roads-mile and connected-roads-wrap verify close-view and dateline joins.
Projected border/coast checks: projection-atlas, projection-regional,
projection-mile and projection-earthlike.
fine-borders explicitly exercises adjoining claimed land and coastal fine-hex edges.

MODIFYING AND EXPANDING THE STANDALONE
-------------------------------------
The Core and Client projects remain independent of Civilization VII. Focused
partial-class modules share the existing authoritative Campaign/AnthroGame state;
existing public commands remain available; new queues and save-format migrations
extend the same state and command rules. There is no
service container or automatic plugin discovery to configure.

Core ownership (src\Anthro.Core):
  Campaign.cs                 Turn coordination and rolling history.
  CampaignSetup.cs            World creation and starting peoples/companies.
  CampaignDiagnostics.cs      Optional turn timing/allocation measurements.
  ActiveCivilization.cs       Atomic human/AI slot remapping, history and inherited council orders.
  AiPlanning.cs               Progression, diplomacy, settlement and unit phases.
  SettlementProduction.cs     Legacy production, completion and settlement economy.
  GamePacing.cs               Shared pace scaling, fractional costs/reserves and turn forecasts.
  ProductionQueue.cs          Waiting orders, editing and activation.
  MovementOrders.cs           Movement commands, routes and persistent targets.
  ResearchOrders.cs           Prerequisite-aware research queues and saved ordering.
  TurnReadiness.cs             Shared player/AI order checks and actionable blockers.
  SettlementDefense.cs        Founding, capture, defenses and placement rules.
  WorldSystems.cs             Persisted system DTOs and global system lifecycle.
  Exploration.cs              Sight, exploration and discovered contacts.
  Diplomacy.cs / TradeRoutes.cs Relations, proposals, capitals and trade paths.
  DiplomaticProposals.cs      Incoming offers, AI audiences and shared exploration charts.
  ResourceYields.cs / WorldEvents.cs Feature bonuses and disasters.
  WorldGeography.cs / WorldSystemsValidation.cs Generation and validation.
  Data\*.xml                  Existing civilization, research, unit and work catalogs.

Client ownership (src\Anthro.Client.Xna):
  AnthroGame.cs               MonoGame initialization, drawing lifecycle and disposal.
  CampaignSession.cs          Selection, turn/autoplay commands and history browsing.
  SwitchCivilizationFrontend.cs Existing-AI chooser, territory spotlight and control handoff.
  GameInput.cs                Modal, selection, frontend and world input handlers.
  Frontend.cs                 Navigation state and shared text helpers.
  FrontendPages.cs            One registration per screen: title, drawing, controls,
                              return destination and optional input/scroll handlers.
  SetupFrontend.cs / SettingsFrontend.cs New-game setup and preferences.
  MainMenuFrontend.cs / ReferenceFrontend.cs Main/pause menus and reference pages.
  SaveFrontend.cs             Save library, save/load and archiving.
  ClientAssets.cs             Icon loading, cropping and monochrome textures.
  CivilizationArt.cs          Civilization paintings, engraved emblems and homeland charts.
  CountrySeals.cs             Cached land-contained map emblem placement.
  MapRoads.cs / FineTerritory.cs Connected road curves and projected fine-hex borders.
  MapCamera.cs / MapRendering.cs Camera geometry and terrain/map drawing.
  InterfaceRendering.cs / UiDrawing.cs Controls, modals and shared drawing helpers.
  GlassUi.cs                  Shared glass theme, map markers and settlement labels.
  SmokeTests.cs               Bounded setup, input assertions and screenshot capture.

Adding a screen:
  1. Add its Screen enum value and a focused frontend module.
  2. Register its draw/control methods in CreateFrontendPages. Static information
     pages may omit controls; missing screen registrations fail explicitly.
  3. Supply Back for a nested page and EditInput/UpdateScrolling when needed.
     Reuse shared glass/icon/button helpers; do not duplicate dispatch branches.
  4. Extend a bounded smoke case for its real controls and return navigation.
     Navigation regression check:
       .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=frontend-pages

Adding gameplay:
  Extend the relevant XML catalog first when it expresses the new content. Put
  command legality and mutations in the owning Core module, then expose commands
  through the existing AvailableCommands/client groups. Keep player and AI actions
  on the same authoritative rules. Add save validation and focused strict checks
  for any new persisted state; retain old-save constructor defaults.
  Keep global-round ordering in Campaign.cs and AI ordering in AiPlanning.cs;
  do not add timing-sensitive callbacks or parallel nation processing.
  Run each strict console selector in a separate invocation; the runner selects
  one suite rather than combining selector arguments. Then run publish.ps1.

Refactor verification compared 20 exact seeded state snapshots across Training,
36-player Earthlike, 300-player Earthlike and 2500-player Full Scale campaigns.
The 40 expansion, 38 council and 7 projected-map checks pass independently.

COMMANDS, CONSTRUCTION AND DIPLOMACY
----------------------------------
Click a functional category heading to expand/collapse its orders. Unit and
settlement commands retain distinct layouts. Fixed Settlement Commands, Unit
Commands and Next Unit buttons replace context-switch rows. Production choices
append to a settlement's queue (maximum 32). Fractional work accrues each round;
completion subtracts only the completed cost, carrying excess into the next legal
order. Multiple funded items can finish in one resolution. Existing excess remains
banked while idle or blocked; entirely idle settlements do not earn new work.
The queue sits directly right of the movable settlement panel, with a slight
margin and no enclosing background. Its glass rows remove/reorder pending entries.
Queue estimates round the combined outstanding cost, accounting for carried work. Blocked
orders wait with an explicit chronicle explanation; Purchase completes current work.
Place Construction, or a queued order's Place button, selects owned land and an
optional one-mile parcel after zooming. At atlas scale, selection uses the tile
center; default placement uses the settlement center. Escape cancels placement.
Frontier changes explicitly reset invalid planned sites to the center.
Palisades and later Stone Walls add to the center's 100 base health; Watchtowers
defend their chosen tiles. Centers heal ten health each round and siege engines
deal double defensive damage. Capture requires exhausted center defenses and no
surviving unit of the settlement's owner on its center tile, including packed
units. Outlying and third-party units do not block the capture rule. Captured
centers restart at 25 health. Ranged combatants can bombard centers.
Cursor tile records include natural features, visible companies/cargo, population,
center health, buildings, districts, improvements, construction and disasters.
Hold right-click over a distant tile to preview a route; release to issue it.
Shift + right-click appends a waypoint (X + RB on a controller), up to 32 queued
destinations. Arrows include changing arrival-turn numbers, omitting turn one.
Roads, terrain, current movement and nearby supply support affect these estimates;
combat, changing borders or future orders can delay travel. Routes advance at
the beginning of subsequent turns and obey domains, occupancy and borders.
The end-turn seal stays clickable: it visits the first unordered company, idle
settlement or missing technology/civic research instead of advancing the month.
Each independent company must move, attack or rest, every settlement needs work,
and both councils need research whenever an eligible unlearned art exists.
Embarked companies follow their carriers; blocked/exhausted research is exempt.
AI councils satisfy the same requirements before and after their economy.
Negotiation opens a dedicated two-sided treaty screen: select specific units,
empty land tiles, settlements, technologies/civics or amounts of gold, knowledge,
culture, food and capital work. Unlocks share knowledge; carriers include cargo.
Built works travel with their settlement, not a separate tile concession.
DIVISIONS selects subregions, regions, subcontinents or continents using actual
world.Features memberships (including ocean members). A geographic term cedes
ALL of the offering/requested people's currently owned tiles and settlements
inside that division, never units, foreign holdings or unowned land/ocean.
Territory outside the division remains with its original owner even beside a
ceded settlement. Overlapping geographic/individual concessions are illegal.
Ownership and retained-settlement obligations are rechecked before ratification.
Each negotiation asset, draft, endeavor and courier row has a magnifying glass:
"Show this <item type> on the map". It minimizes the panel, focuses/selects the
target and outlines explored members; RETURN TO NEGOTIATION restores the draft
and submenu. Abstract yields/unlocks and treaty terms focus the relevant capital.
Negotiation tile rows no longer display XY coordinates.
Core contract: DealAsset.GeographicDivision is appended; DealItem.FeatureId
(optional, default "") identifies exactly one geographic MapFeature.Id.
Other asset fields must be zero/empty for divisions; FeatureId must be empty
for old assets. Existing asset enum numbers and world/save ownership formats
are unchanged; geographic deals resolve to ordinary tile/settlement exchanges.
The other council evaluates relative value, standing and military pressure.
Only acceptance transfers assets, with ownership, balances and prerequisites
validated first. Peace, Open Borders, alliance and trade can be negotiated together.
Endeavors include Sabotage Work, Assassinate Leader, Promote Disloyalty, Encourage
Trade, Support Emigration, Open Borders and Trade Maps. Covert attempts may fail after spending their
resources and worsening standing; confirmation shows this risk. Leader loss
causes five turns of council succession, reducing movement and production.
Cooperative trade support lasts ten turns; emigration transfers one household.
Open Borders grants mutual territorial passage at peace (25 gold, 5 culture).
Trade Maps exchanges explored terrain (20 gold, 5 culture), never unseen units.
Each AI has a seeded 12% chance each turn to try an available nearby cooperative
endeavor or treaty. Peace offers respect aggression and overlord obligations.
AI-to-AI audiences resolve through existing diplomatic rules. Offers to your
council await acceptance/refusal in Courier Offers; no resources or treaties
change before acceptance. Stale offers explain their invalidity and remain
declinable. Pending offers and sparse AI exploration persist in existing v4 saves.
All panel-close seals align inside their top-right corners. Research queues use
illuminated current-study cards and icon-rich waiting rows. Tooltip/description
body fonts rasterize at sixteenfold resolution with matching text measurement.
Circle artwork is alpha-cropped, aspect-fitted and centered with an inset.
One-mile terrain has denser small trees, peaks and ground details. Projected biome
boundaries derive from warped hex climate sampling rather than square bands;
this is visual interpolation, not newly sourced high-resolution climate evidence.
Only sourced geographic river linework is drawn, not straight gameplay-node links.
Council-toggle rendering/timer check (does not alter campaign saves):
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=autoplay
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=background-autoplay
The bounded check exercises both button states, timed turns, stopping and menu
interruption; it writes smoke-autoplay.png/txt in Local AppData.
The background check runs for 50 seconds without writing player saves and
requires at least two actual inactive-window turn advances. Additional rendering
checks include advanced-setup, saved-files, branches and branches-overview.
Map label/outline/seal rendering check:
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=cartography
It writes smoke-cartography.png/txt in Local AppData without changing saves.
Negotiation-control check:
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=oaths
It checks initially unselected, exclusive/removable submission terms and unpaid
concessions, then renders the shared negotiation scroll without changing saves.

EDITABLE XML CONTENT
--------------------
The Data folder beside the executable supplies the standalone's content.
Edit its XML and restart to import changes; no C# rebuild is needed for roster
names, stats, costs, bonuses or prerequisites. Keep the whole Data folder with
the executable. Missing files, malformed XML, duplicates and invalid references
fail explicitly rather than substituting hardcoded rosters. CONTENT_XML.txt
documents the files and schemas. XML content is not Civilization VII database XML.
The import keeps existing unit/progression/civilization IDs and authored datasets.
Removing or renaming definitions used by a save makes that save invalid.
Focused import, construction and existing strategic checks:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --content-checks --monthly-checks --strategic-checks --cartography-checks
Published municipal-order rendering/commission check (does not change saves):
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=construction
It constructs both buildings, both districts and their quarter through the
actual order scroll, then writes smoke-construction.png/txt in Local AppData.

Country names use modern Lato sans-serif, white one/two-line arched lettering
with a fading black shadow; other interface fonts remain unchanged.
The complete name shrinks to keep every glyph and its shadow within the civ's
visible owned land, including concave coasts and borders. Realms below four
visible land plots or 160 square screen pixels, or with no readable fit, omit
their names; partially viewport-clipped labels remain drawn. Their anchor stays
on the largest owned component, shifting into visible land if necessary.
Visible frontiers have inward-fading dark outlines in each realm's own color,
enabled by the Borders layer by default. Civilization seals choose pure black
or white, whichever has greater sRGB contrast against their territory.
Every historical kit has its own engraved emblem and painted scene. The scene
blends into a sepia papyrus homeland chart using the atlas's Gall-Peters projection,
framed by a pronounced inward black gradient vignette and an outward shadow.
Only new-game civilization selection includes the geographic half; diplomacy,
era-transition and command backgrounds show the painting alone. Charts have
no text, dates, pins or compass lettering; saturated fills emphasize territory.
132 state charts use the largest sourced Cliopatria reconstruction within their
kit's era; 19 cultural charts use dated or explicitly undated distributions.
The remaining 101 use bounded, coast-clipped best-guess homeland regions based
on documented centers and regional spans, hatched rather than asserted borders.
Historical sampling and these estimates do not establish an exact maximum.
Selection, diplomacy, council headers and
command panels reuse this artwork. Paintings and homeland charts each have an
eight-texture LRU cache; emblems load only when needed. Missing roster assets fail
explicitly rather than substituting unrelated paintings.
From Standalone, rebuild with python .\tools\prepare-historical-extents.py and
validate with the same command plus --validate. Source dates, names, licenses,
uncertainty and hashes accompany each extent; see HISTORICAL_GEOGRAPHY_SOURCES.txt
and Assets\Civilizations\Extents\NOTICE.txt. Original GIS stays outside publication;
runtime masks and metadata total less than 300 KB and load one chart at a time.
UI checks: historical-extent, cultural-extent and unavailable-extent.
Map emblems shrink or are omitted if their entire footprint cannot fit visible
owned land, including the projected coast. Political borders use the fine visual
hex lattice at close range and a bounded 640-pixel viewport raster farther out;
coastal water is excluded and gameplay ownership/movement tiles are unchanged.
Adjacent road tiles form continuous, wrapped curves with smooth two-road joins,
also visible in the close map. Unit, building, resource, wonder and disaster
marker visuals are half their previous size; unit/settlement circular markers
are reduced a further third (11 pixels after integer rounding). Picking stays usable.
Zoomed-out owned land receives the same opaque terrain/banner blend as closer
charts instead of multiplying a weak tint into the atlas texture.

Settlement councils open at the left margin, approximately one third of the
logical viewport wide, filling the space between the top controls and bottom
feed. Drag the title or lower-right grip to move/resize; the top reset seal
restores defaults. Inner production/detail panes and buttons follow the geometry.
Work, gold, knowledge, culture and food per turn remain visible; unrest suspends
their displayed yields just as it suspends the actual economy.
Production categories are darker glass rows with drawn disclosure chevrons,
never text-based [+]/[-] controls. Waiting orders share production-row styling
and have adjacent up/down/remove controls with validity explanations.
All construction/recruitment WORK requirements are twenty times the previous
discounted prices, on top of selected chronicle pace. Settlements gain flat +2
Work beyond existing yields. Research prices are unchanged. Commissions use remaining
work and still round up to whole coins. Save version 4 preserves fractional work
and research/movement queues. Version-1 reserves and every history snapshot
migrate without loss. Older newly research-locked construction is withdrawn with
a chronicle explanation; its gathered work remains available for another order.
Buildable and unlockable names omit parenthetical equipment/material qualifiers;
their IDs, attributes, costs and descriptive records remain unchanged.
Hover records use smaller lettering and content-sized glass panels. Tile records
include visible companies and founders, municipal works and their owners,
terrain, territorial ownership and recorded geographic memberships. Ctrl + wheel
scrolls long tile records without zooming; controller LB/RB do the same.
Settlement centers display health bars. Walls increase their maximum and current
health; centers recover ten health per round, including during unrest, without
supply attrition. Siege engines deal double defensive damage. Capture requires
zero center health and no surviving owner company on the center tile; outlying
garrisons do not block it. Older saves merge wall health into centers, including
each chronicle snapshot.
New-game eras use a scrollable dropdown. Advanced settings independently tune
disaster frequency, disaster damage and AI aggression; Low/Medium/High/VeryHigh
use 0.5/1/2/4 strength, with normal settings preserving previous behavior.
Peace proposals require an ongoing war. Treaty councils can negotiate peace,
either party's submission and joining a named third-party war; invalid terms
are disabled with explanations and revalidated before any transfer.
All three font families rasterize at eight times their logical size and menus/
HUD render on double-resolution surfaces, retaining logical sizing, wrapping,
clipping and input coordinates.
Selected unit/settlement names use larger illuminated title lettering. Settlement,
disaster and municipal labels remain flat and confined to their own map tile;
placed works are not repeated beside their settlement's center.
Tech/civic queues include eligible unlearned prerequisites, highlight the current
art, promote the next order after completion and support dependency-safe removal.
Trees use spaced dependency layers, rounded orthogonal links and an initial focus
on the current branch; Fit Tree reveals the full chart. Current-era founding
research layers require study, while Brawlers, Settlers and Food Shipments remain
available before research. Other designs/policies require their research. Commons/Exchange
Districts require Reciprocal Labor/Council Fires, Civic Quarters Village Compacts,
and Stone Walls Masonry, in addition to their municipal prerequisites.
Strict order checks:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --order-checks
New bounded UI modes: end-turn-focus, movement-hold and movement-queue.
Every kit has 64 settlement names (16,128 total), preserving its curated capital.
Ordinary names are selected with campaign-seeded randomness and avoid names
already used anywhere on the chart. Duplicate-kit capitals are randomized too;
exhausted pools receive unique in-world variants. The names include 1,803
source-derived labels and 14,325 explicitly fictional offshoots, not invented
archaeological claims. See SETTLEMENT_NAME_SOURCES.txt; verify with
python .\tools\expand-settlement-names.py --check and --settlement-naming-checks.

PLAY
----
Startup presents an engraved placeholder Studio Name seal, then the handwritten
Anthroprocenia title, each fading in and out before the main menu. Click, Enter,
Space or Escape starts the current splash's fade-out early. These play once per
launch; bounded --smoke-test runs skip them.
The glass main menu offers Resume, New Game, Load Game, Tutorial / Field Guide,
Legends / Chronicles, Options, Additional Content, Credits and Exit.
There is deliberately no multiplayer UI or functionality.
Resume uses the in-memory chronicle if present, otherwise the latest save.
The load library includes the latest save, previous save and separate archives.
Legends is a local chronicle ledger, not an account-based progression system.
Additional Content lists bundled content; it is not an add-on loader/storefront.

NEW GAME AND GEOGRAPHY
---------------------
Choose a starting era and civilization, inspect its kit, select a chart and seed,
then Begin Chronicle. Changing an era resets the civilization selection.
1:1 Scale Earth is selected by default, with 300 starting peoples. Map choices
are Randomized, 1:2 Scale Earth and 1:1 Scale Earth. Selected choices have
highlighted glass and a corner seal, not a > text marker.
Each new visit to New Game generates a fresh
seed; returning from its advanced/civilization pages preserves an edited seed.
All visibility layers and both grids default to selected. Explicitly saved
visibility choices remain honored; Restore Layer Defaults selects every layer.
Fog of war is enabled by default and belongs to the chronicle, not the visibility
menu. Change it in the Advanced Options popup before beginning a new chronicle.
Closing that popup preserves the chosen chart, seed and all advanced choices.
All nine requested eras and 252 separately selectable civilization entries are
present; the repeated Lithuanians in Early Medieval are listed once.
The user's spellings are retained. See CIVILIZATION_KITS.txt for every kit.

Earthlike is seeded, with Small (128 x 128), Standard (192 x 128) and Large (249 x 249)
sizes. Ocean meridians prevent Old/New World land connections, including wrapping.
Half-Scale is the renamed 128 x 128 Colossal Earth geographic atlas.
Full Scale is 249 x 249, independently rasterized from the source land/lake
polygons, not an enlarged 128 x 128 mask. Seeds do not alter fixed Earth geography.
Both Earth charts have real geographic coastline/lake-shore/river linework drawn
over their terrain. This is public-domain vector geography, not satellite photos.
Rivers are currently visual decorations, not the complete native navigation,
crossing, adjacency and yield rules. Mountains still use the prototype rough-
terrain movement rule. Passive resources and six natural wonders now contribute
bounded settlement yields; this is not the complete native feature catalog.

Every map uses the Gall-Peters equal-area projection: sine latitude, linear
longitude, standard parallels at 45 degrees and full-world aspect ratio pi/2.
This intentionally stretches the displayed hexes to preserve the projection;
it does not relabel a square Lambert map as Peters. North is at the top.
All 252 kits have explicit historical homeland anchors. New peoples use
the selected era's curated roster, with an explicit, bounded cross-reference to
additional regional peoples for selected kits. Early Ancient begins in 4400 BCE.
Yangshao, Hongshan, Hemudu, Mehrgarh and Badarian identities complement the
opening roster; later associations include Samnites, Umbrians, Nervii,
Marcomanni, Quadi and six Andean peoples. These are cultural/regional associations,
not claims of exclusive ancestry or that every opening name existed in 4400 BCE.
Repeated kits retain their historical identity, but country names are unique.
Primary representatives are placed first,
then repeated kits, on the nearest unoccupied projected land at least three
hexes apart. Dense homelands and missing small islands can shift starts.
Earthlike applies these geographic target positions to its generated land.
Legacy related peoples retain their identities and attested settlement sites
when loaded. Auxiliary identities outside the explicit era/kit cross-reference
are not eligible for new spawns.
Archaeological category words such as Culture and Tradition are omitted from
displayed people names. See HISTORICAL_GEOGRAPHY_SOURCES.txt for chronology and
interpretive caveats.
Human exploration and current sight now govern the default fog layer.

New campaigns have 2500 active peoples: you command the gold banners and 2499
opponents are AI-controlled. Kits repeat where an era has fewer than 2500 entries.
Every people begins with a Founder and Guard, NOT a pre-founded settlement.
Found your first hold to use your civilization's curated historical name list.
The 252 era-qualified settlement lists contain 9,072 entries, 36 per list.
Attested names lead; clearly documented fictional regional offshoots complete
the lists where historical evidence is insufficient. Previously used
names are skipped across the whole chronicle; exhausted lists use an ordinal
suffix to distinguish new holds rather than silently recycling a name.
Capitals and major settlements lead where attested; archaeological centers are
explicitly distinguished from invented capitals in SETTLEMENT_NAME_SOURCES.txt.
Loading older saves repairs duplicate settlement names in ID order.
Civilizations with settlements use their oldest settlement's name, including
subjects. Northern/Southern/Eastern/Western qualifiers resolve collisions.
Before founding, ethnic names and historical settlement-name alternatives keep
every civilization distinct. Ordinal suffixes are reserved for exhausted options.

Left-click a company icon or hold to open its order scroll. Switch between stacked
companies and the settlement with the scroll's selector buttons. Available legal
orders appear in a compact monochrome tactical panel on the left. Unit Commands groups
movement, combat, transport, founding/works, supply/repair and records.
The separate two-column Settlement Commands window has Founder, land/naval/air/civilian
recruitment, heritage, building/district/quarter and record groups. Its production
summary and fixed Purchase button sit outside the scrolling list. Top-right icon
buttons beside the centered red X switch between settlement and unit commands.
The unit's own name, icon and combat/movement values appear in its header.
Unit equipment/cargo/supply records and settlement works stay in dedicated,
independently scrollable detail panes; they no longer require chronicle messages.
Production categories expand/collapse; choices and queue entries show current-rate
turn estimates, with work costs in tooltips. Display labels omit era/origin prefixes
without changing catalog IDs or saved names.
Only currently legal options and nonempty groups appear. Its draggable,
clickable full-height vertical scrollbar smoothly reveals longer order lists. Its content
slides continuously, including partially visible rows, rather than turning pages.
The map remains interactive
outside the panel; arrow-key panning also works while pointing at it.
Return/close controls are red X seals in the top-right corner of their panels.
Hover any tile for a cursor-side terrain, movement, ownership, feature and hold
record; uncharted tiles conceal their contents and unseen companies are omitted.
Persons estimates your own population: 1,000 persons per settlement population
point, food-driven growth progress, and health times ten for every owned unit.
Packed units count once; foreign and subject populations are excluded.
This is a coarse population estimate, not a demographic census or world civ count.
Arched map glyphs are rasterized at six times their logical font size and sampled
linearly; their placement and territory-fit rules are unchanged. Settlement names
remain flat and separate, with a star for each people's oldest settlement.
Settlement/unit map icons are translucent monochromatic engraved glass markers.
Earth coastlines and lakes are sampled on a separate 24,900 x 24,900 projected
visual hex lattice, nominally one mile across flats. Gameplay remains 249 x 249
on Full Scale (128 x 128 on Half-Scale): movement, ownership, founding, saves and
selection use the original tiles, even where the fine shoreline differs.
The sparse geography occupies about 3.7 MB, not 620 million allocated tiles.
Distant views blend coverage; regional views cache a bounded terrain raster;
close zoom reveals individual one-mile hexes. Earthlike uses these real-Earth
visuals too, while retaining its generated gameplay landmasses and movement rules;
rectangular charts preserve their original picking geometry. Training is unchanged.
Natural Earth 1:50m source generalization is not survey-accurate one-mile evidence;
Gall-Peters projected spacing is not uniform ground distance at every latitude.
Advanced New Game includes a fine-grained 2-2500 player slider with an exact-count
textbox, count presets and Founder-only
starts even with two players. The default Large Earthlike chart supports the
2500-player maximum; crowded smaller charts report a request for a larger map.
Save and Load use dedicated file-selection screens;
Save As names files, and overwrites/loads require confirmation.
Research or Pause > All Eras / Trees opens one zoomable, pannable canvas containing
all civilizations, technologies, civics, units and governments across nine eras.
Click a node to highlight all ancestors/descendants; Italic Lineage highlights the
recorded Italics-to-Latins-to-Romans branches. Wheel or +/- zooms, right-drag/arrows
pan, Fit All frames the catalog, and Focus Path frames the highlighted lineage.
Connections have wider spacing, thicker shadowed orthogonal paths and rounded
bends. Individual research and lineage charts also support wheel zoom and
right-drag pan. Recorded cultural/political branches restrict succession for
both players and AI; they are not claims of exclusive ethnic ancestry.
Right-click an adjacent legal tile to move or attack.
Land companies cannot cross water unaided; typed boats and aircraft have their
own domains, and transports can load/unload eligible companies. Forests and hills
cost two movement for land companies.
The world wraps horizontally; the two display edges are adjacent.
Conquer the rival holds to prevail.

SUBJUGATION AND FIELD LOGISTICS
------------------------------
New non-training campaigns begin at peace without allocating every possible
pairwise treaty. Legacy saves preserve their existing war/peace rules.
Open Borders is a negotiable diplomatic action granting mutual peaceful passage.
Closed peaceful frontiers block movement and landing; declared war permits
invasion and revokes the accord. Alliances and submission retain mutual passage.
The diplomatic council lists only peoples encountered through your sight, and
contact survives losing sight and save/load. Two-player training fixtures retain
their legacy hostile opening for compatibility with existing acceptance checks.
AI companies vary their legal exploration directions deterministically by seed
and month, avoiding immediate backtracking where possible. Rulers prioritize
Founders up to the existing three-hold limit and commission them when affordable.
Coastal rulers recruit and commission hulls without waiting for a naval threat,
maintain Founder recruitment toward available slots, even during military work.
Boats rendezvous with passengers and seek reachable coasts on another connected
landmass; Founders land only where a legal colony can be established. Two turns
between voyages prevent immediate reboarding. Rulers seek peace after five
turns of war and avoid submission oaths that would import another ruler's wars,
and seek nearby submission audiences
every five months. Terrain, capacity, audience and refusal rules still apply.

Open a foreign council and NEGOTIATE SUBMISSION. Neither ruler may already have
an overlord, a submitting ruler cannot have subjects, and both need holds.
Select THEIR SUBMISSION or OUR SUBMISSION (initially neither is selected), choose
the gold offered, then PROPOSE OATH. Refusal is real and starts a five-turn
audience cooldown; concessions are paid only after acceptance.
Accepted submission preserves both realms' holdings and control, establishes
peace and mutual passage, and obliges subjects to join legal overlord wars.
Subjects grant the overlord 5% of positive Gold, Science, Culture, Food and Work,
without losing those yields. Fractional tribute receipts survive saves; food/work
go to the overlord's oldest surviving hold. Influence/Happiness and native
endeavor negotiation are not represented by the standalone economy.
An overlord may RELEASE SUBJECT with confirmation, retaining treaties.
Subjects open DEMAND INDEPENDENCE, with a bound release term and an optional
concession. Submitting requires confirmation: refusal attempts independence war.
If alliances or the diplomatic ledger block war, the oath remains and an explicit
error explains the refusal. Canceling the audience never declares war.
Subject country colors follow their overlord; release restores independent colors.

All controlled naval hulls carry separate military/civilian allowances, scaling
from one to six by era. Land units, including Founders, cannot enter water alone.
BOARD and LAND orders preserve passenger identities and legal terrain placement;
packed passengers cannot act independently. A Supply Line may board a ship with
its own cargo, following the outer ship's position without projecting a radius.
Cargo records show the same military/civilian classification used by boarding.

Recruit Supply Lines and Food Shipments after the opening foundation research.
A deployed Supply Line projects packed support within one hex; selecting it
traces the outer edge of that radius. Packed caravans add movement, and packed
recon/real settling companies add movement and sight, once per category.
Food protects friendly companies within one hex, loose or aboard a carrier.
It has finite health: outside friendly/allied/open-access territory, provisions
lose 5-25 health monthly, including the first round, then absorb army attrition
in company-ID order. Unsupplied companies lose 10-25 health after first-round
grace. Empty Supply Lines do not prevent losses. Packed Weapons Shipments spend
health equal to confirmed combat damage, capped against overkill and remaining
provisions. Packed Food adds a nonstacking +2 attack aura to a deployed line.
Company records report supply, cargo, actual recruitment prices and carrier.
Coarse territory uses the nearest hold within two hexes; pillaged undefended
ground loses protection. AI loading, landing and escort orders are bounded local
decisions, not full amphibious-invasion planning. Full commander promotion trees,
ammunition/shock/missionary modifiers and the native diplomacy engine are not
implemented; WORLD_SYSTEMS.txt and UNIT_ROSTER.txt give the precise limits.

Select your settlement and choose Guard, Founder, Granary, Market or an unlocked
typed company from the scrolling recruitment list.
XML-defined municipal work appears in the same ornate order scroll, with actual
work costs and effects. A Granary permits a Commons District (+1 food, +1 work);
a Market permits an Exchange District (+1 gold, +1 knowledge). Both districts
permit a Civic Quarter (+1 food, +1 gold, +1 work). These new municipal definitions
live in Construction.xml; each can be built once per hold, persists through
conquest/saves, contributes real yields and appears in street-level townscapes.
Districts and quarters are settlement improvements, not separate hex-placement
or adjacency systems. Their costs use the existing fourfold construction scale
and monthly work accumulation; commissioning spends the actual remaining price.
Production accumulates on ending turns. Commission spends gold to finish work.
Every settlement receives two additional Work each turn, beyond its existing
monthly-scaled population, research and municipal yield. Unrest still halts work.
All construction/recruitment work now costs twenty times the earlier discounted
prices; research costs do not change. The underlying fourfold ordinary/eightfold
Settler baselines and settlement-count escalation remain, with a one-fifth work
scale instead of one-hundredth. Road construction gold also increases twentyfold.
Initial starting Settlers remain free. Settlers require population two and found
at least three hexes from other holds. Legacy Guard/Founder displays are Brawler/Settler;
Brawlers and Food Shipments are available before their first research completes.
The current prototype permits three settlements per civilization.
Granaries improve food and Markets improve gold. Open KNOWLEDGE / UNLOCKS or the
council menu to choose research and inspect branching technology, civic,
civilization, equipment and government trees. Government / Policies enacts a
legal government and civic-policy draft together, once per turn.
See PROGRESSION.txt for research costs, prerequisites, policy slots and equipment.
The requested ten-step subject chains span nine eras, with their final two steps
in the last era. The five trees contain 695 nodes: 121 technologies, 65 civics,
252 civilizations, 221 typed units plus 18 legacy equipment unlocks, and 18
governments. Cross-tree prerequisites and AND/OR groups are enforced; New World
variants use the civilization/related people's historical geographic identity.
Selecting a civilization tree entry opens a scrollable predecessor/successor
graph with 222 curated cultural/political links, not index-based substitutions
or claims of exclusive biological descent. See CIVILIZATION_LINEAGES.txt.
UNIT_ROSTER.txt describes the 219 era-roster types plus Supply Lines and Food Shipments, with original prototype
stats/effects: ranged fire, anti-mounted and siege bonuses, land/coastal/ocean/
air movement, transport loading, separate troop/supply holds, reconnaissance,
builders/repair, pillaging and consumable material/tool/weapon shipments.
Companies retain their actual type through production and save/load. Ships need
a legal water/river launch and loaded companies do not act independently.
AI recruits and orders unlocked types. These are not full native aircraft
missions, submarine stealth, individual goods markets or
complete native logistics parity; exact limitations are documented.
Settlement growth increases population. Companies in friendly settlements heal.
Captured settlements have three owner economy steps of unrest; purchases are
blocked until unrest ends. Guards fight and retaliate; Founders cannot attack.

NINE ERAS AND CIVILIZATION KITS
------------------------------
Early Ancient:        4200 BC - 2800 BC
Late Ancient:         2800 BC - 1600 BC
Early Classical:      1600 BC -  450 BC
Late Classical:        450 BC -  650 AD
Early Medieval:        650 AD - 1350 AD
Late Medieval:        1350 AD - 1650 AD
Early Modern:        1650 AD - 1825 AD
Late Modern:         1825 AD - 1925 AD
Early Contemporary:  1925 AD - 1975 AD

The successor era owns its shared boundary date. There is no displayed year zero.
The opening menus offer x1, x4, x12, x24, x36, x48 and x60 chronicle pace.
Each turn advances that many months, including after 1975 in the final era,
so an era takes approximately 1/speed as many turns (rounded at its boundary).
Construction, recruitment, equipment, research and road costs scale by the same
factor. Construction and research preserve fractional costs and remaining
reserves using fixed-point accounting; gold rounds up to whole coins.
x1 is the default for new and
older saves; selected pace persists through saves and history.
Production uses a middle ground between annual output and preserving the old
historical build times: divide each settlement's former work yield by
12 * round(sqrt(former years per turn)). The nine era divisors are
84, 72, 72, 72, 60, 36, 24, 24 and 12. Fractional work accumulates exactly,
survives save/load. Production and queue records show estimated turns at the
current work rate, including earlier queued orders and unrest. Hover over the
work summary or a queued order for accumulated/required work and rate.
Technology and civic records show estimated turns; hover for their cost,
current reserves and income. No-income research reports NO YIELD. Forecasts
cannot anticipate growth, new bonuses, trade, tribute or blocked arrival tiles.
Older saves without months resume in January, with zero fractional work.
At a new era, choose only a recorded successor of your current civilization;
ordinary orders wait when an eligible choice exists. AI uses the same branches.
When no successor is recorded in that era, retain the current people until a
later eligible branch appears; never substitute an unrelated civilization.
For example, Romans persist through the gap before Franks, Byzantines and Papacy.
Settlements, built heritage buildings, recruited companies and history persist.
The predecessor's named tradition becomes a permanent inherited bonus.

XINPUT / GAMEPAD
Left stick moves a virtual cursor; D-pad moves it finely. A selects or holds to
drag; X sets movement/attack targets; Y opens selected unit/settlement commands.
B backs out or cancels; Start pauses/resumes; View opens controller help.
Right stick pans the map and tree screens, triggers zoom, shoulders scroll.
Player-count, signed seed and save-name fields open an on-screen keyboard.
Confirmations use A to accept and B to decline. All existing mouse-driven
menus, diplomacy, queues and parcel placement remain accessible by cursor.
Mouse/keyboard input takes control immediately; controller loss is reported and
does not strand a keyboard overlay. Controller smoke checks use synthetic
MonoGame states, not a guarantee of validation with physical XInput hardware.

Each kit has a named active ability, unique Guard replacement, buildable heritage
building and inherited tradition with working yield/combat/healing/cost bonuses.
Raise HERITAGE BUILDING in a selected settlement and finish it with production
or commissioning. Its named bonuses apply after construction, including after
succession or capture. Each particular heritage building can be built once per
settlement. Existing companies retain their original unique-unit identity.
These are supported, historically themed prototype adaptations, not wholesale
native modifier translations or a complete native unit/building rules catalog.

CONTROLS
--------
Space        End turn, let the AI act, and autosave.
Autoplay     Beside End Turn, AUTOPLAY toggles AI autoplay for
             your own people and advances one month per second. Its highlighted
             STOP AUTOPLAY state stops autoplay when clicked again. Opening a
             menu/order scroll, browsing history, help,
             succession, victory or an error stops autoplay. Switching to another
             window does not stop playback. It is off on load.
F            Found a settlement with the selected Founder.
F5           Save the current campaign.
F9           Load the saved campaign.
[ and ]      Browse retained end-turn history; historical views are read-only.
Present      Resume the live world.
Middle drag  Pan.
Arrow keys   Pan (diagonal movement keeps the same speed).
Mouse wheel  Zoom.
Townscapes   Continue zooming through 10-mile, 1-mile, 500-foot, 50-foot and
             5-foot hex grids. WALK THE STREETS focuses a selected settlement.
Home         Fit the atlas height; FOCUS COMPANY returns to your selected company.
Tab          Hide or restore map controls.
F1           Help.
N            Open New Game setup; starting confirms replacement of unsaved play.
Escape       Open the council menu; Escape again resumes.
Y / N        Confirm or cancel a prompt.

The map fills the viewport. Round engraved seals open trees, government,
diplomacy, Chronicle and visibility panels over a dark transparent backdrop.
Pause uses the same overlay presentation. No permanent sidebar or Chronicle
column blocks the atlas. All former previous/next navigation buttons have
clickable, draggable scrollbars, including the Chronicle's time position.
Vertical lists use full-height right-side tracks; horizontal lineage branches
and era/time selectors use full-width horizontal tracks. Wheel/track changes ease smoothly; dragging
moves content and its thumb together without page snapping. Clipped rows cannot
receive clicks outside their visible window. Era/time choices remain discrete
historical selections, with smoothly animated handles.
Hover any button, including an unavailable one, to read its purpose and available
requirements in a compact fading glass tooltip.
The most recent 40 end-turn snapshots are retained as a rolling Chronicle window.
The council menu can save, archive a separate copy, load, open setup/options/help,
return to the main menu or quit. Main Menu keeps the current campaign in memory.
Options retain autosave, fullscreen, VSync, grid, high contrast and field-guide
preferences. Resize the window to change its windowed dimensions.
Diplomatic councils support deterministic peace/alliance/trade/war proposals;
trade corridors earn gold and seeded disasters have actual bounded effects.
All 43 native visibility categories have original prototype backing, including
geographic names, fog, resources/wonders, relations, trails and townscape layers.
These are not full native diplomacy, geographic or disaster simulations:
fog is human-only, routes/geography are approximate and crowds are decorative.
See WORLD_SYSTEMS.txt. Supplied music/effects now play; 3D scenes remain disabled examples.

EXPANDED HEX TOWNSCAPES
----------------------
Fixed finer sizes measure across the flats of regular logical hexagons; Peters
display stretching is retained. The nominal parent distance depends on map
width (about 100 miles at 249 columns, 195 miles at 128 columns), not a universal
100-mile parent on every map. Distances are nominal chart scales, not an exact
local geodetic survey at every latitude.
Each finer grid appears when its preceding hex occupies most of the viewport.
Zoom alone enters the townscape; there is no separate Walk the Streets order.
Approaching a visible settlement gently centers its land, then an actual hearth
as street level approaches. Manual panning cancels this assistance. Elsewhere,
zoom remains pointer-anchored. Mouse-wheel travel uses its full tick distance.
Only visible cells are generated. Double-precision world coordinates and
camera-relative rendering preserve five-foot detail without allocating an
entire planet of child tiles. All grids use whole hexagons; since a regular
hexagon cannot be exactly partitioned ten-across into smaller regular hexagons,
grids are continuous and parent ownership is sampled at cell centers.
Actual settlement population, constructed Granaries/Markets/heritage buildings
and roads supply the readonly townscape. Buildings, streets and walkers stay
hidden until street-level (50-foot or 5-foot) detail, not distant atlas views.
Zoom reveals buildings, streets,
decorations and population-derived walkers. Clicking a building opens its
settlement orders. Detail-grid visibility is independent of the atlas grid.
This does not add microtile construction, individual family simulation or
five-foot military pathfinding; authoritative turns remain on the strategic
grid. See SUBTILE_TOWNSCAPES.txt for geometry and population-model limits.

Visible ocean/coastal water and the space beyond the chart share a uniform blue;
water has no tile variation, wave marks or hex-grid ink. Fog still hides unknown
lands. Horizontal panning wraps seamlessly across the date line. Zooming out
stops exactly where the map fills the viewport height; vertical panning never
exposes space beyond either pole, including at street level.
Territory uses a substantially stronger faction-color wash. Political edges
fade inward in darker shades of the same faction color, without orange
war-front strokes. Unexplored-footprint shading is a subtle land wash, not black hex outlines.
Country names anchor within connected visible territory, including across the
date line. Lettering can condense, spread, rotate with the realm and occupy two
large arched lines. Lettering no longer vanishes because individual glyphs cross
a border or the viewport edge. Very small territories are the only size-based
exception; fog and explicit map-layer settings still apply.

SAVES AND DIAGNOSTICS
--------------------
%LOCALAPPDATA%\AnthroproceniaStandalone\campaign.json
The previous save is retained as campaign.json.bak when replaced.
Separate named copies live in the Archives subfolder; settings live in settings.json.
Large maps have a 192 MiB save-file ceiling. They need more memory/disk space.
Load errors appear in the interface and leave the current campaign unchanged.
Save/load does not read or overwrite Civilization VII files.
Fatal errors are recorded in the same folder's crash.log.

Bounded render check, exits automatically after rendering:
    Anthroprocenia.exe --smoke-test
It writes smoke-test.png and smoke-test.txt in that diagnostics directory.
It does not save a campaign.
Use --smoke-view=setup, earthlike, half-scale or full-scale together with
--smoke-test to render those screens/maps instead. Each writes its own image.

STYLE AND ORIGINAL ICONS
-----------------------
All active interface text uses bundled, OFL-licensed Kalam handwriting or
Uncial Antiqua headings. Rounded translucent glass panels, subtle edge lighting,
light shadowed text and original engraved icons form the interface.
The two dominant colors are dark slate and pale lettering. This changes
presentation only; map buildings, streets and terrain keep their world geometry.
Faction and terrain colors remain distinct to convey map ownership/geography.
Menus, selection panels and map controls use subtle 160 ms fade/slide/zoom
entrances and 120 ms exits. Outgoing surfaces fade independently; pointer hit
testing follows the animated position. Hover lighting and notices ease too.
Sixteen replacement symbols cover the prototype units/buildings/research,
civic, leaders, civilizations, gold, history, diplomacy and map concepts.
This is not yet a replacement art catalog for every Civ VII definition.
See ASSET_NOTICES.txt and FEATURE_PARITY.txt.
The executable, title bar and taskbar use the main-menu compass with transparent
backgrounds, not the default framework icon. The SDL bitmap preserves alpha
through explicit 32-bit bitfields. Rebuild its ICO/BMP from world.png:
    python .\Standalone\tools\prepare-art.py

MAIN MENU AND UNIT ORDERS
-------------------------
The distinct main menu retains its centered ornate title and nine centered rows.
Icons and labels use fixed left-aligned columns across all rows; pause and
new-game screens retain their separate layouts.
The papyrus Earth backdrop uses the same Gall-Peters projection and
land coverage as the chart. Continuous geographic subregion outlines follow
one-mile shared hex edges; a sparse boundary band avoids a planet-sized mesh.
Outlines and names use the shared in-game region/subregion memberships, with
the same subregion precedence as the atlas. Separate island areas are not added.
The main-menu presentation uses the same complete hierarchy as the atlas.
Every land and ocean tile has one subregion, region, subcontinent and continent.
Each child belongs wholly to its parent. Historical geographic names are retained
and supplemented with names such as Laurentia, Sarmatia, Transoxiana and named
ocean sectors. River banks, highlands and coastlines guide a deterministic
least-cost geographic partition, rather than rectangular coordinate cutoffs.
These divisions are geographic approximations, not dated political borders.
Old archives gain this hierarchy without changing their political ownership.
Civilization selection highlights each territorial/cultural extent in that
civilization's primary color; other land is shadowed and oceans stay unchanged.
The same primary colors tint in-game territory, regardless of player slot.
Rome/Italic predecessors use deep purple; Britain/Celtic predecessors pale red;
Netherlands/Germanic predecessors orange; Aztec/Nahua and Chinese/Xia lines green.
Other kits inherit a recorded predecessor's color or receive a stable palette
color. Explicit family choices take precedence at shared cultural branches;
colors are visual identities, not claims of exclusive descent. Alliance coloring
still affects shared banners, but does not replace each civilization's territory tint.
Paper fibers, sepia coasts and a strong vignette keep the ornate controls readable.
Only in-game region/subregion names are added: translucent off-white sepia,
soft black gradient backdrops, rotated fitted lettering, uniform text height and
tracking. Region text stays within its footprint. Map names are drawn underneath
the vignette/central gradient, while title/options remain above it.
Occupied label bounds never overlap; unfittable names are reported.
Move opens a persistent path preview, confirmed by left- or right-clicking a tile;
Escape cancels it. Ordinary right-button hold/release movement is also retained.
The world seal focuses the capital instead of the first company.
Sleep rests each month until another valid action. Alert rests until a hostile
unpacked company approaches within sight or two tiles, whichever reaches farther.
Both are saved standing orders and satisfy turn readiness without spending
remaining movement early. New actions use unspent movement, never restore it.
Confirmation panels use ornate clickable Confirm and Cancel controls, without
keyboard-only instructions. Existing keyboard/controller shortcuts remain usable.

OPTIONAL COMMENTED-OUT 3D CODE
-------------------------------------
Source: src\Anthro.Client.Xna\OptionalPresentation.cs
This contains the disabled rigid 3D leader and courtyard/background example.
The independent active music/effects system is in OptionalAudio.cs.

Read each instruction comment. Remove only the surrounding delimiters of the
CODE block, not the explanatory comment, then uncomment its call sites in
AnthroGame.cs. Missing/incompatible enabled assets fail explicitly.
Do not enable these examples until matching built assets are supplied.

Expected compiled model assets:
    Content\Models\Leaders\Aurelian\leader.xnb
    Content\Models\LeaderBackgrounds\Aurelian\courtyard.xnb
Include every compiled texture/material dependency.
Use original/licensed FBX source models compiled through the matching MonoGame
content pipeline with BasicEffect-compatible materials. This example does not
implement skeletal animation, a model editor or diplomacy-screen navigation.
The optional scene overlays the map area until a proper scene condition is added.

CENTRALIZED AUDIO
-------------------------
Assets\AudioCatalog.json is the single source of truth mapping cues to folders.
OptionalAudio.cs contains the active playback/routing logic.
Source recordings live in sound\music and sound\sfx. Prepare them locally:
    python -m pip install -r .\Standalone\tools\requirements-audio.txt
    python .\Standalone\tools\prepare-audio.py
The converter preserves sources, produces 44.1-kHz stereo PCM16 WAV effects and
Ogg Vorbis streaming music, and skips unchanged output. Publishing invokes it.
MainMenuMusic starts at the beginning of content initialization, before the
Second Best Games splash and artwork loading, stays
through setup/loading, and switches only when the map first appears. Campaign
overlays keep their score. Add optional later-era recordings in the sound\music
era folders to select them automatically. Loose files named <Era>EraMusic* or
<Era>EraBgMusic* are also assigned to their era. The supplied Early Ancient,
Late Ancient and Late Classical recordings are included; other eras use the
Early Ancient playlist
with an explicit diagnostic. War/peace share their era score
without restarting it merely because diplomatic relations change.
MajorClick is used for button activation; MinorClick for entering enabled controls;
PanelOpenCloseWhoosh for screens and modal/selection panels. Catalog aliases reuse
the same loaded clips rather than duplicating recordings.
The published Content\Audio tree is created from that same catalog, not a second
hard-coded list. Add future cue names/folders there and corresponding enum cues.
Paths are relative to Content beside the executable.

The DesktopGL player streams prepared Ogg files directly and loads PCM effects.
Music tracks play in filename order and loop within the requested scene folder.
Effects rotate through their folder's filename-ordered variations.
Highlight plays on entering a different enabled control, not every frame.
Click hooks are beside button activation. Modal observers cover keyboard and
selection-driven changes too; drag and scrolling cues follow input, not animation
frames. Repeated scroll/pan/zoom/text cues are limited to one per 80 milliseconds.
Button, panel and music hooks are active; additional event hooks remain optional.
Menu/war/peace routing is centralized in UpdateOptionalAudio/SetScene.
Music uses actual hostility, including concluded peace and alliances, and stays
with the current campaign context while its menus are open.
Missing/empty/invalid enabled folders or assets fail explicitly.
The supplied recordings are included in prepared form; no 3D models are included.
See AUDIO_AND_3D.txt and convert-audio.bat for input folders and the short guide.

Check enabled example compilation without modifying active sources:
    powershell -NoProfile -ExecutionPolicy Bypass -File .\Standalone\tools\check-optional-code.ps1

NEXT WORK
---------
See FEATURE_PARITY.txt and the root STANDALONE_XNA_MIGRATION_GUIDE.txt.
The eventual parity target is Civ VII with Anthroprocenia installed, using
original replacement art and the standalone glass interface.
Do not describe this vertical slice as that completed target.
