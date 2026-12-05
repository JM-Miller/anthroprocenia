-- Keep painted civilization scenes instead of the world-view/skybox fallback.
INSERT INTO SibClsCivScenes (CivilizationType, KeepBackground, ForceSkybox)
SELECT CivilizationType, 1, 0 FROM Civilizations
WHERE 1
ON CONFLICT (CivilizationType) DO UPDATE SET KeepBackground = 1, ForceSkybox = 0;
UPDATE SibClsCivScenes SET KeepBackground = 1, ForceSkybox = 0
WHERE CivilizationType = 'DEFAULT';
