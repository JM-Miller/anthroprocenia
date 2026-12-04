import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { DatabaseSync } from 'node:sqlite';

const root = new URL('../anthroprocenia/', import.meta.url);
const sql = await readFile(new URL('data/research-costs.sql', root), 'utf8');

test('research costs divide the previous final cost by nine with integer rounding, including repeatable increments only', () => {
  const db = new DatabaseSync(':memory:');
  try {
    db.exec(`CREATE TABLE ProgressionTrees(ProgressionTreeType TEXT, SystemType TEXT,
      CostProgressionModel TEXT, CostProgressionParam1 INTEGER);
      CREATE TABLE ProgressionTreeNodes(ProgressionTreeNodeType TEXT, ProgressionTree TEXT,
      Cost INTEGER, RepeatableCostProgressionModel TEXT, RepeatableCostProgressionParam1 INTEGER);
      INSERT INTO ProgressionTrees VALUES
      ('tech','SYSTEM_TECH','COST_PROGRESSION_PREVIOUS_COPIES',7),
      ('civic','SYSTEM_CULTURE','NO_COST_PROGRESSION',9),
      ('promotion','SYSTEM_PROMOTION','COST_PROGRESSION_PREVIOUS_COPIES',5);
      INSERT INTO ProgressionTreeNodes VALUES
      ('base','tech',13,'NO_PROGRESSION_MODEL',2),
      ('added','civic',1,'NO_PROGRESSION_MODEL',0),
      ('future','tech',27,'COST_PROGRESSION_PREVIOUS_COPIES',11),
      ('free','civic',0,'NO_PROGRESSION_MODEL',0),
      ('commander','promotion',20,'COST_PROGRESSION_PREVIOUS_COPIES',4);`);
    db.exec(sql);
    assert.deepEqual(db.prepare('SELECT Cost, RepeatableCostProgressionParam1 FROM ProgressionTreeNodes ORDER BY rowid').all()
      .map(row => [row.Cost, row.RepeatableCostProgressionParam1]), [[14, 2], [1, 0], [30, 12], [0, 0], [20, 4]]);
    assert.deepEqual(db.prepare('SELECT CostProgressionParam1 FROM ProgressionTrees ORDER BY rowid').all()
      .map(row => row.CostProgressionParam1), [8, 9, 5]);
  } finally { db.close(); }
});

test('research scaling runs after calendar and expansion in gameplay and previews', async () => {
  const manifest = await readFile(new URL('anthroprocenia.modinfo', root), 'utf8');
  const groups = [...manifest.matchAll(/<ActionGroup\b[^>]*>[\s\S]*?<\/ActionGroup>/g)].map(match => match[0]);
  const loadOrder = id => Number(groups.find(group => group.includes(`id="${id}"`)).match(/<LoadOrder>(\d+)<\/LoadOrder>/)[1]);
  for (const age of ['antiquity', 'exploration', 'modern']) {
    assert.equal(loadOrder('progression-expansion'), 20000);
    assert.equal(loadOrder(`progression-content-${age}`), 20001);
    assert.equal(loadOrder(`realistic-${age}`), 20002);
    assert.ok(loadOrder(`realistic-${age}`) > loadOrder('progression-expansion'), 'generation must not overwrite calendar-scaled costs');
    assert.ok(loadOrder(`realistic-${age}`) > loadOrder(`progression-content-${age}`));
    assert.ok(loadOrder(`realistic-${age}`) < loadOrder('research-costs'));
  }
  for (const scope of ['game', 'shell']) {
    const path = scope === 'game' ? 'data/research-costs.sql' : 'config/ResearchCosts.sql';
    const action = [...manifest.matchAll(/<ActionGroup\b[^>]*>[\s\S]*?<\/ActionGroup>/g)]
      .map(match => match[0]).find(group => group.includes(`scope="${scope}"`) && group.includes(`<Item>${path}</Item>`));
    assert.ok(action);
    assert.match(action, /<LoadOrder>21000<\/LoadOrder>/);
  }
});

test('frontend costs work without gameplay-only tree metadata and leave promotions alone', async () => {
  const preview = await readFile(new URL('config/ResearchCosts.sql', root), 'utf8');
  const db = new DatabaseSync(':memory:');
  try {
    db.exec(`CREATE TABLE ProgressionTreeNodes(ProgressionTree TEXT, Cost INTEGER,
      RepeatableCostProgressionModel TEXT, RepeatableCostProgressionParam1 INTEGER);
      INSERT INTO ProgressionTreeNodes VALUES
      ('TREE_TECH_AQ',13,'COST_PROGRESSION_PREVIOUS_COPIES',7),
      ('TREE_CIVICS_AQ_HAN',9,'NO_COST_PROGRESSION',2),
      ('TREE_ANTHRO_BRITONS',5,'NO_COST_PROGRESSION',0),
      ('TREE_PROMOTION_ARMY',8,'COST_PROGRESSION_PREVIOUS_COPIES',4);`);
    db.exec(preview);
    assert.deepEqual(db.prepare('SELECT Cost, RepeatableCostProgressionParam1 FROM ProgressionTreeNodes ORDER BY rowid')
      .all().map(row => [row.Cost, row.RepeatableCostProgressionParam1]), [[14, 8], [10, 2], [6, 0], [8, 4]]);
  } finally { db.close(); }
});
