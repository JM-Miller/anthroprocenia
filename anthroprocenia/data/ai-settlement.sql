-- Use the native military recruitment allowance (10), tripled for Marathon production.
-- Keep this bounded and positive, as in native explicit unit-creation requests.
UPDATE TreeData
SET DefaultData = '30'
WHERE TreeName = 'Settle New Town' AND DefnId = 3
  AND NodeId IN (
    SELECT NodeId FROM BehaviorTreeNodes
    WHERE TreeName = 'Settle New Town' AND NodeType = 'Operation Recruit Units'
  )
  AND DefaultData = '3';

-- Check the decoded map point throughout the operation, including the final
-- claim (where the shipped tree supplies the literal "false" as a Map Point).
UPDATE TreeData SET Tag = 'SettleLocation', DefaultData = NULL
WHERE TreeName = 'Settle New Town' AND DefnId = 0 AND DefaultData = 'false'
  AND NodeId IN (SELECT NodeId FROM BehaviorTreeNodes
    WHERE TreeName = 'Settle New Town' AND NodeType = 'CheckSettleLocationValid');
INSERT INTO TreeData (TreeName, NodeId, DefnId, DefaultData)
SELECT node.TreeName, node.NodeId, arg.DefnId, 'true'
FROM BehaviorTreeNodes AS node JOIN NodeDataDefinitions AS arg USING (NodeType)
WHERE node.TreeName = 'Settle New Town' AND node.NodeType = 'CheckSettleLocationValid'
  AND arg.DataName = 'AllowBackup'
  AND NOT EXISTS (SELECT 1 FROM TreeData AS data
    WHERE data.TreeName = node.TreeName AND data.NodeId = node.NodeId AND data.DefnId = arg.DefnId);

INSERT OR IGNORE INTO AiListTypes (ListType) VALUES
  ('Anthro Expansion Budget'), ('Anthro Settlement Value'), ('Anthro Settler Production'),
  ('Anthro Naval Value'), ('Anthro Naval Production');
INSERT OR IGNORE INTO AiLists (ListType, LeaderType, System) VALUES
  ('Anthro Expansion Budget', 'TRAIT_LEADER_MAJOR_CIV', 'AiBudgetBiases'),
  ('Anthro Settlement Value', 'TRAIT_LEADER_MAJOR_CIV', 'PseudoYieldBiases'),
  ('Anthro Settler Production', 'TRAIT_LEADER_MAJOR_CIV', 'UnitBiases'),
  ('Anthro Naval Value', 'TRAIT_LEADER_MAJOR_CIV', 'PseudoYieldBiases'),
  ('Anthro Naval Production', 'TRAIT_LEADER_MAJOR_CIV', 'UnitBiases');
CREATE TEMP VIEW AnthroRecruitmentBiases AS
SELECT 'Anthro Expansion Budget' AS ListType, 'AI_BUDGET_EXPANSION' AS Item, 1800 AS Value
UNION ALL SELECT 'Anthro Settlement Value', 'PSEUDOYIELD_NEW_CITY', 1800
UNION ALL SELECT 'Anthro Settler Production', UnitType, 3600 FROM Units WHERE FoundCity = 1 AND CanTrain = 1
UNION ALL SELECT 'Anthro Naval Value', 'PSEUDOYIELD_STANDING_NAVY_UNIT', 300
UNION ALL SELECT 'Anthro Naval Value', 'PSEUDOYIELD_STANDING_NAVY_COMBAT_VALUE', 300
UNION ALL SELECT 'Anthro Naval Production', UnitType, 400 FROM Units
    WHERE Domain = 'DOMAIN_SEA' AND (CanTrain = 1 OR MustPurchase = 1);
INSERT INTO AiFavoredItems (ListType, Item, Value)
SELECT bias.ListType, bias.Item, bias.Value FROM AnthroRecruitmentBiases AS bias
WHERE NOT EXISTS (SELECT 1 FROM AiFavoredItems AS existing
  WHERE existing.ListType = bias.ListType AND existing.Item = bias.Item);
UPDATE AiFavoredItems SET Value = (
  SELECT bias.Value FROM AnthroRecruitmentBiases AS bias
  WHERE bias.ListType = AiFavoredItems.ListType AND bias.Item = AiFavoredItems.Item)
WHERE EXISTS (SELECT 1 FROM AnthroRecruitmentBiases AS bias
  WHERE bias.ListType = AiFavoredItems.ListType AND bias.Item = AiFavoredItems.Item);
DROP VIEW AnthroRecruitmentBiases;

INSERT OR IGNORE INTO TraitModifiers (TraitType, ModifierId)
VALUES ('TRAIT_LEADER_MAJOR_CIV', 'MOD_ANTHRO_AI_EARLY_SETTLERS');

-- Keep expansion bounded, but do not serialize every founding behind one slow operation.
UPDATE AiFavoredItems SET Value = MAX(Value, 6)
WHERE ListType = 'BaseOperationsLimits' AND Item IN ('CITY_FOUNDING', 'NAVAL_SUPERIORITY');
UPDATE AiFavoredItems SET Value = MAX(Value, 12)
WHERE ListType = 'BaseOperationsLimits' AND Item = 'CITY_FOUNDING';
-- Founding matches City Defense's priority 4: wartime city assaults (priority 3) must not
-- monopolize every unit while settlement parties wait (observed in live AI operation logs).
UPDATE AiOperationDefs SET OperationType = 'CITY_FOUNDING', SelfStart = 1, Priority = MAX(Priority, 4)
WHERE OperationName = 'City Founding' AND BehaviorTree = 'Settle New Town' AND TargetType = 'TARGET_NEW_CITY';
-- Keep the founder mandatory and escorts optional even after recruitment.
-- In the turn-40--129 trace, both founding parties repeatedly tried to
-- match enemy strength while their settlers were already on the map.
UPDATE AiOperationTeams SET OngoingStrengthAdvantage = 0
WHERE OperationName = 'City Founding' AND TeamName = 'City Founders';
UPDATE AiOperationDefs SET Priority = MAX(Priority, 3)
WHERE OperationType = 'NAVAL_SUPERIORITY' AND SelfStart = 1;

-- Only a site whose appraisal clears the native minimum starts a founding party.
-- The archived market shows just one founding contract (Aksum, turn 15),
-- not 62 unfinished settler builds. Raise common site values before recruitment
-- and prefer nearby legal sites; the native evaluator still decides eligibility.
UPDATE AiFavoredItems SET Value = CASE Item
    WHEN 'Total Yield' THEN 4
    WHEN 'Fresh Water' THEN 40
    WHEN 'Coastal' THEN 30
    WHEN 'Resource Class' THEN 10
    WHEN 'Nearest Friendly City' THEN -15
    ELSE Value END
WHERE ListType = 'Default Settlement Plot Evaluations';
