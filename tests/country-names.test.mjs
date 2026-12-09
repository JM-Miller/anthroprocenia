import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { runInNewContext } from 'node:vm';
import { territorialCountryIdentities } from '../anthroprocenia/ui/map/anthroprocenia-territorial-identities.js';

const playback = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
const slice = (from, to) => {
  const start = playback.indexOf(from), end = playback.indexOf(to, start);
  assert.ok(start >= 0 && end > start, `missing ${from}`);
  return playback.slice(start, end);
};
const source = [
  slice('const CIV_ENDONYMS', 'function ageEraKey'),
  slice('function eraNameForCiv', '// Culture-specific names'),
  slice('function hashString', '// `used`'),
  slice('const DEFAULT_POLITY_TEMPLATES', 'function rememberCountryName'),
  slice('function countryNameCatalogFor', 'const CIV_SINGULAR_POLITY_NAMES'),
  slice('const CIV_SINGULAR_POLITY_NAMES', 'const CONTINENT_DEMONYMS'),
  slice('const CONTINENT_DEMONYMS', 'function duplicateCivKey'),
  slice('function continentDemonym', 'function countryRegionName'),
  slice('function duplicateCivKey', 'function continentDemonym'),
  slice('function pluralizeCivAdjective', 'const CIV_UI_MAIN_MENU_SELECTOR'),
  'Object.assign(this, { countryName, normalizeCountryName, uniqueCountryNames, shortCountryLabels, countryNamingFacts, countryNameCatalogFor }); this.templates = CIV_POLITY_TEMPLATES; this.countryRoots = CIV_COUNTRY_ROOTS; this.rootAliases = CIV_COUNTRY_ROOT_ALIASES; this.endonyms = CIV_ENDONYMS;',
].join('\n');
const context = {
  replayEraKey: () => '',
  territorialCountryIdentities,
};
runInNewContext(source, context);
const identity = (civ, adjective, government) => ['', civ, adjective, 0, 0, civ.toUpperCase(), '', government];
const name = (civ, adjective, government, cities, capital = 'Capital') =>
  context.countryName(identity(civ, adjective, government), cities, null, '', capital, 5);

test('Orinoco and Taino retain distinct country roots at every settlement tier', () => {
  for (const [key, display] of [['ORINOCO', 'Orinoco'], ['TAINO', 'Taino']]) {
    for (const government of ['', 'Chiefdom', 'Monarchy', 'Classical Republic']) {
      for (const cities of [1, 4, 12]) {
        const record = identity(display, display, government);
        record[5] = `CIVILIZATION_ANTHRO_${key}`;
        let detail;
        const label = context.countryName(record, cities, null, '', 'Capital', 5, 0, [],
          { trace: value => { detail = value; } });
        assert.equal(detail.countryRoot, display);
        assert.ok(label.includes(display), label);
        assert.ok(!label.includes(key === 'ORINOCO' ? 'Taino' : 'Orinoco'), label);
        assert.ok(!label.includes('Exploration'), label);
      }
    }
  }
});

test('Srivajaya requires every exact Sumatra land tile and strictly most of Majapahit land, ignoring owned seas', () => {
  const geography = { regions: [], features: [{ type: 'island', name: 'Sumatra', tiles: [0, 1, 2] }] };
  const terrain = [5, 5, 5, 5, 5, 5, 0, 1, 9, 10];
  const records = new Map([[1, ['', '', '', '', '', 'CIVILIZATION_MAJAPAHIT']]]);
  const frame = new Map([0, 1, 2, 3, 4, 6, 7, 8, 9].map(plot => [plot, 8]));
  const resolve = () => territorialCountryIdentities(frame, geography, terrain, records).get(1);
  assert.equal(resolve().name, 'Srivajaya');
  assert.equal(resolve().adjective, 'Srivajayan');
  let detail;
  assert.equal(context.countryName(records.get(1), 1, null, '', 'Tiny capital', 1, 1, [],
    { territorialIdentity: resolve(), trace: value => { detail = value; } }), 'Srivajaya');
  assert.equal(detail.countryAdjective, 'Srivajayan');
  frame.set(5, 8); assert.equal(resolve(), undefined, 'half of all land is not a majority');
  frame.delete(5); frame.set(2, 16); assert.equal(resolve(), undefined, 'partial control cannot qualify');
  frame.set(2, 8); records.get(1)[5] = 'CIVILIZATION_ROME';
  assert.equal(resolve(), undefined, 'the territorial name belongs only to its listed civilization');
});

test('Piedmont requires all Sardinia plus actual mainland-European land, not another European island', () => {
  const terrain = new Uint8Array(40);
  const islands = [7, 8, 30], mainland = [11, 12, 13, 22];
  for (const plot of [...islands, ...mainland]) terrain[plot] = 5;
  const geography = { width: 10, height: 4, regions: [],
    continents: [{ id: 'continent:europe', name: 'Europe', tiles: [...islands, ...mainland] }],
    features: [{ type: 'island', name: 'Sardinia', tiles: [7, 8] }, { type: 'island', name: 'Britain', tiles: [30] }] };
  for (const civilization of ['FLORENCE', 'PAPAL_STATES', 'VENICE']) {
    const records = new Map([[1, ['', '', '', '', '', `CIVILIZATION_ANTHRO_${civilization}`]]]);
    const frame = new Map([[7, 8], [8, 8], [30, 8]]);
    const resolve = () => territorialCountryIdentities(frame, geography, terrain, records).get(1);
    assert.equal(resolve(), undefined);
    frame.set(11, 8);
    assert.equal(resolve().name, 'Piedmont');
    assert.equal(resolve().adjective, 'Piedmonts');
    frame.delete(8); assert.equal(resolve(), undefined);
  }
});

test('compact duplicate labels use continent adjectives and the Slavs endonym', () => {
  for (const [continent, adjective] of [['Asia', 'Asian'], ['Europe', 'European'], ['Africa', 'African'],
    ['North America', 'North American'], ['South America', 'South American'], ['Australia', 'Australian'],
    ['Oceania', 'Oceanian'], ['Antarctica', 'Antarctic'], ['Eastern Europe', 'Eastern European']]) {
    const names = new Map([[0, 'Thrace'], [1, 'Thrace']]);
    const details = new Map([0, 1].map(owner => [owner, { countryRoot: 'Thrace',
      duplicateContext: { kind: 'continent', continentName: owner === 0 ? continent : 'Eurasia' } }]));
    assert.equal(context.uniqueCountryNames(names, details).get(0), `${adjective} Thrace`);
  }
  const record = identity('Slavs', 'Slavic', 'Monarchy'); record[5] = 'CIVILIZATION_ANTHRO_SLAVIC';
  let detail;
  const label = context.countryName(record, 4, { kind: 'region', region: 'Eastern European' }, '', '', 5, 0, [],
    { trace: value => { detail = { ...value, duplicateContext: { kind: 'region', region: 'Eastern European' } }; } });
  assert.equal(detail.countryRoot, 'Slavs');
  assert.doesNotMatch(label, /Slavia/);
});
test('regional country qualifiers use correct adjectives rather than a blanket an suffix', () => {
  for (const [region, expected] of [['Hanover', 'Hanoverian Gauls'], ['Lower Hanover', 'Lower Hanoverian Gauls'],
    ['Normandy', 'Norman Gauls'], ['Brittany', 'Breton Gauls'], ['Saxony', 'Saxon Gauls'],
    ['Flanders', 'Flemish Gauls'], ['Bavaria', 'Bavarian Gauls'], ['Bohemia', 'Bohemian Gauls'],
    ['Eastern Europe', 'Eastern European Gauls'], ['Britain', 'British Gauls']]) {
    assert.equal(context.territorialCountryName(region, 'Gauls'), expected);
  }
});

test('Nordic always retains its government suffix even for small capitals and contextual names', () => {
  for (const government of ['', 'Chiefdom', 'Oligarchy', 'Despotism', 'Monarchy', 'Classical Republic', 'Democracy', 'Theocracy', 'Communism', 'Autocracy']) {
    for (const cities of [1, 4, 8]) {
      const record = identity('Nordic', 'Nordic', government); record[5] = 'CIVILIZATION_ANTHRO_NORDIC';
      let detail;
      const label = context.countryName(record, cities, null, '', 'Uppsala', 2, 0, [],
        { religion: 'Buddhism', islandShare: 1, mountainShare: 1, citizens: 80, trace: value => { detail = value; } });
      const displayed = context.uniqueCountryNames(new Map([[0, label]]), new Map([[0, detail]])).get(0);
      assert.match(displayed, /^Nordic (League|Dominion|Empire|Kingdom|Republic|Theocracy|Commune|State)$/);
      if (/republic|democra/i.test(government)) assert.equal(displayed, 'Nordic Republic');
      if (/oligarch/i.test(government)) assert.equal(displayed, 'Nordic League');
    }
  }
});

