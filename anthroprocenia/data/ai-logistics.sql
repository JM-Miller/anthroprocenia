-- Native AI runs these nodes in the simulation, not through local-player UI commands.
INSERT OR IGNORE INTO AiListTypes (ListType) VALUES
  ('Anthro Commander Recruitment'), ('Anthro Commander Value'), ('Anthro Logistics Budget');
INSERT OR IGNORE INTO AiLists (ListType, LeaderType, System) VALUES
  ('Anthro Commander Recruitment', 'TRAIT_LEADER_MAJOR_CIV', 'UnitBiases'),
  ('Anthro Commander Value', 'TRAIT_LEADER_MAJOR_CIV', 'PseudoYieldBiases'),
  ('Anthro Logistics Budget', 'TRAIT_LEADER_MAJOR_CIV', 'AiBudgetBiases');
CREATE TEMP VIEW AnthroLogisticsBiases AS
SELECT 'Anthro Commander Recruitment' AS ListType, UnitType AS Item,
  CASE WHEN UnitType = 'UNIT_ANTHRO_SUPPLY_LINE' THEN 800
       WHEN Domain = 'DOMAIN_SEA' THEN 700 ELSE 600 END AS Value
FROM Units WHERE (CanTrain = 1 OR (CanPurchase = 1 AND MustPurchase = 1))
  AND (Domain = 'DOMAIN_SEA' OR
    EXISTS (SELECT 1 FROM TypeTags WHERE Type = UnitType AND Tag = 'UNIT_CLASS_COMMAND'))
UNION ALL SELECT 'Anthro Commander Recruitment', 'UNIT_ANTHRO_FOOD_SHIPMENT', 900
UNION ALL SELECT 'Anthro Commander Recruitment', 'UNIT_ANTHRO_WEAPONS_SHIPMENT', 500
UNION ALL SELECT 'Anthro Commander Value', PseudoYieldType, 600 FROM PseudoYields
  WHERE PseudoYieldType IN ('PSEUDOYIELD_STANDING_ARMY_COMMANDER',
    'PSEUDOYIELD_STANDING_NAVY_COMMANDER', 'PSEUDOYIELD_STANDING_AIR_COMMANDER')
UNION ALL SELECT 'Anthro Logistics Budget', 'AI_BUDGET_STANDING_ARMY', 300;
INSERT INTO AiFavoredItems (ListType, Item, Value)
SELECT b.ListType, b.Item, b.Value FROM AnthroLogisticsBiases b
WHERE NOT EXISTS (SELECT 1 FROM AiFavoredItems f WHERE f.ListType = b.ListType AND f.Item = b.Item);
UPDATE AiFavoredItems SET Value = (SELECT b.Value FROM AnthroLogisticsBiases b
  WHERE b.ListType = AiFavoredItems.ListType AND b.Item = AiFavoredItems.Item)
WHERE EXISTS (SELECT 1 FROM AnthroLogisticsBiases b
  WHERE b.ListType = AiFavoredItems.ListType AND b.Item = AiFavoredItems.Item);
DROP VIEW AnthroLogisticsBiases;

INSERT OR IGNORE INTO AiOperationTypes (OperationType) VALUES ('ANTHRO_NAVAL_PATROL');
UPDATE AiOperationDefs SET SelfStart = 1, Priority = MAX(Priority, 3), OperationType = 'ANTHRO_NAVAL_PATROL'
WHERE OperationName = 'Coastal Defense' AND BehaviorTree = 'Simple Coastal Defense';
UPDATE AiFavoredItems SET Value = MAX(Value, 6)
WHERE ListType = 'BaseOperationsLimits' AND Item = 'NAVAL_ASSAULT';
INSERT INTO AiFavoredItems (ListType, Item, Value)
SELECT 'BaseOperationsLimits', 'ANTHRO_NAVAL_PATROL', 6
WHERE NOT EXISTS (SELECT 1 FROM AiFavoredItems WHERE ListType = 'BaseOperationsLimits' AND Item = 'ANTHRO_NAVAL_PATROL');
UPDATE TreeData SET DefaultData = 'false'
WHERE TreeName = 'Simple Coastal Defense' AND NodeId = 1 AND DefnId IN (0, 4);
UPDATE TreeData SET DefaultData = '30'
WHERE TreeName = 'Simple Coastal Defense' AND NodeId = 1 AND DefnId = 3;
INSERT INTO TreeData (TreeName, NodeId, DefnId, DefaultData)
SELECT 'Simple Coastal Defense', 1, 2, 'true'
WHERE NOT EXISTS (SELECT 1 FROM TreeData WHERE TreeName = 'Simple Coastal Defense' AND NodeId = 1 AND DefnId = 2);

