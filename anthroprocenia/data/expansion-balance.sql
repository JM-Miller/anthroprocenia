-- Native progression percentages are integers: 3% is the selected approximation to 20% / 8.
-- Founders need a home settlement of two population. Realistic growth pacing
-- (realistic-growth.sql) adds a resident about every ten years, so the gate
-- clears within the first decades instead of locking founders out for centuries.
UPDATE Units
SET PrereqPopulation = 2
WHERE EXISTS (SELECT 1 FROM TypeTags WHERE Type = Units.UnitType AND Tag = 'UNIT_CLASS_CREATE_TOWN');
UPDATE Units
SET CostProgressionParam1 = 3
WHERE UnitType = 'UNIT_SETTLER';

UPDATE DiplomacyFavorsGrievancesEventsData
SET Amount = -25
WHERE DiplomacyFavorGrievanceEventType = 'HISTORICAL_EVENT_BORDERS_TOUCH';
