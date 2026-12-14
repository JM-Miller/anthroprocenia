using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private TreatyDeal proposedDeal = new();
    private DealAsset dealAsset;
    private bool dealOffering = true;
    private int dealQuantity = 25;
    private int? dealWarEnemy;
    private bool dealWarActor;
    private bool diplomaticInbox;
    private MapFeatureKind dealDivisionKind = MapFeatureKind.Subregion;
    private Screen? negotiationMapReturn;
    private Campaign? negotiationMapCampaign;
    private HashSet<int> negotiationMapPlots = [];

    private void OpenDiplomaticInbox()
    {
        negotiationMapReturn = null;
        negotiationMapPlots.Clear();
        diplomaticInbox = true;
        ResetScroll("courier-offers");
        OpenScreen(Screen.Endeavors);
    }

    private void BuildDiplomaticInbox()
    {
        var viewport = new Rectangle(90, 282, 1050, 420);
        int offset = ScrollPixels(PaneScrollbar("courier-offers", VerticalScrollTrack(viewport), viewport,
            campaign.State.DiplomaticProposals.Count * 80));
        for (int i = 0; i < campaign.State.DiplomaticProposals.Count; i++)
        {
            var proposal = campaign.State.DiplomaticProposals[i];
            int actor = proposal.Actor;
            var row = new Rectangle(viewport.X, viewport.Y + i * 80 - offset, 710, 66);
            if (!InScrollViewport(row, viewport)) continue;
            var legal = campaign.CanAcceptDiplomaticProposal(actor);
            string terms = proposal.Endeavor is { } endeavor
                ? $"{EndeavorDescription(endeavor)} Their council commits {Campaign.EndeavorCost(endeavor).Gold} gold and {Campaign.EndeavorCost(endeavor).Culture} culture."
                : "A mutual treaty between your peoples, enacted only with your council's consent.";
            buttons.Add(new(row, $"{View.Nations[actor].Name}: {Campaign.ProposalName(proposal)}",
                () => contactNation = actor, Clip: viewport, IconName: CivilizationIconKey(View.Nations[actor]),
                Description: $"{terms} {legal.Message}"));
            buttons.Add(new(new Rectangle(row.Right + 10, row.Y, 150, 30), "ACCEPT OFFER",
                () => Act(campaign.RespondToDiplomaticProposal(actor, true)), Live && legal.Success,
                Clip: viewport, IconName: "diplomacy", Description: $"{terms} {legal.Message}"));
            buttons.Add(new(new Rectangle(row.Right + 10, row.Y + 36, 150, 30), "DECLINE OFFER",
                () => Act(campaign.RespondToDiplomaticProposal(actor, false)), Live && !campaign.State.AwaitingCivilization,
                Clip: viewport, IconName: "guard", Description: "Refuse without spending either council's resources."));
            AddNegotiationMapButton(new(row.Right + 166, row.Y, 34, 34), "offer", [NegotiationCapital(actor)], clip: viewport);
        }
    }

    private void OpenDeal(bool peace = false)
    {
        negotiationMapReturn = null;
        negotiationMapPlots.Clear();
        proposedDeal = new() { Peace = peace };
        dealAsset = DealAsset.Gold;
        dealOffering = true;
        dealQuantity = 25;
        dealWarEnemy = null;
        dealWarActor = false;
        dealDivisionKind = MapFeatureKind.Subregion;
        ResetScroll("deal-assets");
        ResetScroll("deal-offer");
        ResetScroll("deal-request");
        OpenScreen(Screen.Deals);
    }

    private static string DealItemName(DealItem item, World world) => item.Asset switch
    {
        DealAsset.Unit => world.Units.FirstOrDefault(u => u.Id == item.EntityId) is { } unit ? Campaign.UnitName(unit) : "Unavailable unit",
        DealAsset.Settlement => world.Settlements.FirstOrDefault(c => c.Id == item.EntityId)?.Name ?? "Unavailable settlement",
        DealAsset.Tile => "Land tile",
        DealAsset.GeographicDivision => world.Features.FirstOrDefault(f => f.Id == item.FeatureId) is { } feature
            ? $"{feature.Name} ({feature.Kind})" : "Unavailable division",
        DealAsset.Technology or DealAsset.Civic => ProgressionCatalog.Get(item.UnlockId).Name,
        _ => $"{item.Amount} {item.Asset}"
    };

    private IEnumerable<DealItem> DealChoices()
    {
        int owner = dealOffering ? 0 : contactNation;
        if (owner < 0 || owner >= View.Nations.Count) yield break;
        if (dealAsset is DealAsset.Gold or DealAsset.Knowledge or DealAsset.Culture or DealAsset.Work or DealAsset.Food)
        {
            yield return new(dealAsset, dealQuantity);
            yield break;
        }
        if (dealAsset == DealAsset.Unit)
            foreach (var unit in View.Units.Where(u => u.Owner == owner && u.TransportId is null))
                yield return new(dealAsset, EntityId: unit.Id);
        else if (dealAsset == DealAsset.Settlement)
            foreach (var city in View.Settlements.Where(c => c.Owner == owner))
                yield return new(dealAsset, EntityId: city.Id);
        else if (dealAsset == DealAsset.Tile)
        {
            EnsureTerritory();
            for (int plot = 0; plot < View.Tiles.Length; plot++)
                if (territoryOwners[plot] == owner && !cityPlots.Contains(plot) && Campaign.IsExplored(View, plot))
                    yield return new(dealAsset, EntityId: plot);
        }
        else if (dealAsset == DealAsset.GeographicDivision)
        {
            EnsureTerritory();
            foreach (var feature in View.Features.Where(f => Campaign.IsDealDivision(f) && f.Kind == dealDivisionKind)
                .OrderBy(f => f.Name, StringComparer.Ordinal))
                if (feature.Plots.Any(p => View.ValidPlot(p) && territoryOwners[p] == owner) ||
                    View.Settlements.Any(c => c.Owner == owner && feature.Plots.Contains(c.Plot)))
                    yield return new(dealAsset, FeatureId: feature.Id);
        }
        else
            foreach (string id in View.Nations[owner].Unlocks)
                if (ProgressionCatalog.Nodes.Any(n => n.Id == id && n.Tree ==
                    (dealAsset == DealAsset.Technology ? ProgressionTree.Technology : ProgressionTree.Civic)))
                    yield return new(dealAsset, UnlockId: id);
    }

    private int NegotiationCapital(int owner) =>
        View.Settlements.Where(c => c.Owner == owner).MinBy(c => c.Id)?.Plot ??
        (owner >= 0 && owner < View.Nations.Count ? View.Nations[owner].HomelandPlot : -1);

    private string DealItemType(DealItem item) => item.Asset == DealAsset.GeographicDivision
        ? (View.Features.FirstOrDefault(f => f.Id == item.FeatureId)?.Kind.ToString() ?? "division").ToLowerInvariant()
        : item.Asset.ToString().ToLowerInvariant();

    private int[] NegotiationItemPlots(DealItem item, int owner) => item.Asset switch
    {
        DealAsset.Unit => View.Units.FirstOrDefault(u => u.Id == item.EntityId) is { } unit ? [unit.Plot] : [],
        DealAsset.Settlement => View.Settlements.FirstOrDefault(c => c.Id == item.EntityId) is { } city ? [city.Plot] : [],
        DealAsset.Tile => View.ValidPlot(item.EntityId) ? [item.EntityId] : [],
        DealAsset.GeographicDivision => View.Features.FirstOrDefault(f => f.Id == item.FeatureId) is { } feature
            ? new[] { feature.Plot }.Concat(feature.Plots).Where(View.ValidPlot).Distinct().ToArray() : [],
        _ => View.ValidPlot(NegotiationCapital(owner)) ? [NegotiationCapital(owner)] : []
    };

    private void AddNegotiationMapButton(Rectangle bounds, string itemType, int[] plots,
        DealItem? item = null, Rectangle? clip = null)
    {
        buttons.Add(new(bounds, $"Show this {itemType} on the map", () =>
        {
            negotiationMapReturn = screen;
            negotiationMapCampaign = campaign;
            negotiationMapPlots = plots.ToHashSet();
            OpenScreen(Screen.World);
            int anchor = plots.FirstOrDefault(MapExplored, plots[0]);
            FocusPlot(anchor);
            selectedUnit = item?.Asset == DealAsset.Unit ? item.EntityId : null;
            selectedCity = item?.Asset == DealAsset.Settlement ? item.EntityId :
                View.Settlements.FirstOrDefault(c => c.Plot == anchor)?.Id;
            hover = anchor;
        }, plots.Length > 0 && plots.All(View.ValidPlot) && !View.AwaitingCivilization, IconName: "magnifying-glass",
            Clip: clip, Description: $"Show this {itemType} on the map", IconOnly: true));
    }

    private void BuildNegotiationMapReturn()
    {
        if (negotiationMapReturn is not { } target || negotiationMapCampaign != campaign) return;
        buttons.Add(new(new Rectangle(455, 78, 310, 40), "RETURN TO NEGOTIATION", () =>
        {
            negotiationMapReturn = null;
            negotiationMapPlots.Clear();
            OpenScreen(target);
        }, IconName: "diplomacy", Description: "Restore the negotiation panel with its draft and submenu unchanged."));
    }

    private void DrawNegotiationMapHighlight()
    {
        if (negotiationMapReturn is null || negotiationMapCampaign != campaign) return;
        foreach (int plot in negotiationMapPlots)
            if (View.ValidPlot(plot) && MapExplored(plot) && Visible(plot))
                MapHex(Center(plot), Radius * .9f, Gold * .9f, 3);
    }

    private void BuildNegotiationButtons()
    {
        if (screen == Screen.Endeavors && diplomaticInbox) { BuildDiplomaticInbox(); return; }
        if (contactNation < 1 || !Campaign.HasMet(View, contactNation)) return;
        void Add(Rectangle bounds, string caption, Action action, string description, bool enabled = true, string icon = "diplomacy") =>
            buttons.Add(new(bounds, caption, action, enabled, IconName: icon, Description: description));
        if (screen == Screen.Endeavors)
        {
            var endeavors = Enum.GetValues<DiplomaticEndeavor>();
            for (int i = 0; i < endeavors.Length; i++)
            {
                var endeavor = endeavors[i];
                var legal = campaign.CanEndeavor(0, contactNation, endeavor);
                var cost = Campaign.EndeavorCost(endeavor);
                bool positive = Campaign.CooperativeEndeavor(endeavor);
                int row = positive ? i - 3 : i;
                Add(new(positive ? 670 : 90, 350 + row * (positive ? 70 : 92), 500, 60),
                    Campaign.EndeavorName(endeavor).ToUpperInvariant(), () =>
                        ConfirmDiplomaticAction($"COMMIT {cost.Gold} GOLD AND {cost.Culture} CULTURE?", () =>
                            Act(campaign.UndertakeEndeavor(0, contactNation, endeavor))),
                    $"{EndeavorDescription(endeavor)} {legal.Message}", Live && legal.Success,
                    positive ? "gold" : "guard");
                AddNegotiationMapButton(new(positive ? 1176 : 596, 350 + row * (positive ? 70 : 92), 34, 34),
                    "endeavor", [NegotiationCapital(contactNation)]);
            }
            return;
        }
        Add(new(90, 248, 245, 40), dealOffering ? "OFFER OUR ASSETS" : "REQUEST THEIR ASSETS", () =>
        {
            dealOffering = !dealOffering;
            ResetScroll("deal-assets");
        }, "Switch the assets being selected. Both sides of the treaty remain visible.");
        if (dealAsset == DealAsset.GeographicDivision)
            Add(new(350, 248, 175, 40), dealDivisionKind.ToString().ToUpperInvariant(), () =>
            {
                var kinds = new[] { MapFeatureKind.Subregion, MapFeatureKind.Region, MapFeatureKind.Subcontinent, MapFeatureKind.Continent };
                dealDivisionKind = kinds[(Array.IndexOf(kinds, dealDivisionKind) + 1) % kinds.Length];
                ResetScroll("deal-assets");
            }, "Choose subregions, regions, subcontinents or continents from the world's recorded memberships.");
        else
            Add(new(350, 248, 175, 40), $"AMOUNT {dealQuantity}", () =>
                dealQuantity = dealQuantity == 1000 ? 25 : dealQuantity * 2 > 1000 ? 1000 : dealQuantity * 2,
                "Choose the quantity of gold, knowledge, culture, food or accumulated capital work.");
        var types = Enum.GetValues<DealAsset>();
        for (int i = 0; i < types.Length; i++)
        {
            var type = types[i];
            Add(new(90 + i % 4 * 112, 300 + i / 4 * 42, 106, 34),
                type == DealAsset.GeographicDivision ? "DIVISIONS" : type.ToString().ToUpperInvariant(),
                () => { dealAsset = type; ResetScroll("deal-assets"); }, $"Choose specific {type.ToString().ToLowerInvariant()} assets.");
        }
        var choices = DealChoices().ToArray();
        var viewport = new Rectangle(90, 438, 438, 270);
        double offset = PaneScrollbar("deal-assets", VerticalScrollTrack(viewport), viewport, choices.Length * 40);
        for (int i = 0; i < choices.Length; i++)
        {
            var item = choices[i];
            var list = dealOffering ? proposedDeal.Offer : proposedDeal.Request;
            bool selected = list.Any(a => a.Asset == item.Asset && a.EntityId == item.EntityId && a.UnlockId == item.UnlockId && a.FeatureId == item.FeatureId);
            var bounds = new Rectangle(viewport.X, viewport.Y + i * 40 - ScrollPixels(offset), viewport.Width - 42, 34);
            if (InScrollViewport(bounds, viewport))
            {
                buttons.Add(new(bounds, (selected ? "[X] " : "[ ] ") + DealItemName(item, View), () =>
                {
                    var existing = list.FirstOrDefault(a => a.Asset == item.Asset && a.EntityId == item.EntityId && a.UnlockId == item.UnlockId && a.FeatureId == item.FeatureId);
                    if (existing is not null) list.Remove(existing); else list.Add(item);
                }, Clip: viewport, IconName: "writing", Description:
                    "Add or remove this specific treaty asset. Divisions cede ALL currently owned tiles and settlements within their membership, never units. Overlapping territorial terms are illegal. Unlocks share knowledge; explicitly offered carriers transfer with cargo. No asset changes hands before acceptance."));
                AddNegotiationMapButton(new(bounds.Right + 6, bounds.Y, 34, 34), DealItemType(item),
                    NegotiationItemPlots(item, dealOffering ? 0 : contactNation), item, viewport);
            }
        }
        BuildDraftRows(proposedDeal.Offer, 580, "deal-offer", 0);
        BuildDraftRows(proposedDeal.Request, 880, "deal-request", contactNation);
        void Term(int x, int y, string caption, bool selected, DealTreatyTerm term, Action toggle,
            string description, string icon)
        {
            var legal = campaign.CanProposeDealTerm(0, contactNation, proposedDeal, term, dealWarEnemy, dealWarActor);
            Add(new(x, y, 240, 36), $"[{(selected ? "X" : " ")}] {caption}", toggle,
                $"{description} {legal.Message} No oath or asset is enacted before acceptance.",
                Live && (selected || legal.Success), icon);
            AddNegotiationMapButton(new(x + 246, y, 34, 34), term switch
            {
                DealTreatyTerm.OurSubmission or DealTreatyTerm.TheirSubmission => "submission",
                DealTreatyTerm.OpenBorders => "open borders",
                _ => term.ToString().ToLowerInvariant()
            }, [NegotiationCapital(contactNation)]);
        }
        Term(580, 572, "MAKE PEACE", proposedDeal.Peace, DealTreatyTerm.Peace,
            () => proposedDeal.Peace = !proposedDeal.Peace, "Quench the present war between our councils.", "diplomacy");
        Term(880, 572, "OPEN BORDERS", proposedDeal.OpenBorders, DealTreatyTerm.OpenBorders,
            () => proposedDeal.OpenBorders = !proposedDeal.OpenBorders, "Grant mutual safe passage in peacetime.", "guard");
        Term(580, 616, "ALLIANCE", proposedDeal.Alliance, DealTreatyTerm.Alliance,
            () => proposedDeal.Alliance = !proposedDeal.Alliance, "Bind two independent councils in alliance.", "diplomacy");
        Term(880, 616, "TRADE ACCORD", proposedDeal.Trade, DealTreatyTerm.Trade,
            () => proposedDeal.Trade = !proposedDeal.Trade, "Open a trade route between our capitals.", "gold");
        Term(580, 660, "OFFER OUR SUBMISSION", proposedDeal.SubmitActor == true, DealTreatyTerm.OurSubmission,
            () => proposedDeal.SubmitActor = proposedDeal.SubmitActor == true ? null : true,
            "Offer our oath to their ruler. Retain our holds and companies; grant passage, tribute and answer the overlord's wars.", "guard");
        Term(880, 660, "REQUEST THEIR SUBMISSION", proposedDeal.SubmitActor == false, DealTreatyTerm.TheirSubmission,
            () => proposedDeal.SubmitActor = proposedDeal.SubmitActor == false ? null : false,
            "Request their oath to our ruler. Their council retains its holds; this obligation requires sufficient concessions or pressure.", "guard");
        var enemies = View.Nations.Where(n => n.Id != 0 && n.Id != contactNation && Campaign.HasMet(View, n.Id)).ToArray();
        Add(new(580, 704, 150, 36), dealWarEnemy is int enemy ? FitText(View.Nations[enemy].Name, 112, 1) : "WAR ENEMY", () =>
        {
            int index = Array.FindIndex(enemies, n => n.Id == dealWarEnemy);
            dealWarEnemy = enemies[(index + 1) % enemies.Length].Id;
            proposedDeal.JoinWarTarget = null;
        }, enemies.Length == 0 ? "No known third people can be named in a war covenant." :
            "Choose a specific known third people as the enemy. One signatory must already be fighting them.",
            Live && enemies.Length > 0, "guard");
        AddNegotiationMapButton(new(736, 704, 34, 34), "people", dealWarEnemy is int namedEnemy ? [NegotiationCapital(namedEnemy)] : []);
        Add(new(780, 704, 140, 36), dealWarActor ? "WE JOIN" : "THEY JOIN", () =>
        {
            dealWarActor = !dealWarActor;
            proposedDeal.JoinWarTarget = null;
        }, "Choose whose companies must answer this war. The other signatory must already be at war with the named enemy.", Live, "guard");
        AddNegotiationMapButton(new(926, 704, 34, 34), "council", [NegotiationCapital(dealWarActor ? 0 : contactNation)]);
        var joinLegal = campaign.CanProposeDealTerm(0, contactNation, proposedDeal, DealTreatyTerm.JoinWar, dealWarEnemy, dealWarActor);
        Add(new(970, 704, 190, 36), $"[{(proposedDeal.JoinWarTarget is null ? " " : "X")}] JOIN WAR", () =>
        {
            proposedDeal.JoinWarTarget = proposedDeal.JoinWarTarget is null ? dealWarEnemy : null;
            proposedDeal.JoinWarActor = dealWarActor;
        }, $"Pledge the selected council against the named enemy in an ongoing war. {joinLegal.Message} Alliances and oaths must permit entry; the council weighs this military burden.",
            Live && (proposedDeal.JoinWarTarget is not null || joinLegal.Success), "guard");
        AddNegotiationMapButton(new(1166, 704, 34, 34), "war", dealWarEnemy is int warEnemy ? [NegotiationCapital(warEnemy)] : []);
        Add(new(580, 748, 260, 40), "CLEAR TERMS", () => proposedDeal = new(), "Remove all proposed assets and agreements, including terms that have become invalid.", Live, "writing");
        var legality = campaign.CanProposeDeal(0, contactNation, proposedDeal);
        Add(new(870, 748, 290, 40), "PROPOSE TREATY", () =>
        {
            Act(campaign.ProposeDeal(0, contactNation, proposedDeal));
            if (!messageError) OpenScreen(Screen.Diplomacy);
        }, legality.Message + " The other council evaluates value, relations and military pressure.", Live && legality.Success);
    }

    private void BuildDraftRows(List<DealItem> items, int x, string key, int owner)
    {
        var viewport = new Rectangle(x + 10, 298, 260, 240);
        int offset = ScrollPixels(PaneScrollbar(key, VerticalScrollTrack(viewport), viewport, items.Count * 40));
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var row = new Rectangle(viewport.X, viewport.Y + i * 40 - offset, 216, 34);
            if (!InScrollViewport(row, viewport)) continue;
            buttons.Add(new(row, DealItemName(item, View), () => items.Remove(item), Clip: viewport,
                IconName: "writing", Description: "Remove this asset from the draft. No ownership changes until acceptance."));
            AddNegotiationMapButton(new(row.Right + 6, row.Y, 34, 34), DealItemType(item),
                NegotiationItemPlots(item, owner), item, viewport);
        }
    }

    private static string EndeavorDescription(DiplomaticEndeavor endeavor) => endeavor switch
    {
        DiplomaticEndeavor.SabotageWork => "Destroy up to ten accumulated work at their capital.",
        DiplomaticEndeavor.AssassinateLeader => "Leave their leadership vacant for five turns, slowing movement and production.",
        DiplomaticEndeavor.PromoteDisloyalty => "Stir three turns of unrest at their capital.",
        DiplomaticEndeavor.EncourageTrade => "Support ten turns of exchange, yielding two gold per turn to both councils.",
        DiplomaticEndeavor.SupportEmigration => "Support one household's passage from your capital to theirs.",
        DiplomaticEndeavor.OpenBorders => "Grant mutual passage through each other's territory while peace endures.",
        DiplomaticEndeavor.TradeMaps => "Exchange your recorded explorations. Charts reveal terrain, not the positions of unseen companies.",
        _ => ""
    };

    private void DrawNegotiation()
    {
        if (screen == Screen.Endeavors && diplomaticInbox)
        {
            Icon("diplomacy", new Rectangle(90, 233, 30, 30), Gold);
            font.Draw(batch, "COURIERS TO YOUR COUNCIL", 130, 240, Gold, 2);
            if (campaign.State.DiplomaticProposals.Count == 0)
                font.Draw(batch, "No offers await your reply.", 90, 300, Light, 1, modern: true);
            return;
        }
        if (contactNation < 1 || contactNation >= View.Nations.Count) return;
        if (screen == Screen.Endeavors)
        {
            font.Draw(batch, FitText(View.Nations[contactNation].Name, 1050, 2), 90, 244, Light, 2);
            font.Draw(batch, "COVERT ENDEAVORS", 90, 304, Red, 2);
            font.Draw(batch, "COOPERATIVE ENDEAVORS", 670, 304, Teal, 2);
            font.Wrapped(batch, "Covert endeavors may fail. Committed resources are spent either way; exposed plots damage relations.",
                90, 690, 90, Light, 3);
        }
        else
        {
            DrawOffer("OUR OFFER", 580);
            DrawOffer("THEIR OFFER", 880);
            var legal = campaign.CanProposeDeal(0, contactNation, proposedDeal);
            string evaluation = legal.Success ? $"COUNCIL BALANCE {campaign.DealBalance(0, contactNation, proposedDeal)}" : legal.Message;
            font.Wrapped(batch, evaluation, 580, 800, 65, legal.Success ? Light : Red, 2);
        }
        if (messageError) font.Wrapped(batch, message, 90, 850, 100, Red, 2);

        void DrawOffer(string heading, int x)
        {
            GlassPanel(new Rectangle(x, 248, 280, 304), radius: 12);
            Icon("writing", new Rectangle(x + 12, 258, 28, 28), Light);
            font.Draw(batch, heading, x + 48, 264, Light, 1);
        }
    }
}
