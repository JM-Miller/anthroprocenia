namespace Anthro.Core;

public enum TuningLevel { Low, Medium, High, VeryHigh }

public sealed partial class Campaign
{

    /// <summary>Low, Medium, High and VeryHigh use half, normal, double and quadruple intensity.</summary>
    public static double TuningMultiplier(TuningLevel level) => level switch
    {
        TuningLevel.Low => .5,
        TuningLevel.Medium => 1,
        TuningLevel.High => 2,
        TuningLevel.VeryHigh => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    public static Campaign Create(int seed, MapKind map = MapKind.Training, int width = 64, int height = 40, int era = 0, string? civilizationId = null, int players = 2, bool foundersOnly = false, int gameSpeed = 1,
        TuningLevel disasterFrequency = TuningLevel.Medium, TuningLevel disasterDamage = TuningLevel.Medium, TuningLevel aiAggression = TuningLevel.Medium,
        bool fogOfWar = true)
    {
        if (!Enum.IsDefined(disasterFrequency)) throw new ArgumentOutOfRangeException(nameof(disasterFrequency));
        if (!Enum.IsDefined(disasterDamage)) throw new ArgumentOutOfRangeException(nameof(disasterDamage));
        if (!Enum.IsDefined(aiAggression)) throw new ArgumentOutOfRangeException(nameof(aiAggression));
        if (!GameSpeeds.Contains(gameSpeed)) throw new ArgumentOutOfRangeException(nameof(gameSpeed));
        if (players is < 2 or > 2500)
            throw new ArgumentOutOfRangeException(nameof(players));
        var state = WorldMaps.Create(seed, map, width, height);
        state.GameSpeed = gameSpeed;
        state.DisasterFrequency = disasterFrequency;
        state.DisasterDamage = disasterDamage;
        state.AiAggression = aiAggression;
        state.FogOfWarEnabled = fogOfWar;
        state.DefaultPeace = players > 2 || map != MapKind.Training;
        state.Nations = Enumerable.Range(0, players).Select(id => new Nation { Id = id, Name = id == 0 ? "AURELIAN LEAGUE" : id == 1 ? "VERDANT UNION" : $"PEOPLE {id + 1}" }).ToList();
        var campaign = new Campaign(state, []);
        campaign.InitializeCivilizations(era, civilizationId, map != MapKind.Training);
        campaign.InitializeProgression();
        int first = 5 * state.Width + 2, second = 6 * state.Width + 15;
        var starts = map == MapKind.Training ? new List<int>
        {
            first,
            second
        }

        : campaign.HistoricalStarts();
        if (players > 2 && map == MapKind.Training)
        {
            int[] land = Enumerable.Range(0, state.Tiles.Length).Where(p => state.Tiles[p].IsLand && state.Tiles[p].Terrain != Terrain.Snow).ToArray();
            int[] distances = land.Select(p => Math.Min(state.Distance(p, first), state.Distance(p, second))).ToArray();
            for (int actor = 2; actor < players; actor++)
            {
                int best = 0;
                for (int i = 1; i < land.Length; i++)
                    if (distances[i] > distances[best])
                        best = i;
                if (distances[best] < 3)
                    throw new ArgumentException("This chart cannot support the requested peoples at legal founding distances. Choose a larger chart.", nameof(players));
                int start = land[best];
                starts.Add(start);
                for (int i = 0; i < land.Length; i++)
                    distances[i] = Math.Min(distances[i], state.Distance(land[i], start));
            }
        }

        for (int actor = 0; actor < players; actor++)
            state.Nations[actor].HomelandPlot = starts[actor];
        campaign.RefreshPeopleNames();
        for (int actor = 0; actor < players; actor++)
        {
            int plot = starts[actor];
            // Legacy two-player fixtures retain established holds; actual campaigns begin with Founders.
            if (players == 2 && !foundersOnly)
                campaign.AddSettlement(actor, plot, actor == 0 ? "FIRST HEARTH" : "RIVER HEARTH");
            else
                state.Units.Add(new Unit { Id = state.NextId++, Owner = actor, Plot = plot, Kind = UnitKind.Founder, CivilizationId = state.Nations[actor].CivilizationId });
            state.Units.Add(new Unit { Id = state.NextId++, Owner = actor, Plot = plot, CivilizationId = state.Nations[actor].CivilizationId });
        }

        campaign.InitializeWorldSystems(foundersOnly);
        campaign.RefreshPeopleNames();
        campaign.Record($"{players} peoples gather beneath the first banners.");
        campaign.Checkpoint();
        return campaign;
    }
}
