UPDATE ProgressionTreeNodes
SET Cost = ROUND(Cost * 10.0 / 9.0),
    RepeatableCostProgressionParam1 = CASE
        WHEN RepeatableCostProgressionModel = 'COST_PROGRESSION_PREVIOUS_COPIES'
        THEN ROUND(RepeatableCostProgressionParam1 * 10.0 / 9.0) ELSE RepeatableCostProgressionParam1 END
WHERE ProgressionTree IN (
    SELECT ProgressionTreeType FROM ProgressionTrees
    WHERE SystemType IN ('SYSTEM_TECH', 'SYSTEM_CULTURE')
);

UPDATE ProgressionTrees
SET CostProgressionParam1 = ROUND(CostProgressionParam1 * 10.0 / 9.0)
WHERE SystemType IN ('SYSTEM_TECH', 'SYSTEM_CULTURE')
  AND CostProgressionModel = 'COST_PROGRESSION_PREVIOUS_COPIES';
