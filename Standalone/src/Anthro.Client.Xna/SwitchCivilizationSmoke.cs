using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private bool SetupSwitchCivilizationSmoke()
    {
        if (smokeView is not ("switch-civilization" or "switch-civilization-confirm" or
            "switch-civilization-earth" or "switch-civilization-founder")) return false;
        campaign = smokeView == "switch-civilization-earth"
            ? Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3, foundersOnly: true)
            : Campaign.Create(7241, foundersOnly: smokeView == "switch-civilization-founder");
        if (smokeView == "switch-civilization-earth")
        {
            for (int actor = 0; actor < campaign.State.Nations.Count; actor++)
            {
                campaign.State.ActivePlayer = actor;
                var result = campaign.Found(actor, campaign.State.Units.First(u => u.Owner == actor && u.Kind == UnitKind.Founder).Id);
                if (!result.Success) throw new InvalidOperationException(result.Message);
            }
            campaign.State.ActivePlayer = 0;
        }
        hasCampaign = true;
        historyIndex = -1;
        string state = System.Text.Json.JsonSerializer.Serialize(campaign.State);
        var originalPan = pan;
        float originalZoom = zoom;
        OpenScreen(Screen.Pause);
        BuildFrontendButtons();
        buttons.Single(b => b.Caption == "SWITCH ACTIVE CIVILIZATION").Activate();
        BuildFrontendButtons();
        buttons.Single(b => b.Caption == "CLOSE").Activate();
        if (screen != Screen.Pause || pan != originalPan || zoom != originalZoom ||
            state != System.Text.Json.JsonSerializer.Serialize(campaign.State))
            throw new InvalidOperationException("Closing the civilization chooser mutated the campaign or failed to restore its map camera.");
        OpenCivilizationSwitch();
        BuildFrontendButtons();
        string targetName = campaign.State.Nations[1].Name;
        buttons.Single(b => b.Caption.EndsWith(targetName, StringComparison.Ordinal)).Activate();
        BuildFrontendButtons();
        if (!buttons.Single(b => b.Caption == "CONFIRM SWITCH").Enabled ||
            buttons.Any(b => b.Caption.Contains("XY", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("The civilization chooser is missing a legal confirmation or displays coordinates.");
        if (smokeView == "switch-civilization-confirm")
        {
            var formerEntities = campaign.State.Units.Where(u => u.Owner == 0).Select(u => u.Id).ToArray();
            proposedDeal.Offer.Add(new(DealAsset.Gold, 25));
            negotiationMapReturn = Screen.Deals;
            negotiationMapCampaign = campaign;
            negotiationMapPlots.Add(campaign.State.Units[0].Plot);
            contactNation = 1;
            buttons.Single(b => b.Caption == "CONFIRM SWITCH").Activate();
            if (screen != Screen.World || campaign.State.Nations[0].Name != targetName ||
                !formerEntities.All(id => campaign.State.Units.Single(u => u.Id == id).Owner == 1) ||
                contactNation != -1 || proposedDeal.Offer.Count != 0 || negotiationMapReturn is not null ||
                negotiationMapPlots.Count != 0 || selectedUnit is not int selected ||
                campaign.State.Units.Single(u => u.Id == selected).Owner != 0)
                throw new InvalidOperationException("Confirming the switch did not transfer command safely or left a stale diplomatic draft.");
        }
        return true;
    }

    private void CheckCivilizationSwitchSmoke()
    {
        if (smokeView is not ("switch-civilization" or "switch-civilization-earth" or "switch-civilization-founder")) return;
        if (screen != Screen.SwitchCivilization || switchShadow is null || switchShadowKey.World != View ||
            switchTerritory.Count == 0 || !Layer("countryLabels") || !Layer("labelArches") || Layer("fog"))
            throw new InvalidOperationException("The chooser did not render its selected territory and arched atlas lettering.");
        var pixels = new Color[switchShadow.Width * switchShadow.Height];
        switchShadow.GetData(pixels);
        if (!pixels.Any(c => c.A == 0) || !pixels.Any(c => c.A >= 150))
            throw new InvalidOperationException("The chooser's shadow does not distinguish the selected civilization from the rest of the map.");
    }
}
