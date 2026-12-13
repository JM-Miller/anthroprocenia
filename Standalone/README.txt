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

The script runs the independent campaign checks and compile-checks the disabled
3D/music examples, then publishes a self-contained executable and documentation.
It does not install or change Civilization VII.
Focused monthly-calendar, production and autoplay checks:
    dotnet run --project .\Standalone\tests\Anthro.Core.Tests -c Release -- --monthly-checks
Council-toggle rendering/timer check (does not alter campaign saves):
    .\Standalone\dist\win-x64\Anthroprocenia.exe --smoke-test --smoke-view=autoplay
The bounded check exercises both button states, timed turns, stopping and menu
interruption; it writes smoke-autoplay.png/txt in Local AppData.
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
All 252 kits have explicit historical homeland anchors. New peoples use only
the selected era's curated roster. Repeated kits receive unique geographic
qualifiers derived from their placed homelands. Primary representatives are placed first,
then repeated kits, on the nearest unoccupied projected land at least three
hexes apart. Dense homelands and missing small islands can shift starts.
Earthlike applies these geographic target positions to its generated land.
Legacy related peoples retain their identities and attested settlement sites
when loaded. Undated auxiliary identities are not eligible for new spawns.
Archaeological category words such as Culture and Tradition are omitted from
displayed people names. See HISTORICAL_GEOGRAPHY_SOURCES.txt for chronology and
interpretive caveats.
Human exploration and current sight now govern the default fog layer.

New campaigns have 300 active peoples: you command the gold banners and 299
opponents are AI-controlled. Kits repeat where an era has fewer than 300 entries.
Every people begins with a Founder and Guard, NOT a pre-founded settlement.
Found your first hold to use your civilization's curated historical name list.
Capitals and major settlements lead where attested; archaeological centers are
explicitly distinguished from invented capitals in SETTLEMENT_NAME_SOURCES.txt.

Left-click a company icon or hold to open its order scroll. Switch between stacked
companies and the settlement with the scroll's selector buttons. Available legal
orders appear in a narrow translucent vertical panel on the left. Its draggable,
clickable full-height vertical scrollbar smoothly reveals longer order lists. Its content
slides continuously, including partially visible rows, rather than turning pages.
The map remains interactive
outside the panel; arrow-key panning also works while pointing at it.
Right-click an adjacent legal tile to move or attack.
Land companies cannot cross water unaided; typed boats and aircraft have their
own domains, and transports can load/unload eligible companies. Forests and hills
cost two movement for land companies.
The world wraps horizontally; the two display edges are adjacent.
Conquer the rival holds to prevail.

SUBJUGATION AND FIELD LOGISTICS
------------------------------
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
Normal production and commissioning costs are four times their former values.
Founders and Settlers cost eight times their former work, with further increases
as their realm gains settlements. Initial starting Founders remain free.
Founders require population two and found at least three hexes from other holds.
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
Every turn advances exactly one month, including after 1975 in the final era.
Production uses a middle ground between annual output and preserving the old
historical build times: divide each settlement's former work yield by
12 * round(sqrt(former years per turn)). The nine era divisors are
84, 72, 72, 72, 60, 36, 24, 24 and 12. Fractional work accumulates exactly,
survives save/load and is shown in settlement work progress. The separate higher
construction costs apply on top of this rate; other yields retain their pacing.
Older saves without months resume in January, with zero fractional work.
At each new era, choose a successor civilization; ordinary orders wait until
you choose. The AI chooses its successor automatically.
Settlements, built heritage buildings, recruited companies and history persist.
The predecessor's named tradition becomes a permanent inherited bonus.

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
Council seal Beside End Turn, ENTRUST THE COUNCIL toggles AI autoplay for
             your own people and advances one month per second. Its highlighted
             RECLAIM COMMAND state stops autoplay when clicked again. Opening a
             menu/order scroll, browsing history, help, losing window focus,
             succession, victory or an error stops autoplay. It is off on load.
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
See WORLD_SYSTEMS.txt. Music and 3D scenes remain disabled examples.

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
The executable, title bar and taskbar use the main-menu compass on a slate
backplate, not the default framework icon. Rebuild its ICO/BMP from world.png:
    python .\Standalone\tools\prepare-art.py

OPTIONAL COMMENTED-OUT 3D / MUSIC CODE
-------------------------------------
Source: src\Anthro.Client.Xna\OptionalPresentation.cs
This contains the disabled rigid 3D leader and courtyard/background example.
The independent disabled music/effects system is in OptionalAudio.cs.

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

CENTRALIZED OPTIONAL AUDIO
-------------------------
Assets\AudioCatalog.json is the single source of truth mapping cues to folders.
OptionalAudio.cs contains all commented-out playback/routing logic.
Main menu, in-game war and in-game peace each have their own music folder.
UI effects each have their own folder: click/highlight/shimmer/reveal, open/close,
selection, confirmation/cancellation, scrolling, toggles, text input, drag edges,
pan/zoom, success/error, save/load, turns, menu transitions and splash changes.
The published Content\Audio tree is created from that same catalog, not a second
hard-coded list. Add future cue names/folders there and corresponding enum cues.
Paths are relative to Content beside the executable.

Compile licensed source audio with SongProcessor; include .xnb AND streaming
audio sidecar outputs, not just renamed MP3/WAV files.
Music tracks play in filename order and loop within the requested scene folder.
Effects rotate through their folder's filename-ordered variations.
Highlight plays on entering a different enabled control, not every frame.
Click hooks are beside button activation. Modal observers cover keyboard and
selection-driven changes too; drag and scrolling cues follow input, not animation
frames. Repeated scroll/pan/zoom/text cues are limited to one per 80 milliseconds.
All hooks are commented out by default.
Menu/war/peace routing is centralized in UpdateOptionalAudio/SetScene.
Music uses actual hostility, including concluded peace and alliances, and stays
with the current campaign context while its menus are open.
Missing/empty/invalid enabled folders or assets fail explicitly.
No music recordings or 3D models are included.

Check enabled example compilation without modifying active sources:
    powershell -NoProfile -ExecutionPolicy Bypass -File .\Standalone\tools\check-optional-code.ps1

NEXT WORK
---------
See FEATURE_PARITY.txt and the root STANDALONE_XNA_MIGRATION_GUIDE.txt.
The eventual parity target is Civ VII with Anthroprocenia installed, using
original replacement art and the standalone glass interface.
Do not describe this vertical slice as that completed target.
