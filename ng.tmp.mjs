import { loadModule } from './tests/load.mjs';
const m = await loadModule('anthroprocenia-namegen.js');
for (const fam of ['orinoco', 'oshara', 'apache', 'navajo', 'caralan']) {
  console.log(fam, m.NAME_CULTURES.includes(fam));
  console.log('  given m:', [1,2,3,4,5,6].map(s => m.generatedGiven(fam, false, s)).join(', '));
  console.log('  given f:', [1,2,3,4,5,6].map(s => m.generatedGiven(fam, true, s)).join(', '));
  console.log('  surname:', [1,2,3,4,5,6].map(s => m.generatedSurname(fam, s)).join(', '));
  console.log('  place:', [1,2,3,4,5,6].map(s => m.generatedPlace(fam, s)).join(', '));
}
console.log(m.cultureOf('ANTHRO_OSHARA'), m.cultureOf('ANTHRO_APACHE'), m.cultureOf('CIVILIZATION_ANTHRO_OSHARA'));
