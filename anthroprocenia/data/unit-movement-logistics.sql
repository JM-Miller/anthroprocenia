-- Capture both sides before updating: reloads must not erase unique-unit advantages.
CREATE TABLE IF NOT EXISTS AnthroOriginalMovement (
    Age TEXT NOT NULL, UnitType TEXT NOT NULL, BaseMoves INTEGER NOT NULL,
    PRIMARY KEY (Age, UnitType)
);
INSERT OR IGNORE INTO AnthroOriginalMovement
SELECT calendar.Age, unit.UnitType, unit.BaseMoves
FROM Units unit CROSS JOIN AnthroCalendar calendar;
UPDATE Units SET BaseMoves = (
    SELECT CASE WHEN original.BaseMoves = 0 THEN 0 ELSE
        1 + MAX(0, original.BaseMoves - COALESCE((
            SELECT base.BaseMoves FROM UnitReplaces replacement
            JOIN AnthroOriginalMovement base ON base.UnitType = replacement.ReplacesUnitType
                AND base.Age = original.Age
            WHERE replacement.CivUniqueUnitType = Units.UnitType
        ), original.BaseMoves)) END
    FROM AnthroOriginalMovement original JOIN AnthroCalendar calendar ON calendar.Age = original.Age
    WHERE original.UnitType = Units.UnitType
);

UPDATE Units SET BaseMoves = 2 WHERE UnitType IN (
    SELECT original.UnitType FROM AnthroOriginalMovement original
    JOIN AnthroCalendar calendar ON calendar.Age = original.Age
    WHERE original.BaseMoves > 2 AND original.UnitType LIKE 'UNIT_ANTHRO_RESEARCH_%'
) AND Domain = 'DOMAIN_LAND';

DELETE FROM ProgressionTreeNodeUnlocks
WHERE TargetType IN ('UNIT_ANTHRO_RAIDER', 'UNIT_ANTHRO_CLUBMAN');
UPDATE Unit_Stats SET Combat = (SELECT Combat FROM Unit_Stats WHERE UnitType = 'UNIT_WARRIOR')
WHERE UnitType = 'UNIT_ANTHRO_RAIDER' AND EXISTS (SELECT 1 FROM Unit_Stats WHERE UnitType = 'UNIT_WARRIOR');
UPDATE Units SET CanTrain = 0, CanPurchase = 0 WHERE UnitType = 'UNIT_ANTHRO_CLUBMAN';

INSERT OR IGNORE INTO TraitModifiers (TraitType, ModifierId)
VALUES ('TRAIT_LEADER_MAJOR_CIV', 'MOD_ANTHRO_ROAD_MOVEMENT'),
    ('TRAIT_LEADER_MINOR_CIV', 'MOD_ANTHRO_ROAD_MOVEMENT'),
    ('TRAIT_LEADER_INDEPENDENT', 'MOD_ANTHRO_ROAD_MOVEMENT');

-- The Caravan copies the already-scaled Weapons Shipment price at 27980.
-- A ledger makes this discount exactly once, including repeated action execution.
CREATE TABLE IF NOT EXISTS AnthroShipmentBeforeThirdCosts (
    Age TEXT NOT NULL, UnitType TEXT NOT NULL, YieldType TEXT NOT NULL, Cost INTEGER NOT NULL,
    PRIMARY KEY (Age, UnitType, YieldType)
);
INSERT OR IGNORE INTO AnthroShipmentBeforeThirdCosts
SELECT calendar.Age, cost.UnitType, cost.YieldType, cost.Cost
FROM Unit_Costs cost CROSS JOIN AnthroCalendar calendar
WHERE cost.UnitType IN ('UNIT_ANTHRO_FOOD_SHIPMENT',
    'UNIT_ANTHRO_WEAPONS_SHIPMENT', 'UNIT_ANTHRO_CARAVAN');
UPDATE Unit_Costs SET Cost = (
    SELECT MAX(1, original.Cost / 3) FROM AnthroShipmentBeforeThirdCosts original
    JOIN AnthroCalendar calendar ON calendar.Age = original.Age
    WHERE original.UnitType = Unit_Costs.UnitType AND original.YieldType = Unit_Costs.YieldType
)
WHERE UnitType IN ('UNIT_ANTHRO_FOOD_SHIPMENT',
    'UNIT_ANTHRO_WEAPONS_SHIPMENT', 'UNIT_ANTHRO_CARAVAN');
