-- Native progression percentages are integers: 3% is the selected approximation to 20% / 8.
UPDATE Units
SET PrereqPopulation = 3, CostProgressionParam1 = 3
WHERE UnitType = 'UNIT_SETTLER';

UPDATE DiplomacyFavorsGrievancesEventsData
SET Amount = -50
WHERE DiplomacyFavorGrievanceEventType = 'HISTORICAL_EVENT_BORDERS_TOUCH';