test('alternate roots never duplicate another civilization primary name or alternate root', async () => {
  const canonical = value => {
    const key = value.replace(/^CIVILIZATION_/i, '').replace(/[^a-z0-9]/gi, '').toUpperCase();
    return (context.rootAliases[key] || key).replace(/^ANTHRO/, '');
  };
  const owners = new Map();
  const reserve = (name, owner) => {
    const key = name.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/^the\s+/i, '').replace(/[^a-z0-9]/gi, '').toLowerCase();
    if (!owners.has(key)) owners.set(key, new Set());
    owners.get(key).add(owner);
  };
  for (const [key, name] of Object.entries(context.endonyms)) reserve(name, canonical(key));
  for (const key of Object.keys(context.countryRoots)) reserve(key, canonical(key));
  for (const file of ['civilizations.json', 'civilizations-antiquity-additions.json', 'civilizations-exploration-additions.json', 'civilizations-modern-additions.json']) {
    for (const civ of JSON.parse(await readFile(new URL(`../tools/${file}`, import.meta.url), 'utf8'))) reserve(civ.name, canonical(civ.key));
  }
  const collisions = [];
  for (const [key, roots] of Object.entries(context.countryRoots)) for (const [name] of roots) {
    const owner = canonical(key), normalized = name.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/^the\s+/i, '').replace(/[^a-z0-9]/gi, '').toLowerCase();
    const others = [...(owners.get(normalized) || [])].filter(value => value !== owner);
    if (others.length) collisions.push(`${key}: ${name} overlaps ${others.join(', ')}`);
    reserve(name, owner);
  }
  assert.deepEqual(collisions, []);
  assert.ok(context.countryRoots.PERSIA.some(([name]) => name === 'Elam'));
  assert.ok(context.countryRoots.PERSIA.every(([name]) => name !== 'Iran'));
});

test('Mississippian names use the current capital under every government and era rather than generic cultural roots', () => {
  for (const capital of ['Cahokia', 'Moundville', 'Etowah']) for (const government of ['', 'Chiefdom', 'Monarchy', 'Classical Republic', 'Despotism', 'Theocracy']) {
    for (const era of ['', 'ANTIQUITY', 'MODERN']) for (const cities of [1, 4, 8]) {
      let choice;
      const label = context.countryName(identity('Mississippian', 'Mississippian', government), cities, null, era, capital, 5, 0, [],
        { trace: value => { choice = value; } });
      assert.equal(choice.base, capital, label);
      assert.match(label, new RegExp(capital === 'Cahokia' ? 'Cahokia' : capital === 'Moundville' ? 'Moundvill' : 'Etowah', 'i'));
      assert.doesNotMatch(label, /Mississippian|Cahokia Lands|Mound Country/);
    }
  }
});

test('legacy Xiongnu identities display the plural GoTurks country root', () => {
  const record = ['', 'Xiongnu', 'Xiongnu', 0, 0, 'ANTHRO_XIONGNU', '', ''];
  for (const government of ['', 'Chiefdom', 'Monarchy', 'Despotism']) {
    record[7] = government;
    for (const cities of [4, 8]) {
      let detail;
      const label = context.countryName(record, cities, null, '', 'Otuken', 5, 0, [],
        { trace: value => { detail = value; } });
      assert.match(label, /GoTurk|Gokturk/);
      assert.doesNotMatch(label, /Xiongnu/i);
      assert.equal(detail.countryRoot, 'GoTurks');
      assert.equal(context.uniqueCountryNames(new Map([[0, label]]), new Map([[0, detail]])).get(0), label.replace(/^the\s+/i, ''));
    }
  }
});
test('contextual names enforce thresholds and priority while retaining protected Roman names', () => {
  const evaluate = (facts, government = 'Monarchy', cities = 4) => {
    let choice;
    context.countryName(identity('Khmer', 'Khmer', government), cities, null, '', 'Capital', 5, 1, [], { ...facts, trace: value => { choice = value; } });
    return choice;
  };
  assert.equal(evaluate({ islandShare: 0.749 }).rule, 'government');
  assert.equal(evaluate({ islandShare: 0.75 }).rule, 'islands');
  assert.equal(evaluate({ mountainShare: 0.349 }).rule, 'government');
  assert.equal(evaluate({ mountainShare: 0.35 }).rule, 'mountains');
  assert.equal(evaluate({ citizens: 40 }).rule, 'population');
  assert.equal(evaluate({ citizens: 40 }, 'Monarchy', 3).rule, 'government');
  assert.equal(evaluate({ war: true, islandShare: 1, citizens: 40 }).rule, 'islands');
  assert.equal(evaluate({ religion: 'Buddhism', war: true }, 'Theocracy').rule, 'religion');
  assert.match(evaluate({ religion: 'Buddhism' }, 'Theocracy').name, /Buddhism/);
  assert.equal(context.countryName(identity('Rome', 'Roman', 'Classical Republic'), 5, null, '', 'Roma', 5, 1, [],
    { war: true, religion: 'Buddhism', citizens: 80, islandShare: 1 }), 'Roman Republic');
});

test('full names are unique independent of iteration order and reserved names cannot be stolen by suffixes', () => {
  const input = new Map([[2, 'Roman Republic'], [0, 'Roman Republic'], [1, 'The Roman Republic'], [3, 'Roman Republic (3)']]);
  const resolved = context.uniqueCountryNames(input);
  assert.equal(new Set([...resolved.values()].map(value => value.toLowerCase().replace(/^the /, ''))).size, 4);
  assert.equal(resolved.get(0), 'Roman Republic');
  assert.equal(resolved.get(3), 'Roman Republic (3)');
  assert.deepEqual([...context.uniqueCountryNames(new Map([...input].reverse()))], [...resolved]);
  const names = new Map([[0, 'The Patrician Assembly of Western Kambuja'], [1, 'The Kingdom of New Zealand']]);
  const details = new Map([[0, { base: 'Kambuja' }], [1, { base: 'New Zealand' }]]);
  assert.equal(context.shortCountryLabels(names, details).get(0), 'Kambuja');
  assert.equal(context.shortCountryLabels(names, details).get(1), names.get(1));
  names.set(2, 'The Eastern Kambuja Republic');
  assert.equal(context.shortCountryLabels(names, details).get(0), names.get(0));
});

test('displayed names keep only necessary root words and qualify both members of a real collision', () => {
  const names = new Map([
    [0, 'The Concordant East Asian Han Dynasty'], [1, 'The Eastern Han Civic Republic'],
    [2, 'The Sovereign Qin Kingdom'], [3, 'The Kingdom of New Zealand'],
  ]);
  const details = new Map([
    [0, { countryRoot: 'Han', base: 'Han', duplicateContext: { kind: 'region', region: 'Western' } }],
    [1, { countryRoot: 'Han', base: 'Han', duplicateContext: { kind: 'region', region: 'Eastern' } }],
    [2, { countryRoot: 'Qin', base: 'Han', duplicateContext: { kind: 'region', region: 'Central' } }],
    [3, { countryRoot: 'New Zealand', base: 'New Zealand' }],
  ]);
  const resolved = context.uniqueCountryNames(names, details);
  assert.deepEqual([...resolved.values()], ['Western Han', 'Eastern Han', 'Qin', 'New Zealand']);
  assert.deepEqual([...context.shortCountryLabels(resolved, details)], [...resolved]);
  assert.deepEqual([...context.uniqueCountryNames(new Map([...names].reverse()), details)], [...resolved]);
  names.delete(1); details.delete(1);
  assert.equal(context.uniqueCountryNames(names, details).get(0), 'Han', 'a sole Han needs no direction or government title');
});

test('actual generated country roots include historical dynasties and neighboring cultural alternatives', () => {
  for (const [civ, required] of [
    ['Han', ['Qin', 'Zhou']], ['Ming', ['Tang', 'Song']], ['Maya', ['Olmecs', 'Zapotecs']],
    ['ANTHRO_NAHUATL', ['Toltecs', 'Cholula']], ['ANTHRO_SCOTLAND', ['Alba', 'Scotia']],
  ]) {
    const roots = new Set();
    for (let owner = 0; owner < 256; owner++) {
      let detail;
      const generated = context.countryName(identity(civ, civ, 'Monarchy'), 4, null, 'EXPLORATION', 'Capital', 5,
        owner, [], { trace: value => { detail = value; } });
      roots.add(context.uniqueCountryNames(new Map([[owner, generated]]), new Map([[owner, detail]])).get(owner));
    }
    for (const root of required) assert.ok(roots.has(root), `${civ}: ${root} must be a reachable displayed name`);
  }
});

test('naming facts use exact owned-tile/citizen totals without consulting war relationships', () => {
  const ctx = { ...context, terrain: [2, 2, 1], window: { AnthroproceniaGeography: {
    getMapData: () => ({ regions: [{ island: true, tiles: [0, 1] }] }) } },
    reconstructRelationships: () => assert.fail('wars must not be consulted for country naming') };
  runInNewContext(source, ctx);
  const records = new Map([[0, ['', '', '', '', '', 'KHMER', '', 'Theocracy', '', 'Buddhism']]]);
  const facts = ctx.countryNamingFacts(new Map([[0, 2], [1, 4], [2, 10]]), new Map([[1, ['Capital', 40]]]), records);
  assert.equal(facts.get(0).citizens, 40);
  assert.equal(facts.get(0).islandShare, 1);
  assert.equal(facts.get(0).mountainShare, 1);
  assert.equal(facts.get(0).religion, 'Buddhism');
  assert.equal(facts.get(0).war, undefined);
});

