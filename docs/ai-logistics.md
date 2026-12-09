# Native AI logistics

`data/ai-logistics.sql` loads for new and saved games in every Age at order **27990**, after Supply units and before the final naval conversion pass. It changes AI preferences, operation teams and behavior trees, not unit costs, cargo capacities, combat values, ownership or attrition.

Major AIs receive unit biases of **800 Supply Line**, **900 Food Shipment**, **500 Weapons Shipment**, **700 trainable naval commanders/transports**, and **600 other trainable commanders**. Army, navy and air commander pseudo-yield biases are 600; standing-army budget bias is 300. These are preferences, not guaranteed build quotas.

Two native operation categories each allow at most **six concurrent operations**:

- **Supply depots:** recruit one Supply Line and at least one Food Shipment, with up to two Food and one optional Weapons Shipment (four units total). Initial recruitment allows 30 turns; ongoing native recruitment can replace consumed provisions. Native formation restricts the commander to Supply Lines and passengers to shipments. Native movement approaches an owned city within one tile. This supports nearby units and starting provisions; it is not an invented friendly-army-following operation.
- **Coastal patrols:** enable the shipped Coastal Defense operation, explicitly permit recruitment and native army formation, and allow a 30-turn initial recruitment deadline. Naval assaults also allow six concurrent operations.

AI-only fleet-leader tags capture genuine support-class fleet commanders **before** every warship acquires the ordinary fleet-commander tag. Native team limits therefore do not accidentally restrict an entire converted navy to one or two ships. Existing major-civ formation branches that explicitly requested “No Commander” now allow commanders.

## Native evidence and diagnostics

Bindings come from the installed game's `Assets\schema\gameplay\01_GameplaySchema.sql`, `modules\base-standard\data\behaviortrees.xml`, `AI_Base.xml` and `AI_Base_Naval.xml`: `Operation Recruit Units`, `Operation Form Army`, `Operation Move Army`, their actual `NodeDataDefinitions`, class-tag team requirements and data-defined operation limits.

AI packing is delegated to the simulation's native formation nodes. Local-player UI `UNITCOMMAND_ADD_TO_ARMY` requests reject AI ownership; direct UI `army.packUnit` probes also previously failed. There is no guessed mutation API or UI fallback. Human starting-provision boarding retains its existing native command path.

The host-only `ui/units/anthroprocenia-ai-logistics.js` logs real cargo snapshots before an AI acts and rechecks that AI at the following player's activation. It counts loaded commanders, military/civilian passengers, supplied Supply Lines and loose provisions. Unchanged snapshots deduplicate. Nearby unpacked provisions produce an explicit warning; missing army/definition/cargo and foreign cargo fail explicitly. Snapshots never mutate units or certify operation success.

Native schema and focused runtime tests validate configuration, load order, reload safety and ownership. They **do not establish in-game AI boarding acceptance**, particularly whether native formation packs civilian shipments or newly commander-tagged naval combat units. Deployment/autoplay cargo checks remain necessary; failures must not be reported as successful packing merely because recruitment or class tags exist.

Validation:

```powershell
python .\tests\ai-logistics-native.py
node --test .\tests\ai-logistics.test.mjs .\tests\war-canoes.test.mjs .\tests\supply.test.mjs
```
