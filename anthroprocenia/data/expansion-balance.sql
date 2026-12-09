-- Native progression percentages are integers: 3% is the selected approximation to 20% / 8.
-- No minimum settlement population gates founder training: realistic-speed growth pacing
-- otherwise locks every civilization out of settlers for the first hundreds of turns.
UPDATE Units
SET PrereqPopulation = 0
WHERE EXISTS (SELECT 1 FROM TypeTags WHERE Type = Units.UnitType AND Tag = 'UNIT_CLASS_CREATE_TOWN');
UPDATE Units
SET CostProgressionParam1 = 3
WHERE UnitType = 'UNIT_SETTLER';

UPDATE DiplomacyFavorsGrievancesEventsData
SET Amount = -25
WHERE DiplomacyFavorGrievanceEventType = 'HISTORICAL_EVENT_BORDERS_TOUCH';
