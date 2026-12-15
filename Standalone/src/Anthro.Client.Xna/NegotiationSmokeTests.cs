using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Text.Json;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private void SetupNegotiationMagnifierSmoke()
    {
        void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Negotiation magnifiers: " + message);
        }

        void Fixture()
        {
            campaign = Campaign.Create(7241, players: 3);
            hasCampaign = true;
            historyIndex = -1;
            mapChrome = true;
            help = false;
            ClearConfirmation();
            var world = campaign.State;
            world.SystemsEnabled = true;
            world.DefaultPeace = true;
            world.Explored = new byte[(world.Tiles.Length + 7) / 8];
            foreach (int plot in Enumerable.Range(0, world.Tiles.Length))
            {
                world.Tiles[plot].Terrain = Terrain.Grass;
                world.Explored[plot / 8] |= (byte)(1 << (plot & 7));
            }
            world.MetNations = [1, 2];
            // foreach (var nation in world.Nations)
            // {
            //     nation.Gold = nation.Science = nation.Culture = 10000;
            //     nation.Unlocks.AddRange(ProgressionCatalog.Nodes.Where(n => n.Era == 0 &&
            //         ProgressionCatalog.InScope(nation, n) && !nation.Unlocks.Contains(n.Id)).Select(n => n.Id));
            //     world.Settlements.Add(new Settlement
            //     {
            //         Id = world.NextId++, Owner = nation.Id, Plot = nation.HomelandPlot,
            //         Name = $"Magnifier Hearth {nation.Id}", Food = 1000, Production = 1000
            //     });
            // }
            world.Features.Clear();
            foreach (string half in new[] { "west", "east" })
            {
                var membership = Enumerable.Range(0, world.Tiles.Length)
                    .Where(p => (p % world.Width < world.Width / 2) == (half == "west")).ToList();
                string parent = "";
                foreach (var kind in new[] { MapFeatureKind.Continent, MapFeatureKind.Subcontinent,
                    MapFeatureKind.Region, MapFeatureKind.Subregion })
                {
                    string id = $"magnifier-{half}-{kind}";
                    world.Features.Add(new MapFeature
                    {
                        Id = id, ParentId = parent, Kind = kind, Name = $"{half} {kind}",
                        Plot = membership[membership.Count / 2], Plots = [.. membership]
                    });
                    parent = id;
                }
            }
            settings.MapLayers["fog"] = false;
            settings.MapLayers["units"] = settings.MapLayers["settlements"] = true;
            sight = Campaign.VisiblePlots(world);
            territoryWorld = terrainWorld = geographyWorld = null;
            contactNation = 1;
            diplomaticInbox = false;
            OpenDeal();
        }

        string ItemType(DealItem item) => item.Asset switch
        {
            DealAsset.Gold => "gold",
            DealAsset.Knowledge => "knowledge",
            DealAsset.Culture => "culture",
            DealAsset.Work => "work",
            DealAsset.Food => "food",
            DealAsset.Unit => "unit",
            DealAsset.Tile => "tile",
            DealAsset.Settlement => "settlement",
            DealAsset.Technology => "technology",
            DealAsset.Civic => "civic",
            DealAsset.GeographicDivision => campaign.State.Features.Single(f => f.Id == item.FeatureId).Kind switch
            {
                MapFeatureKind.Subregion => "subregion",
                MapFeatureKind.Region => "region",
                MapFeatureKind.Subcontinent => "subcontinent",
                MapFeatureKind.Continent => "continent",
                _ => throw new InvalidOperationException("Unexpected smoke division.")
            },
            _ => throw new InvalidOperationException("Uncovered negotiation asset submenu.")
        };

        Button Magnifier(Rectangle bounds, string type, Rectangle? clip = null)
        {
            var lens = buttons.Single(b => b.Bounds == bounds && b.IconOnly && b.IconName == "magnifying-glass" && b.Clip == clip);
            string tooltip = $"Show this {type} on the map";
            Require(lens.Caption == tooltip && lens.Description == tooltip,
                $"incorrect exact {type} tooltip at {bounds}.");
            return lens;
        }

        using var highlightTarget = new RenderTarget2D(GraphicsDevice, 1280, 900);
        var highlightPixels = new Color[1280 * 900];
        bool RenderHighlight(bool icon = false)
        {
            var targets = GraphicsDevice.GetRenderTargets();
            var viewport = GraphicsDevice.Viewport;
            bool wasDrawingUi = drawingUi;
            try
            {
                GraphicsDevice.SetRenderTarget(highlightTarget);
                GraphicsDevice.Clear(Color.Transparent);
                drawingUi = false;
                batch.Begin();
                if (icon) Icon("magnifying-glass", new Rectangle(32, 32, 34, 34), Gold);
                else DrawNegotiationMapHighlight();
                batch.End();
                highlightTarget.GetData(highlightPixels);
                return highlightPixels.Any(c => c.A > 0);
            }
            finally
            {
                GraphicsDevice.SetRenderTargets(targets);
                GraphicsDevice.Viewport = viewport;
                drawingUi = wasDrawingUi;
            }
        }

        void Preview(Button lens, int[] expectedPlots, DealItem? item = null)
        {
            Require(lens.Enabled && expectedPlots.Length > 0, $"disabled preview: {lens.Caption}.");
            var draft = proposedDeal;
            string terms = JsonSerializer.Serialize(proposedDeal);
            string state = JsonSerializer.Serialize(campaign.State);
            var origin = screen;
            var submenu = (dealAsset, dealOffering, dealDivisionKind, dealQuantity, dealWarEnemy, dealWarActor, diplomaticInbox);
            var scrolls = new[] { "deal-assets", "deal-offer", "deal-request", "courier-offers" }
                .Select(id => (Id: id, Position: ScrollMotion(id).Position, Target: ScrollMotion(id).Target)).ToArray();
            int anchor = expectedPlots.FirstOrDefault(MapExplored, expectedPlots[0]);
            FocusPlot(anchor);
            var expectedCamera = (pan, zoom, subtileView, Center(anchor));
            pan += new Vector2(113, -89);
            zoom *= 1.25f;
            selectedUnit = selectedCity = null;
            lens.Activate();
            Require(screen == Screen.World && negotiationMapReturn == origin && negotiationMapCampaign == campaign,
                "the preview did not minimize to the atlas with its return page.");
            Require(negotiationMapPlots.SetEquals(expectedPlots) && hover == anchor &&
                pan == expectedCamera.pan && zoom == expectedCamera.zoom && subtileView == expectedCamera.subtileView &&
                Vector2.Distance(Center(anchor), expectedCamera.Item4) < .01f && Visible(anchor),
                "the actual focus API or exact map-highlight membership was not used.");
            if (item?.Asset == DealAsset.Unit)
                Require(selectedUnit == item.EntityId, "the requested unit was not selected.");
            if (item?.Asset == DealAsset.Settlement)
                Require(selectedCity == item.EntityId && selectedUnit is null, "the requested settlement was not selected.");
            if (item?.Asset == DealAsset.GeographicDivision)
                Require(selectedCity == campaign.State.Settlements.FirstOrDefault(c => c.Plot == anchor)?.Id,
                    "division focus selected an unrelated settlement.");
            Require(RenderHighlight(), "the real map-highlight drawing produced no pixels.");
            if (item?.Asset == DealAsset.Unit)
            {
                byte explored = campaign.State.Explored[anchor / 8];
                settings.MapLayers["fog"] = true;
                campaign.State.Explored[anchor / 8] &= (byte)~(1 << (anchor & 7));
                Require(!RenderHighlight(), "the preview highlighted an unexplored tile through fog.");
                campaign.State.Explored[anchor / 8] = explored;
                settings.MapLayers["fog"] = false;
            }
            BuildButtons();
            buttons.Single(b => b.Caption == "RETURN TO NEGOTIATION").Activate();
            Require(screen == origin && negotiationMapReturn is null && negotiationMapPlots.Count == 0 &&
                ReferenceEquals(draft, proposedDeal) && JsonSerializer.Serialize(proposedDeal) == terms &&
                submenu == (dealAsset, dealOffering, dealDivisionKind, dealQuantity, dealWarEnemy, dealWarActor, diplomaticInbox) &&
                scrolls.All(s => ScrollMotion(s.Id).Position == s.Position && ScrollMotion(s.Id).Target == s.Target) &&
                JsonSerializer.Serialize(campaign.State) == state,
                "return changed the draft, submenu, scroll position, assets or campaign state.");
            Require(!RenderHighlight(), "a returned negotiation retained its minimized-map highlight.");
            BuildFrontendButtons();
        }

        Fixture();
        Require(RenderHighlight(icon: true), "the fallback magnifying-glass icon did not render.");
        var assetViewport = new Rectangle(90, 438, 438, 270);
        foreach (bool offering in new[] { true, false })
        {
            if (dealOffering != offering)
            {
                BuildFrontendButtons();
                buttons.Single(b => b.Caption is "OFFER OUR ASSETS" or "REQUEST THEIR ASSETS").Activate();
            }
            foreach (var asset in Enum.GetValues<DealAsset>())
            {
                BuildFrontendButtons();
                buttons.Single(b => b.Caption == (asset == DealAsset.GeographicDivision ? "DIVISIONS" : asset.ToString().ToUpperInvariant())).Activate();
                var kinds = asset == DealAsset.GeographicDivision
                    ? new[] { MapFeatureKind.Subregion, MapFeatureKind.Region, MapFeatureKind.Subcontinent, MapFeatureKind.Continent }
                    : new[] { dealDivisionKind };
                foreach (var kind in kinds)
                {
                    BuildFrontendButtons();
                    if (asset == DealAsset.GeographicDivision)
                        while (dealDivisionKind != kind)
                        {
                            buttons.Single(b => b.Bounds == new Rectangle(350, 248, 175, 40)).Activate();
                            BuildFrontendButtons();
                        }
                    var choices = DealChoices().ToArray();
                    Require(choices.Length > 0, $"{asset}/{kind} has no fixture rows.");
                    var checkedItems = new HashSet<int>();
                    for (int page = 0; page * 240 < choices.Length * 40; page++)
                    {
                        ScrollMotion("deal-assets").MoveTo(page * 240, immediate: true);
                        BuildFrontendButtons();
                        var rows = buttons.Where(b => b.Clip == assetViewport && !b.IconOnly).ToArray();
                        Require(rows.Length > 0 && buttons.Count(b => b.Clip == assetViewport && b.IconOnly) == rows.Length,
                            $"{asset}/{kind} has a submenu row without its own magnifier.");
                        foreach (var row in rows)
                        {
                            int index = (row.Bounds.Y - assetViewport.Y + ScrollPixels(ScrollMotion("deal-assets").Position)) / 40;
                            checkedItems.Add(index);
                            Magnifier(new Rectangle(row.Bounds.Right + 6, row.Bounds.Y, 34, 34), ItemType(choices[index]), assetViewport);
                        }
                    }
                    Require(checkedItems.Count == choices.Length, $"{asset}/{kind} did not cover all scrolled rows.");
                    ScrollMotion("deal-assets").MoveTo(0, immediate: true);
                    BuildFrontendButtons();
                    var item = choices[0];
                    if (asset is DealAsset.Unit or DealAsset.Settlement or DealAsset.GeographicDivision)
                    {
                        var row = buttons.First(b => b.Clip == assetViewport && !b.IconOnly);
                        var list = offering ? proposedDeal.Offer : proposedDeal.Request;
                        if (!list.Contains(item)) row.Activate();
                        BuildFrontendButtons();
                        var lens = Magnifier(new Rectangle(492, 438, 34, 34), ItemType(item), assetViewport);
                        var plots = item.Asset switch
                        {
                            DealAsset.Unit => new[] { campaign.State.Units.Single(u => u.Id == item.EntityId).Plot },
                            DealAsset.Settlement => new[] { campaign.State.Settlements.Single(c => c.Id == item.EntityId).Plot },
                            _ => campaign.State.Features.Single(f => f.Id == item.FeatureId) is { } division
                                ? new[] { division.Plot }.Concat(division.Plots).Distinct().ToArray() : []
                        };
                        Preview(lens, plots, item);
                    }
                }
            }
        }

        foreach (var (items, x, key) in new[]
        {
            (proposedDeal.Offer, 580, "deal-offer"), (proposedDeal.Request, 880, "deal-request")
        })
        {
            var viewport = new Rectangle(x + 10, 298, 260, 240);
            var covered = new HashSet<int>();
            BuildFrontendButtons();
            for (int page = 0; page * 200 < items.Count * 40; page++)
            {
                ScrollMotion(key).MoveTo(page * 200, immediate: true);
                BuildFrontendButtons();
                var rows = buttons.Where(b => b.Clip == viewport && !b.IconOnly).ToArray();
                Require(buttons.Count(b => b.Clip == viewport && b.IconOnly) == rows.Length,
                    "an offer/request draft row lacks its own magnifier.");
                foreach (var row in rows)
                {
                    int index = (row.Bounds.Y - viewport.Y + ScrollPixels(ScrollMotion(key).Position)) / 40;
                    covered.Add(index);
                    Magnifier(new Rectangle(row.Bounds.Right + 6, row.Bounds.Y, 34, 34), ItemType(items[index]), viewport);
                }
            }
            Require(covered.Count == items.Count, "draft scrolling hid an untested item.");
        }

        BuildFrontendButtons();
        foreach (var (x, y, type) in new[]
        {
            (826, 572, "peace"), (1126, 572, "open borders"),
            (826, 616, "alliance"), (1126, 616, "trade"),
            (826, 660, "submission"), (1126, 660, "submission"),
            (926, 704, "council")
        })
            Magnifier(new Rectangle(x, y, 34, 34), type);
        Require(!Magnifier(new Rectangle(736, 704, 34, 34), "people").Enabled &&
            !Magnifier(new Rectangle(1166, 704, 34, 34), "war").Enabled,
            "an unnamed war target enabled its map preview.");
        buttons.Single(b => b.Caption == "WAR ENEMY").Activate();
        BuildFrontendButtons();
        int enemy = dealWarEnemy ?? throw new InvalidOperationException("Smoke war enemy was not selected.");
        Preview(Magnifier(new Rectangle(736, 704, 34, 34), "people"), [NegotiationCapital(enemy)]);
        Preview(Magnifier(new Rectangle(1166, 704, 34, 34), "war"), [NegotiationCapital(enemy)]);

        diplomaticInbox = false;
        OpenScreen(Screen.Endeavors);
        BuildFrontendButtons();
        var endeavors = buttons.Where(b => b.IconName == "magnifying-glass").ToArray();
        Require(endeavors.Length == Enum.GetValues<DiplomaticEndeavor>().Length, "an endeavor row lacks its magnifier.");
        foreach (var lens in endeavors)
        {
            Require(lens.Caption == "Show this endeavor on the map" && lens.Description == lens.Caption,
                "an endeavor tooltip differs from its exact item type.");
            Preview(lens, [NegotiationCapital(contactNation)]);
        }
        campaign.State.DiplomaticProposals =
        [
            new(1, campaign.State.Turn, Treaty: DiplomaticTreaty.OpenBorders),
            new(2, campaign.State.Turn, Endeavor: DiplomaticEndeavor.EncourageTrade)
        ];
        OpenDiplomaticInbox();
        BuildFrontendButtons();
        var couriers = buttons.Where(b => b.IconName == "magnifying-glass").ToArray();
        Require(couriers.Length == campaign.State.DiplomaticProposals.Count, "a courier row lacks its magnifier.");
        for (int i = 0; i < couriers.Length; i++)
        {
            Require(couriers[i].Caption == "Show this offer on the map" && couriers[i].Description == couriers[i].Caption,
                "a courier tooltip differs from its exact item type.");
            Preview(couriers[i], [NegotiationCapital(campaign.State.DiplomaticProposals[i].Actor)]);
        }

        OpenDeal();
        proposedDeal.Offer.Add(new(DealAsset.Gold, 25));
        dealAsset = DealAsset.Unit;
        BuildFrontendButtons();
        Magnifier(new Rectangle(492, 438, 34, 34), "unit", assetViewport).Activate();
        OpenCivilizationSwitch();
        BuildFrontendButtons();
        string newCouncil = campaign.State.Nations[switchCivilization].Name;
        var confirm = buttons.Single(b => b.Caption == "CONFIRM SWITCH");
        Require(confirm.Enabled, "the active-civilization switch fixture is unavailable.");
        confirm.Activate();
        BuildButtons();
        Require(campaign.State.Nations[0].Name == newCouncil && contactNation == -1 &&
            proposedDeal.Offer.Count == 0 && proposedDeal.Request.Count == 0 && dealWarEnemy is null &&
            negotiationMapReturn is null && negotiationMapCampaign is null && negotiationMapPlots.Count == 0 &&
            !buttons.Any(b => b.Caption == "RETURN TO NEGOTIATION"),
            "changing active civilization retained another council's minimized draft or return control.");

        Fixture();
        proposedDeal.Offer.Add(new(DealAsset.Gold, 10000));
        dealOffering = false;
        dealAsset = DealAsset.GeographicDivision;
        dealDivisionKind = MapFeatureKind.Continent;
        var finalDivision = DealChoices().First();
        proposedDeal.Request.Add(finalDivision);
        BuildFrontendButtons();
        Magnifier(new Rectangle(492, 438, 34, 34), "continent", assetViewport).Activate();
        BuildButtons();
        Require(screen == Screen.World && negotiationMapReturn == Screen.Deals &&
            buttons.Any(b => b.Caption == "RETURN TO NEGOTIATION") && RenderHighlight(),
            "the final highlighted-continent/minimized-draft screenshot scenario was not armed.");
    }
}
