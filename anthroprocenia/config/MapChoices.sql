-- Limit new-game choices only; keep map scripts and map-scoped options for existing saves.
DELETE FROM Maps WHERE File NOT IN (
    '{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js',
    '{anthroprocenia_map_history}maps/colossal-earth/anthro-colossal-earth-map.js'
);
UPDATE Parameters SET DefaultValue = (
    SELECT File FROM Maps WHERE Domain = Parameters.Domain
    ORDER BY CASE WHEN File = '{anthroprocenia_map_history}maps/colossal-earth/anthro-colossal-earth-map.js'
        THEN 0 ELSE 1 END LIMIT 1
)
WHERE ParameterID = 'Map' AND EXISTS (SELECT 1 FROM Maps WHERE Domain = Parameters.Domain);
