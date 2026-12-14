namespace Anthro.Core;

public sealed partial class Campaign
{
    public static IReadOnlyList<string> DescribeTile(World world, int plot)
    {
        if (!world.ValidPlot(plot)) return ["Outside the chart"];
        if (world.FogOfWarEnabled && !IsExplored(world, plot)) return ["Uncharted lands"];
        var tile = world.Tiles[plot];
        int owner = TerritoryOwner(world, plot);
        var result = new List<string> { $"Terrain: {tile.Terrain}",
            owner < 0 ? "Territory: Unclaimed" : $"Territory: {world.Nations[owner].Name}",
            $"Movement {MovementCost(tile)}" + (tile.Road ? " / Road" : "") + (tile.Pillaged ? " / Pillaged" : "") };
        foreach (var feature in world.Features)
            if (feature.Plot == plot || feature.Plots.Contains(plot))
            {
                result.Add($"{feature.Kind}: {feature.Name}");
            }
        foreach (var city in world.Settlements)
        {
            if (city.Plot == plot)
            {
                result.Add($"{city.Name} / {world.Nations[city.Owner].Name} / {EstimatedSettlementPopulation(city):N0} persons / Center health {city.Health}/{MaximumSettlementHealth(city)}");
                foreach (var definition in ConstructionCatalog.Structures)
                    if (HasStructure(city, definition) && city.PlacedStructures.All(s => s.Id != definition.Id))
                        result.Add($"{definition.Kind}: {definition.Name} / {world.Nations[city.Owner].Name}");
                foreach (string heritage in city.KitBuildings)
                    if (city.PlacedStructures.All(s => s.Id != "heritage:" + heritage))
                        result.Add($"Building: {CivilizationCatalog.Get(heritage).UniqueBuildingName} / {world.Nations[city.Owner].Name}");
            }
            foreach (var work in city.PlacedStructures.Where(s => s.Site.Plot == plot))
            {
                string name = work.Id.StartsWith("heritage:", StringComparison.Ordinal)
                    ? CivilizationCatalog.Get(work.Id[9..]).UniqueBuildingName : ConstructionCatalog.Get(work.Id).Name;
                string defense = IsSettlementWall(work.Id) ? $" / +{work.MaximumHealth} settlement health" :
                    work.MaximumHealth > 0 ? $" / Defense {work.Health}/{work.MaximumHealth}" : "";
                result.Add($"Built: {name} / {world.Nations[city.Owner].Name}" + defense);
            }
            if (city.ProjectSite?.Plot == plot)
                result.Add($"Construction: {ProjectName(city)} / {world.Nations[city.Owner].Name} / {ProductionWorkAccrued(city):0.######} work");
        }
        var visible = VisiblePlots(world);
        if (!world.FogOfWarEnabled || visible.Contains(plot))
            foreach (var unit in world.Units.Where(u => u.Plot == plot))
                result.Add($"{UnitName(unit)} / {world.Nations[unit.Owner].Name} / {unit.Health} health / {unit.Moves} movement" +
                    (unit.TransportId is null ? "" : " / Aboard transport"));
        foreach (var disaster in world.Disasters.Where(d => d.Plot == plot))
            result.Add($"{disaster.Name} / Severity {disaster.Severity}");
        return result;
    }
}
