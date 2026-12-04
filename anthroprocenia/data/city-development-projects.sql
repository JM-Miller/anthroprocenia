INSERT INTO Types (Type, Kind)
SELECT 'PROJECT_ANTHRO_DEVELOP_' || substr(YieldType, 7), 'KIND_PROJECT'
FROM Yields WHERE YieldType IN ('YIELD_FOOD', 'YIELD_PRODUCTION', 'YIELD_GOLD', 'YIELD_SCIENCE', 'YIELD_CULTURE', 'YIELD_HAPPINESS');

INSERT INTO Projects
(ProjectType, Name, ShortName, Description, Cost, CostProgressionModel, CostProgressionParam1, CityOnly, RequiresUnlock)
SELECT Type, 'LOC_' || Type || '_NAME', 'LOC_' || Type || '_NAME', 'LOC_' || Type || '_DESCRIPTION',
180, 'COST_PROGRESSION_PREVIOUS_COPIES', 120, 1, 0
FROM Types WHERE Type GLOB 'PROJECT_ANTHRO_DEVELOP_*';

INSERT INTO Types (Type, Kind) VALUES ('MODIFIER_ANTHRO_CITY_DEVELOPMENT', 'KIND_MODIFIER');
INSERT INTO DynamicModifiers (ModifierType, CollectionType, EffectType)
VALUES ('MODIFIER_ANTHRO_CITY_DEVELOPMENT', 'COLLECTION_OWNER', 'EFFECT_CITY_ADJUST_YIELD');

INSERT INTO Modifiers (ModifierId, ModifierType, Permanent)
SELECT ProjectType || '_COMPLETION', 'MODIFIER_ANTHRO_CITY_DEVELOPMENT', 1
FROM Projects WHERE ProjectType GLOB 'PROJECT_ANTHRO_DEVELOP_*';

INSERT INTO ModifierArguments (ModifierId, Name, Value)
SELECT ProjectType || '_COMPLETION', 'Amount', '1'
FROM Projects WHERE ProjectType GLOB 'PROJECT_ANTHRO_DEVELOP_*';
INSERT INTO ModifierArguments (ModifierId, Name, Value)
SELECT ProjectType || '_COMPLETION', 'YieldType', replace(ProjectType, 'PROJECT_ANTHRO_DEVELOP_', 'YIELD_')
FROM Projects WHERE ProjectType GLOB 'PROJECT_ANTHRO_DEVELOP_*';

INSERT INTO ProjectCompletionModifiers (ProjectType, ModifierId)
SELECT ProjectType, ProjectType || '_COMPLETION'
FROM Projects WHERE ProjectType GLOB 'PROJECT_ANTHRO_DEVELOP_*';
