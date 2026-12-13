-- Palace-only capital: 5 production/turn. Native Antiquity Scout: 30 production before speed scaling.
CREATE TABLE IF NOT EXISTS AnthroProductionBaseCosts (
    Age TEXT NOT NULL, Kind TEXT NOT NULL, Type TEXT NOT NULL, Cost INTEGER NOT NULL,
    Increment INTEGER NOT NULL, Starter INTEGER NOT NULL, StarterMultiplier REAL NOT NULL DEFAULT 1,
    PRIMARY KEY (Age, Kind, Type)
);
INSERT OR IGNORE INTO AnthroProductionBaseCosts
WITH RECURSIVE UnitBases(UnitType, BaseType) AS (
    SELECT UnitType, UnitType FROM Units
    UNION
    SELECT base.UnitType, replacement.ReplacesUnitType FROM UnitBases AS base
    JOIN UnitReplaces AS replacement ON replacement.CivUniqueUnitType = base.BaseType
)
SELECT calendar.Age, 'UNIT', unit.UnitType, cost.Cost, unit.CostProgressionParam1,
    calendar.Age = 'AGE_ANTIQUITY' AND unit.CanTrain = 1 AND unit.MustPurchase = 0
    AND (unit.TraitType IS NULL OR EXISTS (
        SELECT 1 FROM CivilizationTraits AS trait JOIN Civilizations AS civ USING (CivilizationType)
        WHERE trait.TraitType = unit.TraitType AND civ.ApexAge = 'AGE_ANTIQUITY'))
    AND NOT EXISTS (
        SELECT 1 FROM ProgressionTreeNodeUnlocks AS unlock
        JOIN UnitBases AS base ON base.BaseType = unlock.TargetType WHERE base.UnitType = unit.UnitType),
    CASE WHEN unit.CostProgressionModel = 'COST_PROGRESSION_NUM_SETTLEMENTS'
        THEN 1.0 + unit.CostProgressionParam1 / 100.0 ELSE 1.0 END
FROM Units AS unit JOIN Unit_Costs AS cost USING (UnitType) CROSS JOIN AnthroCalendar AS calendar
WHERE cost.YieldType = 'YIELD_PRODUCTION' AND cost.Cost > 0;
INSERT OR IGNORE INTO AnthroProductionBaseCosts
SELECT calendar.Age, 'CONSTRUCTIBLE', constructible.ConstructibleType, constructible.Cost,
    constructible.CostProgressionParam1,
    calendar.Age = 'AGE_ANTIQUITY' AND (constructible.Age IS NULL OR constructible.Age = 'AGE_ANTIQUITY')
    AND constructible.RequiresUnlock = 0 AND EXISTS (
        SELECT 1 FROM Buildings AS building WHERE building.ConstructibleType = constructible.ConstructibleType
        AND building.MustPurchase = 0 AND building.Capital = 0 AND building.CityCenterPriority = 0
        AND (building.TraitType IS NULL OR EXISTS (
            SELECT 1 FROM CivilizationTraits AS trait JOIN Civilizations AS civ USING (CivilizationType)
            WHERE trait.TraitType = building.TraitType AND civ.ApexAge = 'AGE_ANTIQUITY')))
    AND NOT EXISTS (SELECT 1 FROM ProgressionTreeNodeUnlocks AS unlock
        WHERE unlock.TargetType = constructible.ConstructibleType), 1.0
FROM Constructibles AS constructible CROSS JOIN AnthroCalendar AS calendar WHERE constructible.Cost > 0;
INSERT OR IGNORE INTO AnthroProductionBaseCosts
SELECT calendar.Age, 'PROJECT', project.ProjectType, project.Cost, project.CostProgressionParam1, 0, 1.0
FROM Projects AS project CROSS JOIN AnthroCalendar AS calendar WHERE project.Cost > 0;

CREATE TEMP VIEW AnthroProductionCosts AS
SELECT original.*,
    MAX(1, CAST(CASE WHEN original.Starter = 1
        THEN ((60 + CAST(factor.Value AS INTEGER) - 1) / CAST(factor.Value AS INTEGER))
            * 5.0 * 100 / speed.CostMultiplier / original.StarterMultiplier
        ELSE original.Cost * (60.0 * 5 * 100 / speed.CostMultiplier / 30) / factor.Value END AS INTEGER)) AS ScaledCost,
    MAX(0, CAST(original.Increment * (60.0 * 5 * 100 / speed.CostMultiplier / 30) / factor.Value AS INTEGER)) AS ScaledIncrement,
    -- Founders: ten Realistic x1 turns of an average settlement's output for the Age.
    MAX(1, CAST(ROUND(10.0 / factor.Value * 100 / speed.CostMultiplier
        * CASE original.Age WHEN 'AGE_ANTIQUITY' THEN 11 WHEN 'AGE_EXPLORATION' THEN 30 ELSE 60 END) AS INTEGER)) AS FounderCost
FROM AnthroProductionBaseCosts AS original JOIN AnthroCalendar AS calendar ON calendar.Age = original.Age
CROSS JOIN GlobalParameters AS factor JOIN GameSpeeds AS speed
    ON speed.GameSpeedType = CASE WHEN CAST(factor.Value AS INTEGER) = 1 THEN 'GAMESPEED_STANDARD'
        ELSE 'GAMESPEED_ANTHRO_REALISTIC_X' || factor.Value END
