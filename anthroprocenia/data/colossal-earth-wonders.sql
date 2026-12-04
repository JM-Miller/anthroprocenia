-- Authored Earth sites retain functional waterfall/volcano tags and native footprints.
DELETE FROM TypeTags
WHERE Type IN (SELECT FeatureType FROM AnthroColossalEarthWonders)
  AND Type <> 'FEATURE_MAPU_A_VAEA_BLOWHOLES'
  AND Tag IN ('ADJACENTMOUNTAIN','NOTADJACENTMOUNTAIN','NOTADJACENTTORIVER',
    'ADJACENTTOSAMEBIOME','NOTNEARCOAST','NEARCOAST','ADJACENTTOLAND','ADJACENTTOCOAST',
    'NOTADJACENTTOLAND','ADJACENTCLIFF','NOLANDOPPOSITECLIFF','ADJACENTTOSAMETERRAIN',
    'NOTADJACENTTOICE','SHALLOWWATER','SIMALARELEVATION');
UPDATE Features SET MinimumElevation=0,MaximumElevation=0
WHERE FeatureType IN (SELECT FeatureType FROM AnthroColossalEarthWonders);
UPDATE Feature_NaturalWonders SET NoRiver=0
WHERE FeatureType IN (SELECT FeatureType FROM AnthroColossalEarthWonders);