INSERT OR IGNORE INTO Tags (Tag, Category) VALUES
  ('UNIT_CLASS_ANTHRO_AI_SUPPLY', 'UNIT_CLASS'),
  ('UNIT_CLASS_ANTHRO_AI_FOOD', 'UNIT_CLASS'),
  ('UNIT_CLASS_ANTHRO_AI_WEAPONS', 'UNIT_CLASS'),
  ('UNIT_CLASS_ANTHRO_AI_SHIPMENT', 'UNIT_CLASS'),
  ('UNIT_CLASS_ANTHRO_AI_FLEET_LEADER', 'UNIT_CLASS');
INSERT OR IGNORE INTO TypeTags (Type, Tag) VALUES
  ('UNIT_ANTHRO_SUPPLY_LINE', 'UNIT_CLASS_ANTHRO_AI_SUPPLY'),
  ('UNIT_ANTHRO_FOOD_SHIPMENT', 'UNIT_CLASS_ANTHRO_AI_FOOD'),
  ('UNIT_ANTHRO_WEAPONS_SHIPMENT', 'UNIT_CLASS_ANTHRO_AI_WEAPONS'),
  ('UNIT_ANTHRO_FOOD_SHIPMENT', 'UNIT_CLASS_ANTHRO_AI_SHIPMENT'),
  ('UNIT_ANTHRO_WEAPONS_SHIPMENT', 'UNIT_CLASS_ANTHRO_AI_SHIPMENT');
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_ANTHRO_AI_FLEET_LEADER' FROM Units
WHERE CoreClass = 'CORE_CLASS_SUPPORT' AND Domain = 'DOMAIN_SEA'
  AND EXISTS (SELECT 1 FROM TypeTags WHERE Type = UnitType AND Tag = 'UNIT_CLASS_FLEET_COMMANDER');

-- Capture true fleet leaders before the naval pass tags all warships as commanders.
-- Native commander-count requirements must not cap the whole navy at one/two ships.
UPDATE OpTeamRequirements SET ClassTag = 'UNIT_CLASS_ANTHRO_AI_FLEET_LEADER',
  MinNumber = MAX(COALESCE(MinNumber, 0), 1)
WHERE ClassTag = 'UNIT_CLASS_FLEET_COMMANDER'
  AND TeamName IN (SELECT t.TeamName FROM AiOperationTeams t JOIN AllowedOperations a
    ON a.OperationDef = t.OperationName WHERE a.ListType = 'Major Civ Operations');

-- These shipped major-civ branches explicitly disabled commander formation.
UPDATE TreeData SET DefaultData = 'false'
WHERE DefnId = 0 AND DefaultData = 'true'
  AND TreeName IN ('Settle New Town', 'Simple City Assault', 'Minor Power Assault')
  AND EXISTS (SELECT 1 FROM BehaviorTreeNodes n WHERE n.TreeName = TreeData.TreeName
    AND n.NodeId = TreeData.NodeId AND n.NodeType = 'Operation Form Army');

