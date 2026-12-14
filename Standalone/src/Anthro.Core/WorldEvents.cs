namespace Anthro.Core;

public sealed partial class Campaign
{

    private void ResolveDisaster()
    {
        int interval = (int)(4 / TuningMultiplier(State.DisasterFrequency));
        double damage = TuningMultiplier(State.DisasterDamage);
        uint hash = SystemsHash(State.Seed, State.Turn, 997);
        // Nested 8/4/2/1-month windows preserve every default event and the seeded geography.
        if (State.Turn % interval != 0 || hash % 3 != 0)
            return;
        int[] inhabited = State.Settlements.Select(c => c.Plot).Concat(State.Units.Select(u => u.Plot)).Distinct().Order().ToArray();
        int plot = inhabited.Length > 0 && (hash & 4) == 0 ? inhabited[(int)(hash % (uint)inhabited.Length)] : (int)(hash % (uint)State.Tiles.Length);
        if (!State.Tiles[plot].IsLand)
            return;
        int severity = 1 + (int)(SystemsHash(State.Seed, State.Turn, plot) % 3);
        string name = State.Tiles[plot].Terrain switch
        {
            Terrain.Desert or Terrain.Plains => "Drought",
            Terrain.Mountain or Terrain.Hills => "Earth tremor",
            Terrain.Forest or Terrain.Jungle => "Wildfire",
            Terrain.Tundra or Terrain.Snow => "Winter storm",
            _ => "Flood"
        };
        State.Disasters.Add(new MapDisaster { Plot = plot, Name = name, Turn = State.Turn, Severity = severity });
        if (State.Disasters.Count > 32)
            State.Disasters.RemoveRange(0, State.Disasters.Count - 32);
        foreach (var unit in State.Units.Where(u => State.Distance(u.Plot, plot) <= 1))
            unit.Health = (int)Math.Max(1L, (long)unit.Health - (int)Math.Ceiling(severity * 5 * damage));
        foreach (var city in State.Settlements.Where(c => State.Distance(c.Plot, plot) <= 1))
        {
            int loss = (int)Math.Ceiling(severity * damage);
            city.Food = (int)Math.Max(0L, (long)city.Food - loss);
            city.Production = (int)Math.Max(0L, (long)city.Production - loss);
        }

        Record($"{name} strikes hex {plot} (severity {severity}).");
    }
}