test('catalog lists engine-produced activations and current name with truthful priority and filter categories', () => {
  const id = identity('Khmer', 'Khmer', 'Monarchy');
  const detail = { identity: id, owner: 1, cityCount: 4, eraKey: '', capital: { name: 'Angkor', population: 5 }, facts: { citizens: 20, war: false }, regionalRoots: [] };
  const current = context.countryName(id, 4, null, '', 'Angkor', 5, 1);
  const catalog = context.countryNameCatalogFor(detail, current);
  assert.ok(catalog.rows.some(row => row.current && row.name === current));
  for (const category of ['Geography', 'Population', 'Religion', 'Government']) assert.ok(catalog.rows.some(row => row.categories.includes(category)), category);
  assert.ok(catalog.rules.every(rule => rule.category !== 'War'));
  assert.ok(catalog.rows.every(row => !row.categories.includes('War') && row.conditions.every(condition => !/\bat (?:war|peace)\b/i.test(condition))));
  assert.ok(catalog.rows.length >= 8);
  assert.ok(catalog.rows.every(row => row.conditions.length && row.conditions.length <= 4));
  assert.ok(catalog.rows.every((row, i) => !i || row.priority >= catalog.rows[i - 1].priority));
});

test('war and peace cannot change country names under any government or remaining contextual rule', () => {
  for (const government of ['Oligarchy', 'Despotism', 'Monarchy', 'Classical Republic', 'Democracy', 'Theocracy', 'Communism', 'Autocracy']) {
    for (const facts of [{}, { islandShare: 0.75 }, { mountainShare: 0.35 }, { citizens: 40 }, { religion: 'Buddhism' }]) {
      const evaluate = war => context.countryName(identity('Khmer', 'Khmer', government), 5, null, '', 'Angkor', 5, 1, [], { ...facts, war });
      assert.equal(evaluate(true), evaluate(false), `${government}: ${JSON.stringify(facts)}`);
    }
  }
});

test('civilizations without a government use their historical pre-state names', () => {
  assert.equal(name('Rome', 'Roman', '', 3, 'Capital'), 'The Latin League');
  assert.equal(name('Gaul', 'Gallic', '', 3), 'The Gallic Tribes');
  assert.equal(name('Rome', 'Roman', 'Chiefdom', 5, 'Capital'), 'The Latin League');
});

test('a small only city is still named after its capital', () => {
  assert.equal(context.countryName(identity('Rome', 'Roman', ''), 1, null, '', 'Raven', 2), 'Raven');
});

test('government words survive displayed-name compaction at each Age threshold, counting cities and towns', () => {
  for (const [era, threshold] of [['ANTIQUITY', 4], ['EXPLORATION', 8], ['MODERN', 12]]) {
    for (const government of ['Chiefdom', 'Monarchy', 'Classical Republic', 'Theocracy']) {
      for (let owner = 0; owner < 8; owner++) for (const cities of [threshold - 1, threshold, threshold + 1]) {
        let detail;
        const label = context.countryName(identity('Custom', 'Customian', government), cities, null, era, '', 5, owner, [],
          { trace: value => { detail = value; } });
        const displayed = context.uniqueCountryNames(new Map([[owner, label]]), new Map([[owner, detail]])).get(owner);
        if (cities < threshold) assert.equal(displayed, 'Custom');
        else assert.match(displayed, /\b(Clans|Peoples|League|Tribes|Chiefdoms|Council|Kingdom|Realm|Crown|Crownlands|Principality|Duchy|Dominion|Republic|Commonwealth|Federation|Union|Confederation|Theocracy|State|Covenant|Hierocracy|Sanctuary|Ecclesiarchy)\b/,
          `${era}, ${government}, ${cities}: ${displayed}`);
      }
    }
  }
});

test('duplicate geographic qualifiers cannot strip government words from countries above the threshold', () => {
  const names = new Map([[0, 'The Gallic Kingdom'], [1, 'The Gallic Kingdom']]);
  const details = new Map([0, 1].map(owner => [owner, {
    countryRoot: 'Gaul', countryPeople: 'Gauls', retainGovernment: true,
    duplicateContext: { kind: 'region', territoryName: owner ? 'Eastern Europe' : 'Western Europe',
      region: owner ? 'Eastern European' : 'Western European' },
  }]));
  const resolved = context.uniqueCountryNames(names, details);
  assert.notEqual(resolved.get(0), resolved.get(1));
  for (const label of resolved.values()) assert.match(label, /\bKingdom\b/);
  assert.deepEqual([...context.uniqueCountryNames(new Map([...names].reverse()), details)], [...resolved]);
});

test('despotisms and monarchies become empires at the exact Age-specific thresholds', () => {
  for (const [era, threshold] of [['ANTIQUITY', 7], ['EXPLORATION', 11], ['MODERN', 15]]) {
    for (const government of ['Despotism', 'Monarchy', 'Oligarchy', 'Classical Republic']) {
      for (const civ of ['Custom', 'Han', 'Ming']) for (const cities of [threshold - 1, threshold, threshold + 1]) {
        const label = context.countryName(identity(civ, civ, government), cities, null, era, '', 5, 0);
        if (/Despotism|Monarchy/.test(government) && cities >= threshold) assert.match(label, /\bEmpire\b/);
        else assert.doesNotMatch(label, /\bEmpire\b/);
      }
    }
    const record = identity('Java', 'Javanese', 'Monarchy');
    const island = { kind: 'region', territoryName: 'Sumatra', region: 'Sumatran', island: true };
    assert.equal(context.countryName(record, threshold - 1, island, era), 'Kingdom of Sumatra');
    assert.equal(context.countryName(record, threshold, island, era), 'Empire of Sumatra');
  }
});

test('ordinary empire names require a despotism or monarchy with at least seven settlements in an unspecified Age', () => {
  const governments = ['', 'Chiefdom', 'Despotism', 'Oligarchy', 'Monarchy', 'Classical Republic', 'Theocracy'];
  for (const civ of Object.keys(context.templates)) {
    for (const government of governments) {
      for (let cities = 1; cities <= 10; cities++) {
        const label = name(civ, civ, government, cities);
        if (/\bEmpire\b/i.test(label)) {
          assert.ok(/despot|monarch/i.test(government) && cities >= 7, `${civ} ${government} ${cities}: ${label}`);
        }
      }
    }
  }
});

test('a large oligarchy and monarchy retain government-compatible titles rather than becoming empires', () => {
  assert.match(name('Egypt', 'Egyptian', 'Oligarchy', 5), /\b(Two Lands|League|Council|Commonwealth|Confederation|Compact|Patriciate|Assembly)\b/);
  assert.match(name('Maya', 'Mayan', 'Monarchy', 5), /\b(Kingdom|Realm|Crown|Crownlands|Principality|Duchy|Dominion)\b/);
});
test('duplicate polities have stable grammatical variants, including collective Gauls without changing empire eligibility', () => {
  const labels = ['Asian', 'African', 'European', 'Northern', 'Southern', 'Eastern', 'Western'].map((region, owner) => {
    const args = [identity('Gaul', 'Gallic', 'Monarchy'), 3, { kind: 'region', region }, '', '', 5, owner];
    const label = context.countryName(...args);
    assert.equal(context.countryName(...args), label);
    assert.ok(!/Empire/.test(label));
    return label;
  });
  assert.ok(new Set(labels.map(label => label.replace(/Asian|African|European|Northern|Southern|Eastern|Western/g, 'Location'))).size >= 2);
  for (let i = 0; i < labels.length; i++) {
    assert.ok(labels[i].includes(['Asian', 'African', 'European', 'Northern', 'Southern', 'Eastern', 'Western'][i]));
    assert.doesNotMatch(labels[i], /Gallics|Gaulishs|The The/i);
  }
});

test('country labels merge overlapping tribal titles and collapse duplicate articles and equivalent government suffixes', () => {
  const cases = [
    ['The Southern Gallic Confederacies', 'The Southern Gallic Confederacy'],
    ['The confederacies of the Gauls', 'The Confederacy of Gauls'],
    ['The Asian Gallic Confederacies Tribes', 'The Asian Gallic Tribal Confederacy'],
    ['The The Kingdom of the Gauls', 'The Kingdom of Gauls'],
    ['The the The Kingdom of the the Gauls', 'The Kingdom of Gauls'],
    ['The Gallic Tribal Confederacy Tribes', 'The Gallic Tribal Confederacy'],
    ['The Gallic Confederation Confederacy', 'The Gallic Confederation'],
    ['The Roman Kingdom Monarchy', 'The Roman Kingdom'],
    ['The Roman Republic Classical Republic', 'The Roman Classical Republic'],
    ['The Roman Empire Empires', 'The Roman Empire'],
    ['The Kingdom of the Gauls Kingdom', 'The Kingdom of Gauls'],
    ['The Kingdom of the Gauls', 'The Kingdom of Gauls'],
    ['The Democratic Republic of the Congo', 'The Democratic Republic of Congo'],
    ['Baden Baden', 'Baden'],
    ['The Northern Northern Republic Empire Council', 'The Northern Republic'],
    ['The Hague', 'The Hague'],
    ['The Maurya Tribal Alliance Tribal Alliance Tribal', 'The Maurya Tribal Alliance'],
    ['The Roman Empire Constitutional Republic Tribal Council', 'The Roman Empire'],
    ['The Roman Principate Kingdom Republic', 'The Roman Principate'],
    ['The Imperial Roman Empire', 'The Roman Empire'],
    ['The Empire of Imperial Han', 'The Empire of Han'],
    ['The Imperial Roman Republic', 'The Imperial Roman Republic'],
  ];
  for (const [before, after] of cases) assert.equal(context.normalizeCountryName(before), after, before);
  assert.equal(name('Gaul', 'The Asian Gallic Confederacies', 'Tribes', 4), 'The Asian Gallic Tribal Confederacy');
  assert.equal(name('Unknown', 'The Kingdom of the Gauls', 'Monarchy', 3), 'The Kingdom of Gauls');
});