-- FormationClass, not CoreClass, identifies the civilian berth (settlers are support).
INSERT OR IGNORE INTO Tags (Tag, Category) VALUES
  ('UNIT_CLASS_ANTHRO_AI_CARGO', 'UNIT_CLASS'),
  ('UNIT_CLASS_ANTHRO_AI_CIVILIAN', 'UNIT_CLASS'),
  ('UNIT_CLASS_ANTHRO_AI_CARRIER', 'UNIT_CLASS');
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_ANTHRO_AI_CARRIER' FROM Units
WHERE Domain = 'DOMAIN_LAND' AND EXISTS (SELECT 1 FROM TypeTags
  WHERE Type = UnitType AND Tag = 'UNIT_CLASS_ARMY_COMMANDER');
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_ANTHRO_AI_CIVILIAN' FROM Units
WHERE Domain = 'DOMAIN_LAND' AND (FormationClass = 'FORMATION_CLASS_CIVILIAN' OR FoundCity = 1) AND Packable = 1
  AND NOT EXISTS (SELECT 1 FROM TypeTags WHERE Type = UnitType
    AND Tag IN ('UNIT_CLASS_COMMAND', 'UNIT_CLASS_TRADE_ROUTE'));
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_ANTHRO_AI_CARGO' FROM Units
WHERE Domain = 'DOMAIN_LAND' AND Packable = 1 AND (FormationClass = 'FORMATION_CLASS_LAND_COMBAT'
    OR EXISTS (SELECT 1 FROM TypeTags WHERE Type = UnitType AND Tag = 'UNIT_CLASS_ANTHRO_AI_CIVILIAN'))
  AND NOT EXISTS (SELECT 1 FROM TypeTags WHERE Type = UnitType AND Tag = 'UNIT_CLASS_COMMAND');
INSERT INTO TreeData (TreeName, NodeId, DefnId, DefaultData)
SELECT n.TreeName, n.NodeId, 2, 'UNIT_CLASS_ANTHRO_AI_CARGO' FROM BehaviorTreeNodes n
WHERE n.NodeType = 'Operation Form Army'
  AND n.TreeName IN ('Settle New Town', 'Simple City Assault', 'Minor Power Assault')
  AND NOT EXISTS (SELECT 1 FROM TreeData d WHERE d.TreeName = n.TreeName
    AND d.NodeId = n.NodeId AND d.DefnId = 2);
-- Provisions march with assault armies instead of waiting loose beside the depot.
INSERT INTO OpTeamRequirements (TeamName, ClassTag, MinNumber, MaxNumber)
SELECT t.TeamName, 'UNIT_CLASS_ANTHRO_AI_SHIPMENT', 0, 2 FROM AiOperationTeams t
WHERE t.OperationName IN ('Attack Enemy City', 'Attack Enemy Large City')
  AND NOT EXISTS (SELECT 1 FROM OpTeamRequirements r WHERE r.TeamName = t.TeamName
    AND r.ClassTag = 'UNIT_CLASS_ANTHRO_AI_SHIPMENT');

-- Add native formation to the coastal-defense tree, which otherwise only moves
-- and attacks with recruited ships. Node IDs and jumps follow the shipped tree.
INSERT INTO BehaviorTreeNodes (TreeName, NodeId, NodeType)
SELECT 'Simple Coastal Defense', 6, 'Operation Form Army'
WHERE NOT EXISTS (SELECT 1 FROM BehaviorTreeNodes WHERE TreeName = 'Simple Coastal Defense' AND NodeId = 6);
UPDATE BehaviorTreeNodes SET JumpTo = 7 WHERE TreeName = 'Simple Coastal Defense' AND NodeId = 0;
INSERT INTO TreeData (TreeName, NodeId, DefnId, DefaultData)
SELECT 'Simple Coastal Defense', 6, 1, 'UNIT_CLASS_FLEET_COMMANDER'
WHERE NOT EXISTS (SELECT 1 FROM TreeData WHERE TreeName = 'Simple Coastal Defense' AND NodeId = 6 AND DefnId = 1);
INSERT INTO TreeData (TreeName, NodeId, DefnId, DefaultData)
SELECT 'Simple Coastal Defense', 6, 2, 'UNIT_CLASS_COMBAT'
WHERE NOT EXISTS (SELECT 1 FROM TreeData WHERE TreeName = 'Simple Coastal Defense' AND NodeId = 6 AND DefnId = 2);

