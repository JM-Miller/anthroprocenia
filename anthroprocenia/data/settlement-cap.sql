-- Native age starting caps are Amount arguments of this effect too (Minimum in
-- later ages), not a GlobalParameter. Keep dynamic argument Type/Extra intact.
CREATE TABLE IF NOT EXISTS AnthroSettlementCapOriginals (
    ModifierId TEXT NOT NULL PRIMARY KEY,
    Value TEXT NOT NULL
);

INSERT OR IGNORE INTO AnthroSettlementCapOriginals (ModifierId, Value)
SELECT a.ModifierId, a.Value
FROM ModifierArguments a
JOIN Modifiers m ON m.ModifierId = a.ModifierId
JOIN DynamicModifiers d ON d.ModifierType = m.ModifierType
WHERE d.EffectType = 'EFFECT_PLAYER_ADJUST_SETTLEMENT_CAP'
    AND a.Name = 'Amount' AND CAST(a.Value AS REAL) > 0;

UPDATE ModifierArguments
SET Value = (
    SELECT CAST(o.Value AS NUMERIC) * 3
    FROM AnthroSettlementCapOriginals o
    WHERE o.ModifierId = ModifierArguments.ModifierId
)
WHERE Name = 'Amount'
    AND EXISTS (
        SELECT 1 FROM AnthroSettlementCapOriginals o
        JOIN Modifiers m ON m.ModifierId = o.ModifierId
        JOIN DynamicModifiers d ON d.ModifierType = m.ModifierType
        WHERE o.ModifierId = ModifierArguments.ModifierId
            AND d.EffectType = 'EFFECT_PLAYER_ADJUST_SETTLEMENT_CAP'
            AND ModifierArguments.Value = o.Value
    );