test('country names remove related word forms without dropping their government noun or unrelated roots', () => {
  for (const [before, after] of [
    ['The Greater Great Roman Romans Republic', 'The Greater Roman Republic'],
    ['The Federal Federated Federation of Kambuja', 'The Federation of Kambuja'],
    ['The Republican Roman Republic', 'The Roman Republic'],
    ['The Tribal Tribe of Cahokia', 'The Tribe of Cahokia'],
    ['The Northern North Roman Republic', 'The Northern Roman Republic'],
    ['The Roman Republic of Rome', 'The Roman Republic'],
    ['The Kingdom of King Cahokia', 'The Kingdom of Cahokia'],
    ['The Cahokia Cahokian Chiefdom', 'The Cahokia Chiefdom'],
    ['The Moundville Moundvillan Republic', 'The Moundville Republic'],
    ["The Workers' Worker Republic", "The Workers' Republic"],
    ["The Worker's Workers Republic", "The Worker's Republic"],
    ['The Chartering Chartered Roman Republic', 'The Chartering Roman Republic'],
    ['The Consolidated Consolidating Roman Republic', 'The Consolidated Roman Republic'],
    ['The Dynastic Han Dynasty', 'The Han Dynasty'],
    ['The Ducal Saxon Duchy', 'The Saxon Duchy'],
    ['The Warring Wartime Roman Republic', 'The Warring Roman Republic'],
    ['The Great Britain Breton Republic', 'The Great Britain Breton Republic'],
    ['The United States of America', 'The United States of America'],
    ['The Han Zhongguo Republic', 'The Han Zhongguo Republic'],
  ]) {
    assert.equal(context.normalizeCountryName(before), after, before);
    assert.equal(context.normalizeCountryName(after), after, 'cleanup must be idempotent');
  }
});

test('duplicate-country qualifiers cannot reintroduce inflected repetitions', () => {
  const names = new Map([[0, 'Roman Republic'], [1, 'Roman Republic']]);
  const details = new Map([[1, { capital: { name: 'Rome' } }]]);
  const result = context.uniqueCountryNames(names, details);
  assert.equal(result.get(0), 'Roman Republic');
  assert.equal(result.get(1), 'Roman Republic (2)');
});

test('country names normalize in a UI engine without Unicode-property regex support', () => {
  const legacy = {};
  runInNewContext(`
    const nativeReplace = String.prototype.replace;
    String.prototype.replace = function (pattern, ...args) {
      if (pattern && /\\\\[pP]\\{/.test(pattern.source)) {
        throw new SyntaxError('Invalid property name in character class');
      }
      return nativeReplace.call(this, pattern, ...args);
    };
    ${source}
  `, legacy);
  assert.equal(legacy.normalizeCountryName('The Roman Roman Republic Empire'), 'The Roman Republic');
  assert.equal(legacy.normalizeCountryName('The Republican Roman Republic'), 'The Roman Republic');
  assert.equal(legacy.countryName(identity('Gaul', 'Gallic', 'Monarchy'), 3, null, '', 'Capital', 5),
    name('Gaul', 'Gallic', 'Monarchy', 3));
  for (let i = 0; i < 50; i++) {
    assert.equal(legacy.normalizeCountryName('The The Gallic Kingdom Monarchy'), 'The Gallic Kingdom');
  }
});

test('compatible word cleanup preserves accented and non-Latin country names and apostrophes', () => {
  const cases = [
    ['The Montréal MONTRÉAL Republic', 'The Montréal Republic'],
    ['The Māori MĀORI Kingdom', 'The Māori Kingdom'],
    ["The O'Neill O'NEILL Kingdom", "The O'Neill Kingdom"],
    ['The Αθήνα ΑΘΉΝΑ Republic', 'The Αθήνα Republic'],
    ['The Київ КИЇВ Republic', 'The Київ Republic'],
    ['The مصر مصر Kingdom', 'The مصر Kingdom'],
    ['The 大漢 大漢 Empire', 'The 大漢 Empire'],
    ['The 63 63 Republic', 'The 63 Republic'],
    ['The Montréal, Montréal Republic', 'The Montréal, Republic'],
  ];
  for (const [before, after] of cases) assert.equal(context.normalizeCountryName(before), after, before);
});

test('relative qualifiers compare roots across government titles while preserving distinct capital roots', () => {
  const entry = (owner, civ, adj, government, capitalName = 'Rome', population = 5, cityCount = 3) => ({
    owner, identity: identity(civ, adj, government), cityCount,
    capital: { name: capitalName, population },
    continents: [{ id: '1', name: 'Europe', x: owner * 10, y: 0 }],
  });
  const contexts = entries => context.duplicateCivContexts(entries, '');
  const roman = entry(0, 'Rome', 'Roman', 'Classical Republic');
  const ravenian = entry(2, 'Rome', 'Roman', 'Monarchy', 'Raven');
  assert.equal(contexts([roman, ravenian]).size, 0, 'capital-derived names are already unique');
  assert.equal(contexts([roman, entry(1, 'Rome', 'Roman', 'Monarchy')]).size, 2, 'government titles do not distinguish a shared root');
  assert.equal(contexts([entry(0, 'Rome', 'Roman', 'Monarchy', 'Rome', 2, 1),
    entry(1, 'Rome', 'Roman', 'Monarchy', 'Raven', 2, 1)]).size, 0, 'distinct small capital states stay unqualified');
  const duplicate = entry(1, 'Rome', 'Roman', 'Classical Republic');
  const result = contexts([roman, duplicate, ravenian]);
  assert.equal(result.size, 2);
  assert.equal(result.has(2), false);
  assert.notDeepEqual(result.get(0), result.get(1));
  assert.equal(contexts([entry(0, 'Custom A', 'Shared', 'Monarchy', ''),
    entry(1, 'Custom B', 'Shared', 'Monarchy', '')]).size, 2, 'identical resulting names collide even across different civilization types');
});
test('historical Han variants retain Western, Central and Eastern root qualifiers', () => {
  const entries = [1, 3, 8].map((cityCount, owner) => ({
    owner, identity: identity('Han', 'Han', 'Despotism'), cityCount,
    capital: { name: 'Capital', population: 5 }, continents: [{ id: '1', name: 'Asia', x: owner * 100, y: 0 }],
  }));
  const contexts = context.duplicateCivContexts(entries, '');
  const labels = entries.map(entry => context.countryName(entry.identity, entry.cityCount, contexts.get(entry.owner), '', 'Capital', 5));
  labels.forEach((label, i) => {
    assert.match(label, new RegExp(`\\b${['Western', 'Central', 'Eastern'][i]}\\b`));
    assert.match(label, /\bHan\b/);
  });
});

test('grand dynastic names require eight settlements and conventional historical alternatives remain stable', () => {
  for (const civ of ['Han', 'Ming', 'Qing', 'Joseon', 'Goryeo', 'Silla']) {
    const variants = new Set();
    for (let owner = 0; owner < 48; owner++) {
      const id = identity(civ, civ, 'Despotism');
      for (const cities of [1, 2, 3, 4, 6]) {
        const label = context.countryName(id, cities, null, '', 'Capital', 5, owner);
        assert.doesNotMatch(label, /\b(Great|Greater|Grand|Da|Unified|Empire)\b/);
        if (cities >= 2) assert.equal(label, context.countryName(id, cities >= 4 ? 6 : 3, null, '', 'Capital', 30, owner));
      }
      assert.match(context.countryName(id, 7, null, '', 'Capital', 5, owner), /\bEmpire\b/);
      const grand = context.countryName(id, 8, null, '', 'Capital', 5, owner);
      assert.equal(grand, context.countryName(id, 40, null, '', 'Capital', 30, owner));
      assert.doesNotMatch(grand, /\b(Unified Silla|Great Goryeo)\b/);
      variants.add(grand);
    }
    assert.ok(variants.size >= 2, `${civ} has conventional historical variation`);
    if (/^(Han|Ming|Qing)$/.test(civ)) assert.ok([...variants].some(label => /\bGreat\b/.test(label)));
  }
  for (let owner = 0; owner < 128; owner++) {
    for (const cities of [4, 8]) {
      const label = context.countryName(identity('Custom', 'Imperial Customian', 'Despotism'), cities, null, '', 'Capital', 5, owner);
      assert.ok(!/\bEmpire\b/i.test(label) || !/\bImperial\b/i.test(label), label);
    }
    const small = context.countryName(identity('Rome', 'Roman', 'Monarchy'), 6, null, '', '', 5, owner);
    assert.doesNotMatch(small, /\b(Great|Greater|Grand)\b/);
  }
});

