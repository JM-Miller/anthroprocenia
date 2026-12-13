-- Native environmental disasters only; plague remains controlled by native crises.
-- OccurrencesPerAge is a scheduling target, not a guaranteed event count:
-- native terrain eligibility, spacing, immunity and game-speed rules still apply.
UPDATE RandomEventFrequencies
SET OccurrencesPerAge = OccurrencesPerAge * 5.0
WHERE RandomEventType IN (
    SELECT RandomEventType FROM RandomEvents
    WHERE EventClass IN (
        'CLASS_FLOOD', 'CLASS_VOLCANO', 'CLASS_BLIZZARD', 'CLASS_DUSTSTORM',
        'CLASS_TORNADO', 'CLASS_THUNDERSTORM', 'CLASS_HURRICANE'
    )
);

-- Double native pillage chances and unit HP damage. Chances cannot exceed 100%;
-- HP damage deliberately has no survival cap, allowing native disaster deaths.
UPDATE RandomEventDamages
SET Percentage = MIN(100, Percentage * 2),
    MinHP = MinHP * 2,
    MaxHP = MaxHP * 2
WHERE DamageType IN ('CONSTRUCTIBLE_DAMAGED', 'UNIT_DAMAGED')
AND RandomEventType IN (
    SELECT RandomEventType FROM RandomEvents
    WHERE EventClass IN (
        'CLASS_FLOOD', 'CLASS_VOLCANO', 'CLASS_BLIZZARD', 'CLASS_DUSTSTORM',
        'CLASS_TORNADO', 'CLASS_THUNDERSTORM', 'CLASS_HURRICANE'
    )
);

-- Regional disaster origins are supplemented by ui/disasters/anthroprocenia-southern-storms.js
-- through the native Game.RandomEvents.applyEvent entry point used by FireTuner.