INSERT OR IGNORE INTO AiOperationTypes (OperationType) VALUES ('ANTHRO_SUPPLY_DEPOT');
INSERT OR IGNORE INTO BehaviorTrees (TreeName) VALUES ('Anthro Supply Depot');
INSERT OR IGNORE INTO AiTeams (TeamName) VALUES ('Anthro Supply Depot');
INSERT OR IGNORE INTO AiOperationDefs
  (OperationName, OperationType, TargetType, BehaviorTree, SelfStart, Priority,
   MaxTargetDistInRegion, MaxTargetDistInArea, MaxTargetDistInWorld)
VALUES ('Anthro Supply Depot', 'ANTHRO_SUPPLY_DEPOT', 'TARGET_MY_CITY', 'Anthro Supply Depot',
  1, 3, -1, 30, 0);
INSERT OR IGNORE INTO AllowedOperations (ListType, OperationDef)
VALUES ('Major Civ Operations', 'Anthro Supply Depot');
INSERT OR IGNORE INTO AiOperationTeams
  (OperationName, TeamName, InitialStrengthAdvantage, OngoingStrengthAdvantage, MinUnits, MaxUnits)
VALUES ('Anthro Supply Depot', 'Anthro Supply Depot', -1, 0, 2, 4);
INSERT OR IGNORE INTO OpTeamRequirements (TeamName, ClassTag, MinNumber, MaxNumber) VALUES
  ('Anthro Supply Depot', 'UNIT_CLASS_ANTHRO_AI_SUPPLY', 1, 1),
  ('Anthro Supply Depot', 'UNIT_CLASS_ANTHRO_AI_FOOD', 1, 2),
  ('Anthro Supply Depot', 'UNIT_CLASS_ANTHRO_AI_WEAPONS', 0, 1);
INSERT INTO AiFavoredItems (ListType, Item, Value)
SELECT 'BaseOperationsLimits', 'ANTHRO_SUPPLY_DEPOT', 6
WHERE NOT EXISTS (SELECT 1 FROM AiFavoredItems WHERE ListType = 'BaseOperationsLimits'
  AND Item = 'ANTHRO_SUPPLY_DEPOT');

CREATE TEMP TABLE AnthroSupplyNodes (NodeId INTEGER, NodeType TEXT, JumpTo INTEGER);
INSERT INTO AnthroSupplyNodes VALUES
  (0, 'Sequence', 6),
  (1, 'Operation Recruit Units', 0),
  (2, 'Concurrent', 6),
  (3, 'Operation Recruit Units', 0),
  (4, 'Operation Form Army', 0),
  (5, 'Operation Move Army', 0);
INSERT INTO BehaviorTreeNodes (TreeName, NodeId, NodeType, JumpTo)
SELECT 'Anthro Supply Depot', n.NodeId, n.NodeType, n.JumpTo FROM AnthroSupplyNodes n
WHERE NOT EXISTS (SELECT 1 FROM BehaviorTreeNodes b WHERE b.TreeName = 'Anthro Supply Depot' AND b.NodeId = n.NodeId);
DROP TABLE AnthroSupplyNodes;
CREATE TEMP TABLE AnthroSupplyData (NodeId INTEGER, DefnId INTEGER, DefaultData TEXT);
INSERT INTO AnthroSupplyData VALUES
  (1, 0, 'false'), (1, 1, '10'), (1, 2, 'true'), (1, 3, '30'), (1, 4, 'false'),
  (3, 0, 'true'), (3, 1, '10'), (3, 2, 'true'), (3, 3, '-1'), (3, 4, 'false'),
  (4, 0, 'false'), (4, 1, 'UNIT_CLASS_ANTHRO_AI_SUPPLY'), (4, 2, 'UNIT_CLASS_ANTHRO_AI_SHIPMENT'),
  (5, 0, '1'), (5, 1, 'true'), (5, 3, 'UNIT_CLASS_ANTHRO_AI_SUPPLY');