WHERE factor.Name = 'ANTHRO_REALISTIC_SPEED_FACTOR';
UPDATE Unit_Costs SET Cost = (
    SELECT CASE WHEN Type IN ('UNIT_ANTHRO_FOOD_SHIPMENT', 'UNIT_ANTHRO_WEAPONS_SHIPMENT')
            OR EXISTS (SELECT 1 FROM TypeTags WHERE Type = Unit_Costs.UnitType AND Tag = 'UNIT_CLASS_CREATE_TOWN')
        THEN FounderCost
        WHEN EXISTS (SELECT 1 FROM Units WHERE UnitType = Type AND Domain = 'DOMAIN_SEA')
        THEN 2 * MAX(1, ScaledCost / 4) ELSE MAX(1, ScaledCost / 2) END
    FROM AnthroProductionCosts WHERE Kind = 'UNIT' AND Type = Unit_Costs.UnitType)
WHERE YieldType = 'YIELD_PRODUCTION' AND EXISTS (
    SELECT 1 FROM AnthroProductionCosts WHERE Kind = 'UNIT' AND Type = Unit_Costs.UnitType);
-- Derived purchase prices follow production; separately priced purchases need their own ledger.
CREATE TABLE IF NOT EXISTS AnthroUnitPurchaseBaseCosts (
    Age TEXT NOT NULL, UnitType TEXT NOT NULL, YieldType TEXT NOT NULL, Cost INTEGER NOT NULL,
    PRIMARY KEY (Age, UnitType, YieldType)
);
INSERT OR IGNORE INTO AnthroUnitPurchaseBaseCosts
SELECT calendar.Age, cost.UnitType, cost.YieldType, cost.Cost
FROM Unit_Costs AS cost JOIN Units AS unit USING (UnitType) CROSS JOIN AnthroCalendar AS calendar
WHERE cost.YieldType <> 'YIELD_PRODUCTION' AND cost.Cost > 0;
UPDATE Unit_Costs SET Cost = (
    SELECT CASE WHEN original.UnitType IN ('UNIT_SETTLER', 'UNIT_ANTHRO_FOOD_SHIPMENT', 'UNIT_ANTHRO_WEAPONS_SHIPMENT')
        THEN 10 * MAX(1, original.Cost / 4)
        WHEN Units.Domain = 'DOMAIN_SEA' THEN 2 * MAX(1, original.Cost / 4)
        ELSE MAX(1, original.Cost / 2) END FROM AnthroUnitPurchaseBaseCosts AS original
    JOIN Units ON Units.UnitType = original.UnitType
    JOIN AnthroCalendar AS calendar ON calendar.Age = original.Age
    WHERE original.UnitType = Unit_Costs.UnitType AND original.YieldType = Unit_Costs.YieldType)
WHERE YieldType <> 'YIELD_PRODUCTION' AND EXISTS (
    SELECT 1 FROM AnthroUnitPurchaseBaseCosts AS original
    JOIN AnthroCalendar AS calendar ON calendar.Age = original.Age
    WHERE original.UnitType = Unit_Costs.UnitType AND original.YieldType = Unit_Costs.YieldType);
UPDATE Units SET CostProgressionParam1 = (
    SELECT CASE WHEN Units.Domain = 'DOMAIN_SEA' THEN 2 * (ScaledIncrement / 4) ELSE ScaledIncrement / 2 END
    FROM AnthroProductionCosts WHERE Kind = 'UNIT' AND Type = Units.UnitType)
WHERE CostProgressionModel = 'COST_PROGRESSION_PREVIOUS_COPIES' AND EXISTS (
    SELECT 1 FROM AnthroProductionCosts WHERE Kind = 'UNIT' AND Type = Units.UnitType);
UPDATE Constructibles SET Cost = (
    SELECT MAX(1, ScaledCost / 2) FROM AnthroProductionCosts WHERE Kind = 'CONSTRUCTIBLE' AND Type = Constructibles.ConstructibleType),
    CostProgressionParam1 = CASE WHEN CostProgressionModel = 'COST_PROGRESSION_PREVIOUS_COPIES' THEN (
        SELECT ScaledIncrement / 2 FROM AnthroProductionCosts WHERE Kind = 'CONSTRUCTIBLE' AND Type = Constructibles.ConstructibleType)
        ELSE CostProgressionParam1 END
WHERE EXISTS (SELECT 1 FROM AnthroProductionCosts WHERE Kind = 'CONSTRUCTIBLE' AND Type = Constructibles.ConstructibleType);
UPDATE Projects SET Cost = (
    SELECT MAX(1, ScaledCost / 2) FROM AnthroProductionCosts WHERE Kind = 'PROJECT' AND Type = Projects.ProjectType),
    CostProgressionParam1 = CASE WHEN CostProgressionModel = 'COST_PROGRESSION_PREVIOUS_COPIES' THEN (
        SELECT ScaledIncrement / 2 FROM AnthroProductionCosts WHERE Kind = 'PROJECT' AND Type = Projects.ProjectType)
        ELSE CostProgressionParam1 END
WHERE EXISTS (SELECT 1 FROM AnthroProductionCosts WHERE Kind = 'PROJECT' AND Type = Projects.ProjectType);
DROP VIEW AnthroProductionCosts;
-- A first settler must not time out before the slower starter production can complete.
UPDATE TreeData SET DefaultData = MAX(CAST(DefaultData AS INTEGER),
    (SELECT 2 * ((60 + CAST(Value AS INTEGER) - 1) / CAST(Value AS INTEGER))
        FROM GlobalParameters WHERE Name = 'ANTHRO_REALISTIC_SPEED_FACTOR'))
WHERE TreeName = 'Settle New Town' AND DefnId = 3 AND CAST(DefaultData AS INTEGER) > 0
    AND NodeId IN (SELECT NodeId FROM BehaviorTreeNodes
        WHERE TreeName = 'Settle New Town' AND NodeType = 'Operation Recruit Units');
