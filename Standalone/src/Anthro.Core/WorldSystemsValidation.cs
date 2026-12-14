using System.Diagnostics.CodeAnalysis;

namespace Anthro.Core;

public sealed partial class Campaign
{

    public static void ValidateWorldSystems(World world)
    {
        static void Require([DoesNotReturnIf(false)] bool valid, string message)
        {
            if (!valid)
                throw new InvalidDataException($"Invalid world systems: {message}.");
        }

        Require(world is not null, "null world");
        Require(world!.Width > 0 && world.Height > 0 && (long)world.Width * world.Height <= 249L * 249 && world.Tiles is not null && world.Tiles.Length == (long)world.Width * world.Height, "dimensions");
        Require(world.Features is not null && world.Explored is not null && world.Relations is not null && world.TradeRoutes is not null && world.Disasters is not null && world.Nations is not null && world.Settlements is not null && world.Units is not null && world.MetNations is not null, "null collection");
        Require(world.MetNations!.All(n => ValidPair(world, 0, n)) && world.MetNations.Distinct().Count() == world.MetNations.Count, "met peoples");
        Require(world.Tiles.All(t => t is not null) && world.Nations!.All(n => n is not null) && world.Settlements!.All(c => c is not null) && world.Units!.All(u => u is not null), "null world member");
        Require(world.Turn >= 1 && world.LastSystemsTurn >= 0 && world.LastSystemsTurn <= world.Turn, "resolution turn");
        int bytes = (world.Tiles.Length + 7) / 8;
        Require(world.Explored!.Length == bytes || (!world.SystemsEnabled && world.Explored.Length == 0), "exploration length");
        if (world.Explored.Length > 0 && world.Tiles.Length % 8 != 0)
            Require((world.Explored[^1] & ~((1 << (world.Tiles.Length % 8)) - 1)) == 0, "exploration padding");
        Require(world.Features!.Count <= 768, "feature count");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var resources = new HashSet<int>();
        long memberships = 0;
        foreach (var feature in world.Features)
        {
            Require(feature is not null, "null feature");
            Require(!string.IsNullOrWhiteSpace(feature!.Id) && feature.Id.Length <= 80 && ids.Add(feature.Id) && !string.IsNullOrWhiteSpace(feature.Name) && feature.Name.Length <= 120, "feature identity");
            Require(Enum.IsDefined(feature.Kind) && world.ValidPlot(feature.Plot) && feature.Plots is not null && feature.Plots.Count <= world.Tiles.Length * 2, "feature plots");
            Require(feature.Plots!.All(world.ValidPlot), "feature member plot");
            if (feature.Kind is MapFeatureKind.Continent or MapFeatureKind.Subcontinent or MapFeatureKind.Region or MapFeatureKind.Subregion or MapFeatureKind.Island)
                Require(feature.Plots.Count > 0 && feature.Plots.Contains(feature.Plot) && feature.Plots.Distinct().Count() == feature.Plots.Count &&
                    (feature.Kind != MapFeatureKind.Island || feature.Plots.All(p => world.Tiles[p].IsLand)), "geographic membership");
            memberships += feature.Plots.Count;
            Require(memberships <= (long)world.Tiles.Length * 6, "feature membership count");
            var bonus = feature.Bonus;
            Require(bonus is not null, "null bonus");
            Require(bonus!.Gold is >= 0 and <= 2 && bonus.Food is >= 0 and <= 2 && bonus.Science is >= 0 and <= 2 && bonus.Production is >= 0 and <= 2 && bonus.Attack == 0 && bonus.Healing == 0 && bonus.FounderDiscount == 0 && bonus.GuardDiscount == 0 && bonus.RoadDiscount == 0, "feature bonus");
            bool economic = feature.Kind is MapFeatureKind.Resource or MapFeatureKind.NaturalWonder;
            Require(economic || bonus == new KitBonus(), "non-economic bonus");
            Require(!economic || bonus.Gold + bonus.Food + bonus.Science + bonus.Production is >= 1 and <= 2, "economic bonus");
            if (feature.Kind == MapFeatureKind.Resource)
                Require(resources.Add(feature.Plot) && world.Tiles[feature.Plot].IsLand, "resource placement");
        }
        if (world.Features.Any(f => f.Kind == MapFeatureKind.Subcontinent))
        {
            var divisions = world.Features.ToDictionary(f => f.Id, StringComparer.Ordinal);
            foreach (var kind in new[] { MapFeatureKind.Continent, MapFeatureKind.Subcontinent, MapFeatureKind.Region, MapFeatureKind.Subregion })
            {
                var counts = new int[world.Tiles.Length];
                foreach (var feature in world.Features.Where(f => f.Kind == kind))
                {
                    foreach (int plot in feature.Plots) counts[plot]++;
                    if (kind == MapFeatureKind.Continent) Require(feature.ParentId == "", "continent parent");
                    else
                    {
                        MapFeatureKind parentKind = kind == MapFeatureKind.Subregion ? MapFeatureKind.Region :
                            kind == MapFeatureKind.Region ? MapFeatureKind.Subcontinent : MapFeatureKind.Continent;
                        Require(divisions.TryGetValue(feature.ParentId, out var parent) && parent.Kind == parentKind, "geographic parent");
                        var members = parent!.Plots.ToHashSet();
                        Require(feature.Plots.All(members.Contains), "geographic containment");
                    }
                }
                Require(counts.All(n => n == 1), "complete unique geographic membership");
            }
        }

        Require(resources.Count <= MaximumResources && world.Features.Count(f => f.Kind == MapFeatureKind.NaturalWonder) <= 32, "resource or wonder count");
        Require(world.Relations!.Count <= MaximumRelations, "relation count");
        var pairs = new HashSet<(int Actor, int Other)>();
        foreach (var relation in world.Relations)
        {
            Require(relation is not null, "null relation");
            Require(ValidPair(world, relation!.Actor, relation.Other) && relation.Actor < relation.Other && pairs.Add((relation.Actor, relation.Other)), "relation participants");
            Require(relation.Peace || (!relation.Alliance && !relation.Trade && !relation.MilitaryAccess), "hostile treaty");
            Require(Enum.IsDefined(relation.LastProposal) && relation.LastChangedTurn >= 0 && relation.LastChangedTurn <= world.Turn && relation.LastProposalTurn >= 0 && relation.LastProposalTurn <= world.Turn && relation.NextProposalTurn >= relation.LastProposalTurn && relation.NextProposalTurn <= (long)relation.LastProposalTurn + ProposalCooldown, "relation turn");
        }

        Require(world.TradeRoutes!.Count <= MaximumTradeRoutes, "trade route count");
        pairs.Clear();
        var routeCounts = new int[world.Nations!.Count];
        foreach (var route in world.TradeRoutes)
        {
            Require(route is not null, "null trade route");
            Require(ValidPair(world, route!.Actor, route.Other) && route.Actor < route.Other && pairs.Add((route.Actor, route.Other)) && HasTrade(world, route.Actor, route.Other), "trade participants");
            var from = world.Settlements!.FirstOrDefault(c => c.Id == route.FromCityId && c.Owner == route.Actor);
            var to = world.Settlements.FirstOrDefault(c => c.Id == route.ToCityId && c.Owner == route.Other);
            Require(from is not null && to is not null && route.FromCityId != route.ToCityId, "trade capitals");
            Require(route.Plots is not null && route.Plots.Count is> 0 && route.Plots.Count <= world.Width + world.Height + 3 && route.Plots.All(world.ValidPlot), "trade path");
            Require(route.Plots![0] == from!.Plot && route.Plots[^1] == to!.Plot, "trade endpoints");
            Require(route.GoldPerRound == 1 && route.LastYieldTurn >= 0 && route.LastYieldTurn <= world.Turn, "trade yield");
            Require(++routeCounts[route.Actor] <= TradeRoutesPerNation && ++routeCounts[route.Other] <= TradeRoutesPerNation, "trade capacity");
        }

        Require(world.Disasters!.Count <= 32, "disaster count");
        foreach (var disaster in world.Disasters)
        {
            Require(disaster is not null, "null disaster");
            Require(world.ValidPlot(disaster!.Plot) && !string.IsNullOrWhiteSpace(disaster.Name) && disaster.Name.Length <= 80 && disaster.Severity is >= 1 and <= 3 && disaster.Turn >= 1 && disaster.Turn <= world.Turn, "disaster event");
        }
    }
}
