DELETE FROM StartPosition WHERE MapName = 'AnthroColossalEarth';
INSERT INTO StartPosition
  (MapName, MapScript, Civilization, Leader, DisabledByCivilization, DisabledByLeader,
   AlternateStart, UnlockRadius, UnlockIgnoreCoast, UnlockDisabled, X, Y)
SELECT 'AnthroColossalEarth', NULL, s.Civilization, s.Leader, s.DisabledByCivilization, s.DisabledByLeader,
  s.AlternateStart, s.UnlockRadius, s.UnlockIgnoreCoast, s.UnlockDisabled, p.LandX, p.LandY
FROM StartPosition s JOIN AnthroColossalEarthCoordinates p ON p.SourceX = s.X AND p.SourceY = s.Y
WHERE s.MapName = 'GiantEarth' AND p.LandX IS NOT NULL AND p.LandY IS NOT NULL
  AND (s.MapScript IS NULL OR s.MapScript = '{ged-ynamp}maps/giant-earth-map/giant-earth-map.js')
  AND NOT EXISTS (SELECT 1 FROM AnthroColossalEarthStarts h WHERE h.Civilization = s.Civilization);

INSERT INTO StartPosition(MapName, Civilization, X, Y, AlternateStart)
SELECT 'AnthroColossalEarth', h.Civilization, h.X, h.Y, h.AlternateStart
FROM AnthroColossalEarthStarts h
WHERE EXISTS (SELECT 1 FROM Civilizations c WHERE c.CivilizationType = h.Civilization);

DELETE FROM NaturalWonderPosition WHERE MapName = 'AnthroColossalEarth';
INSERT INTO NaturalWonderPosition
  (MapName, MapScript, FeatureType, TerrainType, X, Y, Direction, SearchRadius, PreservePlacementRule)
SELECT 'AnthroColossalEarth', NULL, s.FeatureType, s.TerrainType, p.X, p.Y,
  s.Direction, MAX(s.SearchRadius, 2), s.PreservePlacementRule
FROM NaturalWonderPosition s JOIN AnthroColossalEarthCoordinates p ON p.SourceX = s.X AND p.SourceY = s.Y
WHERE s.MapName = 'GiantEarth'
  AND (s.MapScript IS NULL OR s.MapScript = '{ged-ynamp}maps/giant-earth-map/giant-earth-map.js');

UPDATE NaturalWonderPosition
SET X = (SELECT w.X FROM AnthroColossalEarthWonders w WHERE w.FeatureType = NaturalWonderPosition.FeatureType),
    Y = (SELECT w.Y FROM AnthroColossalEarthWonders w WHERE w.FeatureType = NaturalWonderPosition.FeatureType)
WHERE MapName = 'AnthroColossalEarth'
  AND EXISTS (SELECT 1 FROM AnthroColossalEarthWonders w WHERE w.FeatureType = NaturalWonderPosition.FeatureType);
UPDATE NaturalWonderPosition SET Direction = 0
WHERE MapName = 'AnthroColossalEarth' AND FeatureType = 'FEATURE_MAPU_A_VAEA_BLOWHOLES';

DELETE FROM CityMap WHERE MapName = 'AnthroColossalEarth';
INSERT INTO CityMap(MapName, MapScript, Civilization, CityLocaleName, X, Y, Area)
SELECT 'AnthroColossalEarth', NULL, s.Civilization, s.CityLocaleName, p.X, p.Y, s.Area
FROM CityMap s JOIN AnthroColossalEarthCoordinates p ON p.SourceX = s.X AND p.SourceY = s.Y
WHERE s.MapName = 'GiantEarth'
  AND (s.MapScript IS NULL OR s.MapScript = '{ged-ynamp}maps/giant-earth-map/giant-earth-map.js');

DELETE FROM ExtraPlacement WHERE MapName = 'AnthroColossalEarth';
INSERT INTO ExtraPlacement
  (MapName, MapScript, X, Y, ConfigurationId, ConfigurationValue, RuleSet, Civilization,
   TerrainType, FeatureType, ResourceType, DisabledByFeature, Elevation, Quantity)
SELECT 'AnthroColossalEarth', NULL, p.X, p.Y, s.ConfigurationId, s.ConfigurationValue, s.RuleSet, s.Civilization,
  s.TerrainType, s.FeatureType, s.ResourceType, s.DisabledByFeature, s.Elevation, s.Quantity
FROM ExtraPlacement s JOIN AnthroColossalEarthCoordinates p ON p.SourceX = s.X AND p.SourceY = s.Y
WHERE s.MapName = 'GiantEarth'
  AND (s.MapScript IS NULL OR s.MapScript = '{ged-ynamp}maps/giant-earth-map/giant-earth-map.js');
