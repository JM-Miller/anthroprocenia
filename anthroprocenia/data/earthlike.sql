-- Fallback only: retain the existing 128x128 Colossal and its YnAMP player limits.
INSERT OR IGNORE INTO Types (Type,Kind) VALUES ('MAPSIZE_ANTHRO_COLOSSAL','KIND_MAPSIZE');
INSERT OR IGNORE INTO Maps (MapSizeType,AllOnLargestLandmass,Continents,DefaultPlayers,
    Description,GridHeight,GridWidth,LakeGenerationFrequency,LakeSizeCutoff,Name,
    NumNaturalWonders,OceanWidth,PlayersLandmass1,PlayersLandmass2,StartSectorCols,StartSectorRows)
SELECT 'MAPSIZE_ANTHRO_COLOSSAL',AllOnLargestLandmass,Continents,DefaultPlayers,
    'LOC_ANTHRO_COLOSSAL_MAP_SIZE_HELP',128,128,LakeGenerationFrequency,LakeSizeCutoff,
    'LOC_ANTHRO_COLOSSAL_MAP_SIZE',NumNaturalWonders,OceanWidth,PlayersLandmass1,
    PlayersLandmass2,StartSectorCols,StartSectorRows
FROM Maps WHERE MapSizeType='MAPSIZE_HUGE';