test('UI names consume native articles and Civilization suffixes without translating their generated output again', () => {
  const ctx = {
    CIV_POLITY_SUFFIX: '(?:Empire|Kingdom|Republic|Monarchy|Alliance|Council)',
    currentCivUiName: entry => ({ ROME: 'The Roman Republic', RAVEN: 'The Ravenian Kingdom' })[entry.type],
  };
  runInNewContext(slice('function insideParentheses', 'function installCivNameUiOverrides'), ctx);
  const replacements = [
    { type: 'ROME', term: 'Roman', original: 'Rome', adjective: true },
    { type: 'RAVEN', term: 'Raven', original: 'Raven', adjective: false },
    { type: 'ROME', term: 'Rome', original: 'Rome', adjective: false },
  ];
  for (const input of ['Roman Civilization', 'The Roman Civilization', 'the the Roman Civilization',
    'The Roman Republic Civilization', 'The Roman Republic', 'Rome Civilization', 'The Rome (Rome) Civilization']) {
    assert.equal(ctx.translateCivUiText(input, replacements), 'The Roman Republic', input);
  }
  assert.equal(ctx.translateCivUiText('Meet the Roman Civilization and the Raven Civilization.', replacements),
    'Meet The Roman Republic and The Ravenian Kingdom.');
  assert.equal(ctx.translateCivUiText('The treaty with Rome', replacements), 'The treaty with The Roman Republic',
    'an unrelated earlier article must not strip the country article');
  assert.equal(ctx.translateCivUiText('Roman (Rome)', replacements, true), 'Rome', 'save/load retains original civilization names');
  assert.equal(ctx.translateCivUiText('(Rome)', replacements), '(Rome)', 'parenthetical originals remain untouched');
  ctx.currentCivUiName = entry => entry.type === 'ROME' ? 'The Raven Republic' : 'The Ravenian Kingdom';
  assert.equal(ctx.translateCivUiText('Rome', replacements), 'The Raven Republic', 'replacement text is never fed to another civilization matcher');
  ctx.currentCivUiName = () => 'The Maurya Tribal Alliance';
  const maurya = [{ type: 'MAURYA', term: 'Maurya', original: 'Maurya', adjective: false }];
  for (const suffix of ['Tribal Alliance Tribal Alliance Tribal', 'Tribal Alliance', 'Republic Kingdom']) {
    assert.equal(ctx.translateCivUiText(`Asoka, World Renouncer of The Maurya ${suffix}`, maurya),
      'Asoka, World Renouncer of The Maurya Tribal Alliance');
  }
});

test('native name observer can group inline tooltip text without crossing blocks or excluded UI', () => {
  const ctx = { civUiMode: node => node.mode || 'normal' };
  runInNewContext(slice('function insideParentheses', 'function installCivNameUiOverrides'), ctx);
  const text = value => ({ nodeType: 3, nodeValue: value });
  const element = (tagName, children, mode = 'normal') => {
    const node = { nodeType: 1, tagName, childNodes: children, mode };
    for (const child of children) child.parentElement = node;
    return node;
  };
  const country = text('Roman'), suffix = text(' Civilization'), other = text('Rome');
  const excluded = element('SPAN', [text('Save Rome')], 'excluded');
  element('DIV', [element('B', [country]), suffix, excluded, element('DIV', [other])]);
  assert.deepEqual(Array.from(ctx.civUiTextRun(country)), [country, suffix]);
  assert.deepEqual(Array.from(ctx.civUiTextRun(other)), [other]);
  assert.deepEqual(Array.from(ctx.civUiTextRun(text('Detached'))).map(node => node.nodeValue), ['Detached']);
});

test('native World and independent placeholders never enter country text rewriting', () => {
  const defs = [
    { CivilizationType: 'CIVILIZATION_NONE', Name: 'World', Adjective: 'World', StartingCivilizationLevelType: 'CIVILIZATION_LEVEL_NONE' },
    { CivilizationType: 'CIVILIZATION_CITY_STATE', Name: 'City-State', Adjective: 'City-State', StartingCivilizationLevelType: 'CIVILIZATION_LEVEL_CITY_STATE' },
    { CivilizationType: 'CIVILIZATION_INDEPENDENT', Name: 'Independent', Adjective: 'Independent', StartingCivilizationLevelType: 'CIVILIZATION_LEVEL_INDEPENDENT' },
    { CivilizationType: 'CIVILIZATION_ROME', Name: 'Rome', Adjective: 'Roman', StartingCivilizationLevelType: 'CIVILIZATION_LEVEL_FULL_CIV' },
  ];
  const ctx = { normalizedCivKey: context.normalizedCivKey, CIV_ENDONYMS: context.endonyms,
    GameInfo: { Civilizations: defs }, localizedCivName: value => value,
    err: message => assert.fail(message), currentCivUiName: () => 'Roman Republic',
    CIV_POLITY_SUFFIX: '(?:Republic|Tribal Alliance)' };
  runInNewContext(slice('function normalizedCivKey', 'function ageEraKey') +
    slice('function civUiReplacements', '// Mod controls') +
    slice('function insideParentheses', 'function installCivNameUiOverrides'), ctx);
  const replacements = ctx.civUiReplacements();
  assert.ok(replacements.every(entry => entry.type === 'ROME'));
  for (const text of ['Open the World Chronicle Panel', 'World Rankings', 'Independent research', 'City-State Settings']) {
    assert.equal(ctx.translateCivUiText(text, replacements), text);
  }
  assert.equal(ctx.translateCivUiText('Rome', replacements), 'Roman Republic');
});

test('mod controls stay excluded when nested in a native HUD or a shadow root', () => {
  const ctx = {};
  runInNewContext(slice('function isMapDom', 'function civUiMode'), ctx);
  const hud = { id: 'native-hud', parentNode: null };
  const button = { id: 'anthroprocenia-history-button', parentNode: hud };
  const label = { parentNode: { parentNode: button } };
  assert.equal(ctx.isMapDom(label), true);
  assert.equal(ctx.isMapDom({ parentNode: hud }), false);
  const shadow = { host: button };
  assert.equal(ctx.isMapDom({ getRootNode: () => shadow }), true);
});

test('corrected country naming uses a new cache identity rather than returning previously saved duplicated labels', () => {
  const saved = new Map([['country4:old', 'The Southern Gallic Confederacies']]);
  const cacheContext = { ...context, rememberName: (key, value) => {
    assert.ok(key.startsWith('country24:'));
    if (!saved.has(key)) saved.set(key, value);
    return saved.get(key);
  } };
  runInNewContext(source + '\n' + slice('function rememberCountryName', 'const CIV_SINGULAR_POLITY_NAMES') + '\nthis.rememberCountryName = rememberCountryName;', cacheContext);
  assert.equal(cacheContext.rememberCountryName(0, identity('Gaul', 'The Asian Gallic Confederacies', 'Tribes'), 4, null, '', '', 5), 'The Asian Gallic Tribal Confederacy');
  assert.equal(name('Gaul', 'Gallic', 'Confederacies', 4), 'The Gallic Confederacy');
  assert.equal(name('Silla', 'Korean', '', 4), 'The Samhan Confederacy');
  const ming = identity('Ming', 'Ming', 'Despotism');
  const before = cacheContext.rememberCountryName(1, ming, 7, null, '', 'Capital', 5);
  const after = cacheContext.rememberCountryName(1, ming, 8, null, '', 'Capital', 5);
  assert.notEqual(after, before, 'a cached medium dynasty cannot suppress the eight-settlement transition');
  assert.equal(after, context.countryName(ming, 8, null, '', 'Capital', 5, 1));
  for (const [era, threshold] of [['ANTIQUITY', 7], ['EXPLORATION', 11], ['MODERN', 15]]) {
    const record = identity('Custom', 'Customian', 'Monarchy');
    assert.doesNotMatch(cacheContext.rememberCountryName(2, record, threshold - 1, null, era, '', 5), /\bEmpire\b/);
    const empire = cacheContext.rememberCountryName(2, record, threshold, null, era, '', 5);
    assert.match(empire, /\bEmpire\b/);
    assert.equal(empire, context.countryName(record, threshold, null, era, '', 5, 2));
  }
});

test('duplicate-country qualifiers never synthesize hyphens while authentic compound names retain theirs', () => {
  for (const civ of ['Rome', 'Khmer', 'Britain', 'Maya']) for (const government of ['Monarchy', 'Classical Republic', 'Despotism']) {
    for (const region of ['Northern', 'Southern', 'Eastern', 'Western', 'Central']) {
      const label = context.countryName(identity(civ, civ === 'Rome' ? 'Roman' : civ, government), 4, { region }, '', 'Capital', 5);
      assert.doesNotMatch(label, /-/, label);
    }
  }
  for (const country of ['Timor-Leste', 'Guinea-Bissau', 'Austria-Hungary', 'Congo-Brazzaville']) {
    assert.equal(context.normalizeCountryName(country), country);
    assert.equal(context.countryName(identity('Custom', 'Custom', ''), 1, null, '', country, 2), country);
  }
});

