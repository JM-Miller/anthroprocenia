INSERT INTO AiFavoredItems (ListType, Item, Value)
VALUES ('Anthro Commander Recruitment', 'UNIT_ANTHRO_CARAVAN', 500);
INSERT OR IGNORE INTO Tags (Tag, Category)
VALUES ('UNIT_CLASS_ANTHRO_AI_CARAVAN', 'UNIT_CLASS');
INSERT OR IGNORE INTO TypeTags (Type, Tag) VALUES
('UNIT_ANTHRO_CARAVAN', 'UNIT_CLASS_ANTHRO_AI_SHIPMENT'),
('UNIT_ANTHRO_CARAVAN', 'UNIT_CLASS_ANTHRO_AI_CARAVAN');
INSERT INTO OpTeamRequirements (TeamName, ClassTag, MinNumber, MaxNumber)
VALUES ('Anthro Supply Depot', 'UNIT_CLASS_ANTHRO_AI_CARAVAN', 0, 1);
UPDATE AiOperationTeams SET MaxUnits = MAX(MaxUnits, 5)
WHERE OperationName = 'Anthro Supply Depot' AND TeamName = 'Anthro Supply Depot';
