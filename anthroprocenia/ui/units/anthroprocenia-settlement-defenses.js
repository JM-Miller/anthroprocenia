export function districtHasSettlementWalls(district) {
  const { x, y } = district.location;
  for (const id of MapConstructibles.getConstructibles(x, y)) {
    const constructible = Constructibles.getByComponentID(id);
    if (!constructible) throw new Error('Settlement defenses: native constructible is unavailable.');
    const definition = GameInfo.Constructibles.lookup(constructible.type);
    if (!definition) throw new Error('Settlement defenses: native constructible definition is unavailable.');
    // Unit-built field fortifications are plot effects, not district-defense constructibles.
    if (definition.DistrictDefense) return true;
  }
  return false;
}

export function settlementDistrictHealth(district) {
  const districts = Players.get(district.owner)?.Districts;
  if (typeof districts?.getDistrictHealth !== 'function' || typeof districts?.getDistrictMaxHealth !== 'function')
    throw new Error('Settlement defenses: native district defense APIs are unavailable.');
  const current = districts.getDistrictHealth(district.location), maximum = districts.getDistrictMaxHealth(district.location);
  if (!Number.isFinite(current) || !Number.isFinite(maximum) || maximum < 0)
    throw new Error('Settlement defenses: invalid native district defense health.');
  return { current, maximum };
}

export function settlementDefensesDestroyed(city) {
  if (typeof city.Districts?.getIds !== 'function')
    throw new Error('Settlement defenses: native settlement districts are unavailable.');
  let hasWalls = false;
  for (const id of city.Districts.getIds()) {
    const district = Districts.get(id);
    if (!district) throw new Error('Settlement defenses: native district is unavailable.');
    if (!districtHasSettlementWalls(district)) continue;
    hasWalls = true;
    if (settlementDistrictHealth(district).current > 0) return false;
  }
  if (hasWalls) return true;
  const center = Districts.get(city.Districts.cityCenter);
  if (!center) throw new Error('Settlement defenses: native city-center district is unavailable.');
  return settlementDistrictHealth(center).current <= 0;
}