test('native rerenders of expanded names are idempotent without deleting intentional repeated prose', () => {
  const ctx = {
    CIV_POLITY_SUFFIX: '(?:Empire|Kingdom|Republic|Monarchy|Alliance|Council)',
    currentCivUiName: entry => ({ ROME: 'The Grand Roman Republic of Rome', RAVEN: 'The Ravenian Kingdom' })[entry.type],
  };
  runInNewContext(slice('function insideParentheses', 'function installCivNameUiOverrides'), ctx);
  const replacements = [
    { type: 'ROME', term: 'Roman', original: 'Rome', adjective: true },
    { type: 'ROME', term: 'Rome', original: 'Rome' },
    { type: 'RAVEN', term: 'Raven', original: 'Raven' },
  ];
  const expected = 'Augustus of The Grand Roman Republic of Rome: very very happy.';
  let text = ctx.translateCivUiText('Augustus of Rome: very very happy.', replacements);
  assert.equal(text, expected);
  for (let render = 0; render < 5; render++) {
    text = ctx.translateCivUiText(text, replacements);
    assert.equal(text, expected);
  }
  assert.equal(ctx.translateCivUiText('The Grand Roman Republic of Rome Civilization', replacements), 'The Grand Roman Republic of Rome');
  ctx.currentCivUiName = entry => entry.type === 'ROME' ? 'The Raven Republic' : 'The Ravenian Kingdom';
  const crossCiv = ctx.translateCivUiText('Rome', replacements);
  assert.equal(ctx.translateCivUiText(crossCiv, replacements), crossCiv, 'generated names containing another native civ term remain protected');
});

test('generated countries offer substantial format, qualifier and cultural-root variety without random or size jitter', () => {
  const labels = [], roots = new Set(), qualifiers = new Set(), formats = new Set();
  for (let owner = 0; owner < 128; owner++) {
    const id = identity('Rome', 'Roman', 'Monarchy');
    const args = [id, 4, null, '', '', 5, owner];
    const label = context.countryName(...args);
    labels.push(label);
    assert.equal(context.countryName(...args), label);
    assert.equal(context.countryName(id, 6, null, '', '', 30, owner), label, 'growth below the empire threshold is stable');
    assert.equal(context.countryName(id, 40, null, '', '', 30, owner),
      context.countryName(id, 8, null, '', '', 5, owner), 'growth within the grand-polity bucket is stable');
    assert.equal(context.countryName(['Successor', ...id.slice(1)], 4, null, '', '', 5, owner), label, 'leader changes do not reroll names');
    assert.doesNotMatch(label, /\b(The\s+The|Civilization|Empire|Northern|Southern|Eastern|Western)\b/i);
    const root = label.match(/\b(Roman|Latin|Latium|Roma|Ausonia|Ausonian|Latinia)s?\b/);
    assert.ok(root, label); roots.add(root[1]);
    formats.add((label.match(/\b(Kingdom|Realm|Crownlands|Crown|Principality|Duchy|Dominion)\b/) || [])[0]);
    for (const word of ['Royal', 'Crowned', 'United', 'Sovereign', 'High', 'Grand', 'Illustrious', 'August', 'Great', 'Exalted', 'Serene']) {
      if (new RegExp(`\\b${word}\\b`).test(label)) qualifiers.add(word);
    }
  }
  assert.ok(new Set(labels).size >= 60, 'at least sixty actual distinct outputs for the same civilization/government');
  assert.ok(formats.size >= 7, 'at least seven government-compatible title forms are generated');
  assert.ok(qualifiers.size >= 9, 'at least nine descriptive qualifiers appear');
  assert.ok(roots.size >= 6, 'expanded native and adjective roots appear');
});

test('era and capital roots survive variation and all alternate names retain canonical shared-root disambiguation', () => {
  for (let owner = 0; owner < 32; owner++) {
    const roman = identity('Rome', 'Roman', 'Monarchy');
    const raven = context.countryName(roman, 4, null, '', 'Raven', 5, owner);
    assert.match(raven, /\b(Raven|Ravenian|Ravenians)\b/);
    assert.doesNotMatch(raven, /\b(Roma|Roman|Latin|Latium)\b/);
    const british = context.countryName(identity('Britain', 'British', 'Monarchy'), 4, null, 'EXPLORATION', 'Capital', 5, owner);
    assert.match(british, /\bWelsh\b/);
    assert.doesNotMatch(british, /\b(British|Britannia|Britannic|Britain)\b/);
    const entries = [0, 1].map(n => ({
      owner: n, identity: roman, cityCount: 4, capital: { name: 'Rome', population: 5 },
      continents: [{ id: '1', name: 'Europe', x: n * 10, y: 0 }],
    }));
    const contexts = context.duplicateCivContexts(entries, '');
    assert.equal(contexts.size, 2);
    const label = context.countryName(roman, 4, contexts.get(0), '', 'Capital', 5, owner);
    assert.match(label, /\bWestern\b/);
    assert.equal(context.duplicateCivKey(entries[0], ''), 'root:roman');
  }
  const custom = identity('Custom', 'Customian', 'Monarchy');
  assert.match(context.countryName(custom, 4, null, '', 'Capital', 5, 3), /\b(Custom|Customian|Customians)\b/);
});

test('roads beside a river run parallel to it instead of overlapping', () => {
  const geometry = {
    hexW: 40, hexH: 35, mapPxW: 4000,
    basePos: [{ x: 0, y: 0 }, { x: 36, y: 20 }],
    layoutRand: () => 0.3,
    tileObstacles: () => [],
    dodgeObstacles: points => points,
    riverEdges: new Set([1]), riverEdgeHw: new Map([[1, 2]]),
  };
  const code = [
    slice('function meanderEdgePoints', '// The shapes a tile carries'),
    slice('function routeEdgePoints', 'function polylinePath'),
    'this.routeEdgePoints = routeEdgePoints; this.meanderEdgePoints = meanderEdgePoints;',
  ].join('\n');
  runInNewContext(code, geometry);
  const river = geometry.meanderEdgePoints(0, 1, 1, 10);
  const road = geometry.routeEdgePoints(0, 1, false, 0.5);
  const distance = (p, line) => Math.min(...line.map(q => Math.hypot(p.x - q.x, p.y - q.y)));
  assert.ok(distance(road[5], river) >= 2.5, 'the road keeps clear of the river mid-link');
  assert.ok(Math.hypot(road[0].x - river[0].x, road[0].y - river[0].y) < 1e-9, 'the road still meets the river at tile centres');
  const away = geometry.routeEdgePoints(0, 1, false, 0.5);
  assert.deepEqual(away, road);
});

test('Rome override requires a Roman civilization and at least five settlements, with no kingdom override', () => {
  for (const capital of ['Roma', 'Rome', 'rome', ' ROMA ']) {
    for (const government of ['Classical Republic', 'Monarchy', 'Oligarchy', 'Chiefdom', '']) {
      for (const cities of [5, 8]) {
        const label = context.countryName(identity('Rome', 'Roman', government), cities,
          { kind: 'region', region: 'Northern' }, 'MODERN', capital, 1, 33);
        assert.equal(label, /republic/i.test(government) ? 'Roman Republic' : 'The Roman Empire');
      }
    }
    let choice;
    context.countryName(identity('Rome', 'Roman', 'Classical Republic'), 4, null, '', 'Roma', 5, 0, [], { trace: value => { choice = value; } });
    assert.notEqual(choice.rule, 'roman', 'four settlements still use ordinary naming');
    assert.equal(context.countryName(identity('Rome', 'Roman', 'Monarchy'), 1, null, '', 'Roma', 2), 'Roma');
    assert.doesNotMatch(name('Gaul', 'Gallic', 'Monarchy', 5, 'Roma'), /Roman (Republic|Empire|Kingdom)/);
  }
});

test('actual occupied region names sometimes replace north/south duplicate qualifiers', () => {
  const entries = Array.from({ length: 12 }, (_, owner) => ({
    owner, identity: identity('Gaul', 'Gallic', 'Monarchy'), cityCount: 3,
    capital: { name: '', population: 5 }, geographicName: 'Scandinavia',
    continents: [{ id: '1', name: 'Europe', x: 0, y: owner * 100 }],
  }));
  const regions = [...context.duplicateCivContexts(entries, '').values()].map(entry => entry.region);
  assert.ok(regions.includes('Scandinavian'));
  assert.ok(regions.some(region => /Northern|Southern/.test(region)));
  for (const entry of entries) delete entry.geographicName;
  assert.ok([...context.duplicateCivContexts(entries, '').values()].every(entry => !/Scandinavia/.test(entry.region)));
});

