-- Native and generated descriptions also contain literal cap bonuses. Only a
-- positive integer immediately before the cap icon/label is changed; Amount
-- placeholders, penalties, other yields and numbers in the same text survive.
CREATE TABLE IF NOT EXISTS AnthroSettlementCapTextOriginals (
    Language TEXT NOT NULL,
    Tag TEXT NOT NULL,
    Text TEXT NOT NULL,
    PRIMARY KEY (Language, Tag)
);

INSERT OR IGNORE INTO AnthroSettlementCapTextOriginals
SELECT Language, Tag, Text FROM LocalizedText
WHERE Language = 'en_US' AND instr(Text, '+') > 0
    AND (instr(Text, '[icon:SETTLEMENT_LIMIT]') > 0
         OR instr(Text, ' Settlement Limit') > 0);

WITH RECURSIVE Parts(Language, Tag, Remaining, Part, Position) AS (
    SELECT Language, Tag, Text || '+', '', 0
    FROM AnthroSettlementCapTextOriginals
    UNION ALL
    SELECT Language, Tag,
        substr(Remaining, instr(Remaining, '+') + 1),
        substr(Remaining, 1, instr(Remaining, '+') - 1), Position + 1
    FROM Parts WHERE instr(Remaining, '+') > 0
), Numbers AS (
    SELECT *, substr(Part, 1, instr(Part, ' ') - 1) AS Number,
        substr(Part, instr(Part, ' ')) AS Suffix
    FROM Parts WHERE Position > 0
), Patched AS (
    SELECT Language, Tag, Position,
        CASE WHEN Position > 1 AND CAST(Number AS INTEGER) > 0
            AND CAST(CAST(Number AS INTEGER) AS TEXT) = Number
            AND (Suffix LIKE ' [icon:SETTLEMENT_LIMIT]%'
                 OR Suffix LIKE ' Settlement Limit%')
        THEN (CAST(Number AS INTEGER) * 3) || Suffix ELSE Part END AS Part
    FROM Numbers
), Descriptions AS (
    SELECT Language, Tag, group_concat(Part, '+') AS Text
    FROM (SELECT * FROM Patched ORDER BY Language, Tag, Position)
    GROUP BY Language, Tag
)
UPDATE LocalizedText
SET Text = (SELECT d.Text FROM Descriptions d
            WHERE d.Language = LocalizedText.Language AND d.Tag = LocalizedText.Tag)
WHERE EXISTS (SELECT 1 FROM Descriptions d
              WHERE d.Language = LocalizedText.Language AND d.Tag = LocalizedText.Tag);
