-- A settlement gains one resident about every ten calendar years. Native growth
-- needs Flat + Scalar * residents (+ Exponent / 100 * residents squared) food,
-- multiplied by the speed's cost multiplier. The target is ten years of the
-- reference harvest for the Age: a base harvest plus a share per resident. Whole
-- numbers round down, so rounding never slows growth below that pace.
CREATE TEMP VIEW AnthroGrowthPace AS
SELECT calendar.Age,
    CASE calendar.Age WHEN 'AGE_ANTIQUITY' THEN 10.0 WHEN 'AGE_EXPLORATION' THEN 25.0 ELSE 40.0 END AS BaseFood,
    CASE calendar.Age WHEN 'AGE_ANTIQUITY' THEN 1.5 WHEN 'AGE_EXPLORATION' THEN 2.0 ELSE 2.5 END AS FoodPerResident,
    -- Years per turn: twelve calendar months at Realistic x1, multiplied by the speed factor.
    calendar.Months * CAST(factor.Value AS REAL) / 12.0 AS YearsPerTurn,
    speed.CostMultiplier / 100.0 AS SpeedMultiplier
FROM AnthroCalendar AS calendar CROSS JOIN GlobalParameters AS factor JOIN GameSpeeds AS speed
    ON speed.GameSpeedType = CASE WHEN CAST(factor.Value AS INTEGER) = 1 THEN 'GAMESPEED_STANDARD'
        ELSE 'GAMESPEED_ANTHRO_REALISTIC_X' || factor.Value END
WHERE factor.Name = 'ANTHRO_REALISTIC_SPEED_FACTOR';
UPDATE AgeGrowthBalances SET
    Flat = (SELECT MAX(1, CAST(10.0 / YearsPerTurn * BaseFood / SpeedMultiplier AS INTEGER)) FROM AnthroGrowthPace),
    Scalar = (SELECT CAST(10.0 / YearsPerTurn * FoodPerResident / SpeedMultiplier AS INTEGER) FROM AnthroGrowthPace),
    Exponent = 0
WHERE Age = (SELECT Age FROM AnthroGrowthPace);
DROP VIEW AnthroGrowthPace;
