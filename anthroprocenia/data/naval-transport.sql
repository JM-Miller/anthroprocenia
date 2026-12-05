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

DROP TABLE AnthroNavalTransportRoster;

-- This native whitelist includes navigable-river tiles, not ordinary river edges.
-- Keep UnitEmbarkationTypes and their unlocks; naval movement uses separate data.
DELETE FROM EmbarkationValidTerrains;
