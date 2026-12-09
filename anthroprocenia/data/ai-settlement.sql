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
SELECT 'Anthro Expansion Budget' AS ListType, 'AI_BUDGET_EXPANSION' AS Item, 900 AS Value
UNION ALL SELECT 'Anthro Settlement Value', 'PSEUDOYIELD_NEW_CITY', 900
UNION ALL SELECT 'Anthro Settler Production', UnitType, 1800 FROM Units WHERE FoundCity = 1 AND CanTrain = 1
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

-- Keep expansion bounded, but do not serialize every founding behind one slow operation.
UPDATE AiFavoredItems SET Value = MAX(Value, 6)
WHERE ListType = 'BaseOperationsLimits' AND Item IN ('CITY_FOUNDING', 'NAVAL_SUPERIORITY');
UPDATE AiFavoredItems SET Value = MAX(Value, 12)
WHERE ListType = 'BaseOperationsLimits' AND Item = 'CITY_FOUNDING';
-- Founding matches City Defense's priority 4: wartime city assaults (priority 3) must not
-- monopolize every unit while settlement parties wait (observed in live AI operation logs).
UPDATE AiOperationDefs SET OperationType = 'CITY_FOUNDING', SelfStart = 1, Priority = MAX(Priority, 4)
WHERE OperationName = 'City Founding' AND BehaviorTree = 'Settle New Town' AND TargetType = 'TARGET_NEW_CITY';
UPDATE AiOperationDefs SET Priority = MAX(Priority, 3)
WHERE OperationType = 'NAVAL_SUPERIORITY' AND SelfStart = 1;
