UPDATE ProgressionTreeNodes
SET Cost = ROUND(Cost * 10.0 / 9.0),
    RepeatableCostProgressionParam1 = CASE
        WHEN RepeatableCostProgressionModel = 'COST_PROGRESSION_PREVIOUS_COPIES'
        THEN ROUND(RepeatableCostProgressionParam1 * 10.0 / 9.0) ELSE RepeatableCostProgressionParam1 END
WHERE ProgressionTree GLOB 'TREE_TECH_*'
   OR ProgressionTree GLOB 'TREE_CIVICS_*'
   OR ProgressionTree GLOB 'TREE_ANTHRO_*';
