-- Native fleet packing; retain each hull's military identity and combat data.
INSERT OR IGNORE INTO Types (Type, Kind)
VALUES ('ABILITY_ANTHRO_NAVAL_TRANSPORT', 'KIND_ABILITY');

INSERT OR IGNORE INTO Tags (Tag, Category)
VALUES ('UNIT_CLASS_ANTHRO_NAVAL_TRANSPORT', 'UNIT_CLASS');

INSERT OR IGNORE INTO UnitAbilities (UnitAbilityType, Inactive)
VALUES ('ABILITY_ANTHRO_NAVAL_TRANSPORT', 0);

INSERT OR IGNORE INTO UnitClass_Abilities (UnitClassType, UnitAbilityType)
VALUES ('UNIT_CLASS_ANTHRO_NAVAL_TRANSPORT', 'ABILITY_ANTHRO_NAVAL_TRANSPORT');

INSERT OR IGNORE INTO UnitAbilityModifiers (UnitAbilityType, ModifierId)
VALUES ('ABILITY_ANTHRO_NAVAL_TRANSPORT', 'MOD_ANTHRO_NAVAL_TRANSPORT');
-- CanPurchase defaults to true even on automated trade-route vehicles.
-- Controllable generated ships (including treasure fleets) are not trade routes.
CREATE TEMP TABLE AnthroNavalTransportRoster AS
SELECT UnitType FROM Units
WHERE Domain = 'DOMAIN_SEA'
  AND (CanTrain = 1 OR (CanPurchase = 1 AND MustPurchase = 1)
       OR NOT EXISTS (
           SELECT 1 FROM TypeTags
           WHERE Type = Units.UnitType
             AND Tag IN ('UNIT_CLASS_TRADE_ROUTE', 'UNIT_CLASS_SEA_TRADE_ROUTE')
       ));

UPDATE Units
SET FormationClass = 'FORMATION_CLASS_COMMAND',
    CanEarnExperience = 1,
    PromotionClass = COALESCE(PromotionClass, 'PROMOTION_CLASS_ANTHRO_NAVAL_TRANSPORT')
WHERE UnitType IN (SELECT UnitType FROM AnthroNavalTransportRoster);

INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_COMMAND' FROM AnthroNavalTransportRoster;
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_COMMAND_RADIUS' FROM AnthroNavalTransportRoster;
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_FLEET_COMMANDER' FROM AnthroNavalTransportRoster;
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_ANTHRO_NAVAL_TRANSPORT' FROM AnthroNavalTransportRoster;

INSERT OR REPLACE INTO AnthroCargoDefaults (UnitType, Capacity)
SELECT unit.UnitType, CASE
    WHEN unit.UnitType = 'UNIT_ANTHRO_WAR_CANOES' THEN 1
    WHEN unit.UnitType IN ('UNIT_GALLEY', 'UNIT_QUADRIREME') THEN 2
    WHEN unit.UnitType IN ('UNIT_COG', 'UNIT_CARRACK') THEN 3
    WHEN unit.UnitType IN ('UNIT_GALLEON', 'UNIT_SHIP_OF_THE_LINE', 'UNIT_SHIP_OF_LINE') THEN 4
    WHEN unit.UnitType IN ('UNIT_DREADNOUGHT', 'UNIT_DREADNAUGHT', 'UNIT_BATTLESHIP') THEN 5
    WHEN calendar.Age = 'AGE_ANTIQUITY' THEN 2
    WHEN calendar.Age = 'AGE_EXPLORATION' THEN CASE WHEN unit.Tier <= 2 THEN 3 ELSE 4 END
    ELSE CASE WHEN unit.Tier = 1 THEN 4 ELSE 5 END END
FROM Units AS unit JOIN AnthroNavalTransportRoster USING (UnitType) CROSS JOIN AnthroCalendar AS calendar;
INSERT OR IGNORE INTO TypeTags (Type, Tag)
SELECT UnitType, 'UNIT_CLASS_ANTHRO_CARGO_COMMANDER' FROM AnthroNavalTransportRoster;
DELETE FROM TypeTags WHERE Type IN (SELECT UnitType FROM AnthroNavalTransportRoster)
AND Tag GLOB 'UNIT_CLASS_ANTHRO_CARGO_MIN_[2-5]';
INSERT INTO TypeTags (Type, Tag)
SELECT defaults.UnitType, 'UNIT_CLASS_ANTHRO_CARGO_MIN_' || rank.Value
FROM AnthroCargoDefaults AS defaults JOIN AnthroNavalTransportRoster USING (UnitType)
CROSS JOIN (SELECT 2 AS Value UNION ALL SELECT 3 UNION ALL SELECT 4 UNION ALL SELECT 5) AS rank
WHERE defaults.Capacity >= rank.Value;
INSERT OR IGNORE INTO UnitPromotionClassSets (PromotionClassType, UnitPromotionDisciplineType)
SELECT DISTINCT PromotionClass, 'DISCIPLINE_ANTHRO_CARGO_HANDLING' FROM Units
WHERE UnitType IN (SELECT UnitType FROM AnthroNavalTransportRoster);

DROP TABLE AnthroNavalTransportRoster;

-- This native whitelist includes navigable-river tiles, not ordinary river edges.
-- Keep UnitEmbarkationTypes and their unlocks; naval movement uses separate data.
DELETE FROM EmbarkationValidTerrains;

-- Settlement founders are the one exception: native operations cannot plan fleet
-- packing on their own, so without direct water entry settlers stall against
-- navigable rivers and island shores (observed as permanent no-path founding
-- operations). Founders and their unique replacements receive a dedicated
-- embarkation type with the full native water whitelist; every other land unit
-- still depends on naval transports.
INSERT OR IGNORE INTO Types (Type, Kind)
VALUES ('UNIT_EMBARKATION_ANTHRO_FOUNDER', 'KIND_EMBARKATION');
INSERT OR IGNORE INTO UnitEmbarkationTypes (EmbarkationType, Name)
VALUES ('UNIT_EMBARKATION_ANTHRO_FOUNDER', 'LOC_UNIT_EMBARKATION_ANTHRO_FOUNDER_NAME');
INSERT OR IGNORE INTO EmbarkationValidTerrains (EmbarkationType, TerrainType) VALUES
('UNIT_EMBARKATION_ANTHRO_FOUNDER', 'TERRAIN_NAVIGABLE_RIVER'),
('UNIT_EMBARKATION_ANTHRO_FOUNDER', 'TERRAIN_COAST'),
('UNIT_EMBARKATION_ANTHRO_FOUNDER', 'TERRAIN_OCEAN');
INSERT OR IGNORE INTO GameModifiers (ModifierId) VALUES ('MOD_ANTHRO_FOUNDER_PLAYERS');
