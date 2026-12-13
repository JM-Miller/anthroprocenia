-- Load after OversizedMaps.sql. Never modify another map or the global map default.
-- The existing Colossal definition wins with YnAMP; provide a native-only fallback.
INSERT OR IGNORE INTO MapSizes (Domain,MapSizeType,Name,Description,MinPlayers,MaxPlayers,MaxHumans,DefaultPlayers,SortIndex)
SELECT Domain,'MAPSIZE_ANTHRO_COLOSSAL','LOC_ANTHRO_COLOSSAL_MAP_SIZE','LOC_ANTHRO_COLOSSAL_MAP_SIZE_HELP',
       MinPlayers,MaxPlayers,MaxHumans,DefaultPlayers,SortIndex+1
FROM MapSizes WHERE MapSizeType='MAPSIZE_HUGE';

CREATE TEMP TABLE EarthlikeSource AS
SELECT File FROM Maps
WHERE File IN ('{anthroprocenia_map_history}maps/anthro-continents-voronoi.js',
               '{base-standard}maps/continents-voronoi.js')
ORDER BY CASE WHEN File LIKE '{anthroprocenia_map_history}%' THEN 0 ELSE 1 END LIMIT 1;

CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM Maps WHERE File IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET File='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js',
    Name='LOC_ANTHRO_EARTHLIKE_NAME', Description='LOC_ANTHRO_EARTHLIKE_HELP', SortIndex=SortIndex+1;
INSERT OR REPLACE INTO Maps SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM Parameters WHERE Key1='Map' AND Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM Parameters
WHERE (Key1='Map' AND Key2 IN (SELECT File FROM EarthlikeSource))
   OR (Key1 IS NULL AND Key2 IS NULL AND ParameterID='MapSize');
UPDATE EarthlikeRows SET Key1='Map', Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
UPDATE EarthlikeRows SET DefaultValue='MAPSIZE_ANTHRO_COLOSSAL', Hidden=0, ReadOnly=0 WHERE ParameterID='MapSize';
INSERT INTO Parameters SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM DomainOverrides WHERE Key1='Map' AND Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM DomainOverrides WHERE Key1='Map' AND Key2 IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO DomainOverrides SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM DomainValues WHERE Key1='Map' AND Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM DomainValues WHERE Key1='Map' AND Key2 IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO DomainValues SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM DomainValueUnions WHERE Key1='Map' AND Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM DomainValueUnions WHERE Key1='Map' AND Key2 IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO DomainValueUnions SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM DomainValueFilters WHERE Key1='Map' AND Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM DomainValueFilters WHERE Key1='Map' AND Key2 IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO DomainValueFilters SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM ConfigurationUpdates WHERE
    (Key1='Map' AND Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js')
    OR (SourceGroup='Map' AND SourceKey='Script' AND SourceValue='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js');
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM ConfigurationUpdates WHERE
    (Key1='Map' AND Key2 IN (SELECT File FROM EarthlikeSource))
    OR (SourceGroup='Map' AND SourceKey='Script' AND SourceValue IN (SELECT File FROM EarthlikeSource));
UPDATE EarthlikeRows SET Key2='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js'
    WHERE Key1='Map' AND Key2 IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET SourceValue='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js'
    WHERE SourceGroup='Map' AND SourceKey='Script' AND SourceValue IN (SELECT File FROM EarthlikeSource);
INSERT INTO ConfigurationUpdates SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;
INSERT INTO ConfigurationUpdates (SourceGroup,SourceKey,SourceValue,TargetGroup,TargetKey,TargetValue,Hash)
VALUES ('Map','Script','{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js',
        'Map','SizeType','MAPSIZE_ANTHRO_COLOSSAL',1);

DELETE FROM SupportedValuesByMap WHERE Map='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM SupportedValuesByMap WHERE Map IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET Map='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO SupportedValuesByMap SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM UnSupportedValuesByMap WHERE Map='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM UnSupportedValuesByMap WHERE Map IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET Map='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO UnSupportedValuesByMap SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM DomainOverridesByMap WHERE Map='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM DomainOverridesByMap WHERE Map IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET Map='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO DomainOverridesByMap SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;

DELETE FROM MapRestrictions WHERE MapFile='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
CREATE TEMP TABLE EarthlikeRows AS SELECT * FROM MapRestrictions WHERE MapFile IN (SELECT File FROM EarthlikeSource);
UPDATE EarthlikeRows SET MapFile='{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js';
INSERT INTO MapRestrictions SELECT * FROM EarthlikeRows;
DROP TABLE EarthlikeRows;
DROP TABLE EarthlikeSource;

INSERT OR REPLACE INTO Parameters
    (Key1,Key2,ParameterID,Name,Description,Domain,Hash,DefaultValue,ConfigurationGroup,
     ConfigurationKey,GroupID,SortIndex)
VALUES ('Map','{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js',
    'CivilizationTSL','LOC_ANTHRO_EARTHLIKE_TSL','LOC_ANTHRO_EARTHLIKE_TSL_HELP',
    'bool',0,1,'Map','CivilizationTSL','MapOptions',121);