INSERT INTO TreeData (TreeName, NodeId, DefnId, DefaultData)
SELECT 'Anthro Supply Depot', d.NodeId, d.DefnId, d.DefaultData FROM AnthroSupplyData d
WHERE NOT EXISTS (SELECT 1 FROM TreeData t WHERE t.TreeName = 'Anthro Supply Depot'
  AND t.NodeId = d.NodeId AND t.DefnId = d.DefnId);
DROP TABLE AnthroSupplyData;

-- A small fallback for idle civilians near an owned city. Native recruitment
-- may neither build units nor steal them from a founding or other operation.
INSERT OR IGNORE INTO AiOperationTypes (OperationType) VALUES ('ANTHRO_CIVILIAN_BOARDING');
INSERT OR IGNORE INTO BehaviorTrees (TreeName) VALUES ('Anthro Civilian Boarding');
INSERT OR IGNORE INTO AiTeams (TeamName) VALUES ('Anthro Civilian Boarding');
INSERT OR IGNORE INTO AiOperationDefs
  (OperationName, OperationType, TargetType, BehaviorTree, SelfStart, Priority,
   MustHaveUnits, MaxTargetDistInRegion, MaxTargetDistInArea, MaxTargetDistInWorld)
VALUES ('Anthro Civilian Boarding', 'ANTHRO_CIVILIAN_BOARDING', 'TARGET_MY_CITY',
  'Anthro Civilian Boarding', 1, 1, 2, 2, 2, 0);
INSERT OR IGNORE INTO AllowedOperations (ListType, OperationDef)
VALUES ('Major Civ Operations', 'Anthro Civilian Boarding');
INSERT OR IGNORE INTO AiOperationTeams
  (OperationName, TeamName, InitialStrengthAdvantage, OngoingStrengthAdvantage, MinUnits, MaxUnits)
VALUES ('Anthro Civilian Boarding', 'Anthro Civilian Boarding', -1, 0, 2, 2);
INSERT OR IGNORE INTO OpTeamRequirements (TeamName, ClassTag, MinNumber, MaxNumber) VALUES
  ('Anthro Civilian Boarding', 'UNIT_CLASS_ANTHRO_AI_CARRIER', 1, 1),
  ('Anthro Civilian Boarding', 'UNIT_CLASS_ANTHRO_AI_CIVILIAN', 1, 1);
INSERT INTO AiFavoredItems (ListType, Item, Value)
SELECT 'BaseOperationsLimits', 'ANTHRO_CIVILIAN_BOARDING', 2 WHERE NOT EXISTS
  (SELECT 1 FROM AiFavoredItems WHERE ListType='BaseOperationsLimits' AND Item='ANTHRO_CIVILIAN_BOARDING');
WITH nodes(id, kind, jump) AS (VALUES (0,'Sequence',3),(1,'Operation Recruit Units',0),(2,'Operation Form Army',0))
INSERT INTO BehaviorTreeNodes (TreeName, NodeId, NodeType, JumpTo)
SELECT 'Anthro Civilian Boarding', id, kind, jump FROM nodes WHERE NOT EXISTS
  (SELECT 1 FROM BehaviorTreeNodes WHERE TreeName='Anthro Civilian Boarding' AND NodeId=nodes.id);
WITH params(node, param, value) AS (VALUES
  (1,0,'false'),(1,1,'2'),(1,2,'false'),(1,3,'2'),(1,4,'false'),
  (2,0,'false'),(2,1,'UNIT_CLASS_ANTHRO_AI_CARRIER'),(2,2,'UNIT_CLASS_ANTHRO_AI_CIVILIAN'))
INSERT INTO TreeData (TreeName, NodeId, DefnId, DefaultData)
SELECT 'Anthro Civilian Boarding', node, param, value FROM params WHERE NOT EXISTS
  (SELECT 1 FROM TreeData WHERE TreeName='Anthro Civilian Boarding' AND NodeId=node AND DefnId=param);
