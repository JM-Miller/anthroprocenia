CREATE TEMP VIEW AnthroCityProjects AS
SELECT ProjectType FROM Projects
WHERE TownOnly = 0 AND TownDefault = 0 AND ExclusiveSpecialization = 0;

-- Neutralize positive strategy overrides, including the native space-race project bias.
UPDATE AiFavoredItems SET Value = 0, Favored = 0
WHERE Value > 0
  AND ListType IN (SELECT ListType FROM AiLists WHERE System = 'ProjectBiases')
  AND Item IN (SELECT ProjectType FROM AnthroCityProjects);

INSERT OR IGNORE INTO AiListTypes (ListType) VALUES ('Anthro City Project Production');
INSERT OR IGNORE INTO AiLists (ListType, LeaderType, System)
VALUES ('Anthro City Project Production', 'TRAIT_LEADER_MAJOR_CIV', 'ProjectBiases');
INSERT INTO AiFavoredItems (ListType, Item, Value, Favored)
SELECT 'Anthro City Project Production', ProjectType, -95, 0 FROM AnthroCityProjects AS project
WHERE NOT EXISTS (SELECT 1 FROM AiFavoredItems
  WHERE ListType = 'Anthro City Project Production' AND Item = project.ProjectType);
UPDATE AiFavoredItems SET Value = -95, Favored = 0
WHERE ListType = 'Anthro City Project Production'
  AND Item IN (SELECT ProjectType FROM AnthroCityProjects);
DROP VIEW AnthroCityProjects;
