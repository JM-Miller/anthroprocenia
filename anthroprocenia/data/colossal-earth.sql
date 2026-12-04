INSERT OR IGNORE INTO Types(Type,Kind) VALUES ('MAPSIZE_ANTHRO_COLOSSAL','KIND_MAPSIZE');
INSERT OR REPLACE INTO Maps(MapSizeType,AllOnLargestLandmass,Continents,DefaultPlayers,Description,
    GridHeight,GridWidth,LakeGenerationFrequency,LakeSizeCutoff,Name,NumNaturalWonders,OceanWidth,
    PlayersLandmass1,PlayersLandmass2,StartSectorCols,StartSectorRows)
SELECT 'MAPSIZE_ANTHRO_COLOSSAL',AllOnLargestLandmass,Continents,63,'LOC_ANTHRO_COLOSSAL_MAP_SIZE_HELP',
    128,128,LakeGenerationFrequency,LakeSizeCutoff,'LOC_ANTHRO_COLOSSAL_MAP_SIZE',19,OceanWidth,32,31,9,7
FROM Maps WHERE MapSizeType='MAPSIZE_HUGE';

CREATE TABLE IF NOT EXISTS AnthroEarthRegions(
    MapName TEXT, Region TEXT, X INTEGER, Y INTEGER, Width INTEGER, Height INTEGER);