test('turn-start UI refresh uses the same full-map country name and owner seed, not an independent live reroll', () => {
  const id = identity('Rome', 'Roman', 'Classical Republic'), recorded = new Map([[7, id]]);
  const callbacks = [], frame = new Map([[0, (7 << 3) | 4]]), settlements = new Map([[0, ['Roma', 1, 'Capital']]]);
  const artwork = { name: 'Selected country emblem', path: 'M0 0L1 1Z' }, iconCalls = [];
  const ctx = { ...context, frames: [[0, 1]], manifest: { rev: 2, w: 10 }, building: false, pos: 88,
    readManifest: () => ({ rev: 2, frames: [[0, 1]] }), frameFor: () => frame, reconstructIdentity: () => recorded,
    reconstructSettlements: () => settlements, liveEraKey: () => 'ANTIQUITY', basePos: null,
    ownerMeta: () => ({ kind: 'major' }), countryRegionName: () => '', controlledCountryRegions: () => new Map(),
    territoryContinents: () => [], continentByTile: new Map(), window: {}, terrain: null, reconstructRelationships: () => new Map(),
    mapLabelText: value => value, isWaterTile: () => false, Players: { get: () => ({ isMajor: true }) },
    countryIconSeed: () => 42,
    countryIconsForFrame: (latestFrame, latestIdentity, seed) => {
      assert.equal(latestFrame, frame); assert.equal(latestIdentity, recorded); assert.equal(seed, 42);
      iconCalls.push(latestIdentity.get(7)[5]);
      return new Map([[7, artwork]]);
    },
    civSymbolFor: () => 'native-symbol',
    rememberName: (key, value) => value, setTimeout: (callback, delay) => { assert.equal(delay, 0); callbacks.push(callback); return 1; },
    err: message => assert.fail(message) };
  const uiRefresh = slice('const liveCountryUiNames', '\ntry {');
  runInNewContext(source + '\n' + slice('function rememberCountryName', 'const CIV_SINGULAR_POLITY_NAMES')
    + '\n' + slice('function majorCountryNames', '\nfunction ')
    + '\n' + uiRefresh + '\nthis.scheduleCivUiRescan = scheduleCivUiRescan; this.names = liveCountryUiNames; this.iconCivs = liveCivUiCivilizations; this.icons = () => liveCivUiIconChoices; this.setRescan = callback => { civUiRescan = callback; };', ctx);
  ctx.territoryContinents = () => [];
  ctx.scheduleCivUiRescan(); ctx.scheduleCivUiRescan();
  assert.equal(callbacks.length, 1); callbacks.shift()();
  assert.equal(ctx.names.get('ROME'), 'Roma'); assert.equal(ctx.pos, 88, 'historical playback does not change native current names');
  assert.equal(ctx.icons().get(7), artwork);
  assert.equal(ctx.iconCivs.get(7), 'ROME');
  const gallic = identity('Gaul', 'Gallic', 'Monarchy');
  recorded.set(7, gallic); settlements.set(0, ['Capital', 5, 'Capital']);
  for (let index = 1; index < 4; index++) { frame.set(index, (7 << 3) | 3); settlements.set(index, [`City ${index}`, 5, 'Town']); }
  ctx.scheduleCivUiRescan(); callbacks.shift()();
  let choice;
  const generated = context.countryName(gallic, 4, null, 'ANTIQUITY', 'Capital', 5, 7, [],
    { trace: value => { choice = value; } });
  const expected = context.uniqueCountryNames(new Map([[7, generated]]), new Map([[7, choice]])).get(7);
  assert.equal(ctx.names.get('GAUL'), expected);
  assert.equal(ctx.names.has('ROME'), false);
  assert.equal(ctx.iconCivs.get(7), 'GAUL');
  assert.deepEqual(iconCalls, ['ROME', 'GAUL'], 'UI icons use the latest full-map frame, not playback position');
  const failures = [];
  let rescans = 0;
  ctx.err = message => failures.push(message);
  ctx.setRescan(() => rescans++);
  ctx.countryIconsForFrame = () => { throw new Error('emblem graph cannot be resolved'); };
  recorded.set(7, id); settlements.set(0, ['Roma', 1, 'Capital']);
  ctx.scheduleCivUiRescan(); callbacks.shift()();
  const roman = context.countryName(id, 4, null, 'ANTIQUITY', 'Roma', 1, 7, [],
    { trace: value => { choice = value; } });
  assert.equal(ctx.names.get('ROME'), context.uniqueCountryNames(new Map([[7, roman]]), new Map([[7, choice]])).get(7));
  assert.equal(rescans, 1, 'an explicitly reported icon failure does not block updated country text');
  assert.match(failures[0], /civilization UI refresh failed:.*emblem graph/);
  ctx.readManifest = () => null;
  ctx.scheduleCivUiRescan(); callbacks.shift()();
  assert.equal(ctx.icons().size, 0, 'a game without a recording does not reuse previous-game emblem assignments');
  assert.equal(ctx.iconCivs.size, 0);
});

test('only completely and exclusively owned named regions supply optional country roots, including every detached piece', () => {
  const geography = { regions: [
    { name: 'Britain', tiles: [0, 1] }, { name: 'Ireland', tiles: [2, 3] },
    { name: 'New Zealand', tiles: [4] }, { name: 'New Zealand', tiles: [5] },
    { name: 'North Sea', water: true, tiles: [6] },
  ] };
  const ctx = { window: { AnthroproceniaGeography: { getMapData: () => geography } } };
  runInNewContext(slice('function controlledCountryRegions', 'function pluralizeCivAdjective'), ctx);
  const frame = new Map([[0, 8], [1, 8], [2, 8], [3, 16], [4, 8], [6, 8]]);
  assert.deepEqual(Array.from(ctx.controlledCountryRegions(frame).get(1)), ['Britain']);
  frame.set(5, 8);
  assert.deepEqual(Array.from(ctx.controlledCountryRegions(frame).get(1)), ['Britain', 'New Zealand']);
  const labels = Array.from({ length: 64 }, (_, owner) =>
    context.countryName(identity('Unknown', 'Test', 'Monarchy'), 4, null, '', '', 5, owner, ['Britain', 'New Zealand'],
      { placeKinds: { Britain: 'island', 'New Zealand': 'island' } }));
  assert.ok(labels.some(label => label.includes('Britain')));
  assert.ok(labels.some(label => label.includes('New Zealand')));
  assert.ok(labels.some(label => !label.includes('Britain') && !label.includes('New Zealand')), 'regional roots are optional');
  assert.doesNotMatch(context.countryName(identity('Unknown', 'Test', 'Monarchy'), 4, null, '', 'Roma', 5, 1, ['Britain']), /Roman Empire/);
});

test('geographic naming integrates mainland subregions and authored islands without counting overlapping tiles twice', () => {
  const geography = {
    regions: [
      { id: 'mainland', name: 'Mainland', tiles: [0, 1, 4, 5] },
      { id: 'java', name: 'Java', island: true, tiles: [2, 3] },
    ],
    subregions: [
      { id: 'east', name: 'Eastern Europe', tiles: [0, 1] },
      { id: 'java-sub', name: 'Java', island: true, tiles: [2, 3] },
      { id: 'coast', name: 'Volcanic Coast', island: true, tiles: [2] },
    ],
    features: [
      { name: 'Java', type: 'island', tiles: [2] },
      { name: 'Java', type: 'island', tiles: [3] },
      { name: 'Editor Chain', type: 'archipelago', tiles: [2, 3] },
    ],
  };
  geography.regionForTile = new Map(geography.regions.flatMap(region => region.tiles.map(tile => [tile, region.id])));
  geography.subregionForTile = new Map([[0, 'east'], [1, 'east'], [2, 'coast'], [3, 'java-sub']]);
  const ctx = { terrain: null, window: { AnthroproceniaGeography: { getMapData: () => geography } } };
  runInNewContext(slice('function countryNamingFacts', 'function minimalCountryName')
    + slice('function countryRegionName', 'function pluralizeCivAdjective'), ctx);
  const frame = new Map([0, 1, 2, 3, 4].map(tile => [tile, 8]));
  const facts = ctx.countryNamingFacts(frame, new Map(), new Map()).get(1);
  assert.equal(facts.placeKinds.Java, 'island');
  assert.equal(facts.placeKinds['Editor Chain'], 'island');
  assert.equal(facts.placeKinds['Volcanic Coast'], undefined, 'an inherited island flag does not classify a subregion as a physical island');
  const roots = () => Array.from(ctx.controlledCountryRegions(frame).get(1) || []);
  assert.deepEqual(roots(), ['Eastern Europe', 'Volcanic Coast'], 'two island tiles out of five remain a minority despite overlapping records');
  assert.equal(ctx.countryRegionName([{ index: 0 }, { index: 1 }]), 'Eastern Europe');
  frame.delete(0); frame.delete(1);
  assert.deepEqual(roots(), ['Editor Chain', 'Java', 'Volcanic Coast']);
  assert.equal(ctx.countryRegionName([{ index: 2 }, { index: 3 }, { index: 4 }]), 'Java');
  frame.set(3, 16);
  assert.deepEqual(roots(), ['Volcanic Coast'], 'rival control of an island piece disqualifies both island names');
});

test('mainland region and subregion roots put the geographic adjective before the people name', () => {
  const record = identity('Slavs', 'Slavic', 'Monarchy'); record[5] = 'CIVILIZATION_ANTHRO_SLAVIC';
  let regionalChoices = 0;
  for (let owner = 0; owner < 64; owner++) {
    let detail;
    const label = context.countryName(record, 4, null, '', 'Capital', 5, owner, ['Eastern Europe'],
      { trace: value => { detail = value; } });
    if (!detail.categories.includes('Geography')) continue;
    regionalChoices++;
    const compact = context.uniqueCountryNames(new Map([[owner, label]]), new Map([[owner, detail]])).get(owner);
    assert.equal(compact, 'Kingdom of Eastern European Slavs');
    assert.match(label, /of Eastern European Slavs$/);
    assert.doesNotMatch(label, /Slavic Eastern Europe/);
  }
  assert.ok(regionalChoices > 0);
  const duplicateContext = { kind: 'region', region: 'Eastern European', territoryName: 'Eastern Europe' };
  const names = new Map([[0, 'Slavs'], [1, 'Slavs']]);
  const details = new Map([
    [0, { countryRoot: 'Slavs', countryAdjective: 'Slavic', duplicateContext }],
    [1, { countryRoot: 'Slavs', countryAdjective: 'Slavic',
      duplicateContext: { kind: 'region', region: 'Northern' } }],
  ]);
  assert.equal(context.uniqueCountryNames(names, details).get(0), 'Eastern European Slavs');
  assert.equal(context.uniqueCountryNames(names, details).get(1), 'Northern Slavs');
  let geographicContexts = 0;
  for (let owner = 0; owner < 16; owner++) {
    const entries = [owner, owner + 32].map(id => ({
      owner: id, identity: record, cityCount: 4,
      capital: { name: 'Capital', population: 5 }, geographicName: 'Eastern Europe',
      continents: [{ id: 'europe', name: 'Europe', x: 0, y: id }],
    }));
    const actual = context.duplicateCivContexts(entries, '').get(owner);
    if (!actual?.territoryName) continue;
    geographicContexts++;
    assert.equal(actual.territoryName, 'Eastern Europe');
    assert.equal(actual.region, 'Eastern European');
    details.get(0).duplicateContext = actual;
    assert.equal(context.uniqueCountryNames(names, details).get(0), 'Eastern European Slavs');
  }
  assert.ok(geographicContexts > 0, 'real geographic disambiguation retains the place noun as well as its adjective');
});

test('island roots replace the cultural root and keep government words, including plural island groups', () => {
  const record = identity('Java', 'Javanese', 'Monarchy'); record[5] = 'CIVILIZATION_ANTHRO_JAVANESE';
  for (const [place, government, expected] of [
    ['Sumatra', 'Monarchy', 'Kingdom of Sumatra'],
    ['Sumatra', 'Classical Republic', 'Republic of Sumatra'],
    ['Baleric Islands', 'Chiefdom', 'Baleric Chiefdoms'],
    ['Balearic Islands', 'Chiefdom', 'Balearic Chiefdoms'],
    ['Java', 'Chiefdom', 'Javanese Chiefdoms'],
  ]) {
    record[7] = government;
    let choices = 0;
    for (let owner = 0; owner < 64; owner++) {
      let detail;
      const label = context.countryName(record, 4, null, '', 'Capital', 5, owner, [place],
        { placeKinds: { [place]: 'island' }, trace: value => { detail = value; } });
      if (detail.rule !== 'island-root') continue;
      choices++;
      assert.equal(label, expected);
      assert.equal(context.uniqueCountryNames(new Map([[owner, label]]), new Map([[owner, detail]])).get(owner), expected);
      assert.equal(detail.countryRoot, /Islands$/.test(place) ? place.replace(/ Islands$/, 's') : place);
      assert.ok((label.match(/java(?:nese)?/gi) || []).length <= 1);
      if (place !== 'Java') assert.doesNotMatch(label, /Java|Javanese/);
    }
    assert.ok(choices > 0, `${place}: island root remains reachable`);
  }
  let detail;
  record[7] = 'Monarchy';
  const duplicateContext = { kind: 'region', region: 'Sumatran', territoryName: 'Sumatra', island: true };
  assert.equal(context.countryName(record, 4, duplicateContext, '', 'Capital', 5, 0, [],
    { trace: value => { detail = value; } }), 'Kingdom of Sumatra');
  assert.equal(detail.countryRoot, 'Sumatra');
});

test('place and civilization inflections share one root without deleting unrelated names or repeated prose', () => {
  for (const [before, expected] of [
    ['Javanese Java Kingdom', 'Javanese Kingdom'],
    ['Java Javanese Kingdom', 'Java Kingdom'],
    ['Javanese Javan Java Republic', 'Javanese Republic'],
    ['Sumatran Sumatra Chiefdoms', 'Sumatran Chiefdoms'],
    ['Baleric Balerics Chiefdoms', 'Baleric Chiefdoms'],
    ['Eastern European Europe Slavs', 'Eastern European Slavs'],
  ]) {
    assert.equal(context.normalizeCountryName(before), expected);
    assert.equal(context.normalizeCountryName(expected), expected);
  }
  const record = identity('Java', 'Javanese', 'Monarchy'); record[5] = 'CIVILIZATION_ANTHRO_JAVANESE';
  for (const placeKinds of [{}, { Java: 'island' }]) for (let owner = 0; owner < 32; owner++) {
    const label = context.countryName(record, 4, { kind: 'region', region: 'Javanese', territoryName: 'Java',
      island: placeKinds.Java === 'island' }, '', 'Capital', 5, owner, ['Java'], { placeKinds });
    assert.ok((label.match(/java(?:n|nese|ns)?/gi) || []).length <= 1, label);
  }
  const label = context.countryName(record, 4, { kind: 'region', region: 'Sumatran', territoryName: 'Sumatra' },
    '', 'Capital', 5, 0);
  assert.match(label, /Sumatran/);
  assert.match(label, /Java/);
});

test('acquiring an island supplies a name only above half of the acquiring civilization territory at that recorded frame', () => {
  const geography = { regions: [
    { name: 'Britain', island: true, tiles: [0, 1] },
    { name: 'New Zealand', island: true, tiles: [2] },
    { name: 'New Zealand', island: true, tiles: [3] },
    { name: 'Mainland', tiles: [4, 5, 6, 7, 8] },
  ] };
  const ctx = { window: { AnthroproceniaGeography: { getMapData: () => geography } } };
  runInNewContext(slice('function controlledCountryRegions', 'function pluralizeCivAdjective'), ctx);
  const roots = frame => Array.from(ctx.controlledCountryRegions(frame).get(1) || []);
  const mainland = new Map([4, 5, 6, 7, 8].map(tile => [tile, 8]));
  const acquired = new Map([...mainland, [0, 8], [1, 8]]);
  assert.deepEqual(roots(acquired), roots(mainland), 'a small captured island must not perturb the root pool or its seeded choice');
  const id = identity('Norman', 'Norman', 'Monarchy');
  for (let owner = 0; owner < 32; owner++) {
    assert.equal(context.countryName(id, 4, null, '', 'Capital', 5, owner, roots(acquired)),
      context.countryName(id, 4, null, '', 'Capital', 5, owner, roots(mainland)));
  }
  assert.deepEqual(roots(new Map([[0, 8], [1, 8], [4, 8], [5, 8]])), [], 'exactly half is not most');
  assert.deepEqual(roots(new Map([[0, 8], [1, 8], [4, 8]])), ['Britain']);
  assert.deepEqual(roots(new Map([[2, 8], [4, 8]])), [], 'all detached pieces still require control');
  assert.deepEqual(roots(new Map([[2, 8], [3, 8], [4, 8]])), ['New Zealand']);
  assert.deepEqual(roots(new Map([[0, 8], [1, 16], [4, 8]])), [], 'rival-held tiles cannot be counted as owned territory');
});

test('an island plurality or tie cannot rename a geographic duplicate, while a strict majority can', () => {
  const geography = { regions: [
    { id: 'britain-south', name: 'Britain', island: true, tiles: [0] },
    { id: 'britain-north', name: 'Britain', island: true, tiles: [1, 2] },
    { id: 'gaul', name: 'Gaul', tiles: [3] }, { id: 'germany', name: 'Germany', tiles: [4] },
    { id: 'italia', name: 'Italia', tiles: [5] },
  ] };
  geography.regionForTile = new Map(geography.regions.flatMap(region => region.tiles.map(tile => [tile, region.id])));
  const ctx = { window: { AnthroproceniaGeography: { getMapData: () => geography } } };
  runInNewContext(slice('function countryRegionName', 'function controlledCountryRegions'), ctx);
  const region = tiles => ctx.countryRegionName(tiles.map(index => ({ index })));
  assert.equal(region([0, 1, 3, 4, 5]), 'Gaul', 'a two-of-five island plurality is insufficient');
  assert.equal(region([0, 1, 3, 4]), 'Gaul');
  assert.equal(region([0, 1, 2, 3, 4]), 'Britain', 'same-named detached island pieces aggregate');
});


test('predecessor roots like Elam and Qin yield to their mature successors above four settlements', () => {
  const cases = [
    ['Persia', 'Persian', 'Elam', 'Achaemenid Persia', 'Achaemenid'],
    ['Han', 'Han', 'Qin', 'Han', 'Han'],
  ];
  for (const [civ, adjective, early, matureRoot, matureAdjective] of cases) {
    let owner = -1, detail;
    for (let candidate = 0; candidate < 500 && owner < 0; candidate++) {
      context.countryName(identity(civ, adjective, 'Monarchy'), 4, null, '', 'Capital', 5, candidate, [],
        { trace: value => { detail = value; } });
      if (detail.countryRoot === early) owner = candidate;
    }
    assert.ok(owner >= 0, `an owner seed selecting the ${early} root exists`);
    context.countryName(identity(civ, adjective, 'Monarchy'), 5, null, '', 'Capital', 5, owner, [],
      { trace: value => { detail = value; } });
    assert.equal(detail.countryRoot, matureRoot, `${early} matures above four settlements`);
    assert.equal(detail.countryAdjective, matureAdjective);
    context.countryName(identity(civ, adjective, 'Monarchy'), 4, null, '', 'Capital', 5, owner, [],
      { trace: value => { detail = value; } });
    assert.equal(detail.countryRoot, early, 'four settlements still carry the ancestral root');
  }
});
