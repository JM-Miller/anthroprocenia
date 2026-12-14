using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void Select(int plot, int? unitId = null, bool preferCity = false)
    {
        if (plot < 0)
            return;
        if (!MapExplored(plot))
        {
            selectedUnit = selectedCity = null;
            selectionPopup = false;
            Act(CommandResult.Ok("These lands remain beyond your scouts' sight."));
            return;
        }

        var candidates = View.Units.Where(u => UnitOnMap(u) && Layer("units") && MapSeen(plot) && u.Plot == plot).OrderBy(u => u.Owner == 0 ? 0 : 1).ThenBy(u => u.Id).ToArray();
        var unit = preferCity ? null : candidates.FirstOrDefault(u => u.Id == unitId) ?? candidates.FirstOrDefault();
        selectedUnit = unit?.Id;
        selectedCity = Layer("settlements") && MapSeen(plot) ? View.Settlements.FirstOrDefault(c => c.Plot == plot)?.Id : null;
        if (unit is not null)
            message = $"{View.Nations[unit.Owner].Name}: {Campaign.UnitName(unit)}. Right-click an adjacent hex to march or attack.";
        else
            message = $"{View.Tiles[plot].Terrain}. Select a company to issue orders.";
        // optionalAudio.PlayEffect(AudioCue.Select);
        messageError = false;
        selectionPopup = unit is not null || selectedCity is not null;
    }

    private void Act(CommandResult result)
    {
        // optionalAudio.PlayEffect(result.Success ? AudioCue.Success : AudioCue.Error);
        message = result.Message;
        messageError = !result.Success;
        messageSeconds = 6;
        if (result.Success)
        {
            routeKey = default;
            tileTooltipWorld = null;
            territoryWorld = null;
            terrainWorld = null;
            campaign.RefreshExploration();
        }
    }

    private void EndTurn()
    {
        if (!aiAutoplay && Live && campaign.State.Winner is null && !campaign.State.AwaitingCivilization &&
            campaign.FirstPendingOrder() is { } blocker)
        {
            Act(CommandResult.Fail(campaign.CanEndTurn().Message));
            if (blocker.Kind is TurnOrderKind.Technology or TurnOrderKind.Civic)
            {
                OpenProgression(false);
                progressionTree = blocker.Kind == TurnOrderKind.Technology ? ProgressionTree.Technology : ProgressionTree.Civic;
                progressionSelection = ProgressionCatalog.Nodes.First(n => n.Tree == progressionTree &&
                    n.Era <= campaign.State.Era && campaign.ProgressionAvailable(0, n.Id)).Id;
                FocusResearchBranch();
            }
            else
            {
                OpenScreen(Screen.World);
                selectedUnit = blocker.Kind == TurnOrderKind.Unit ? blocker.EntityId : null;
                selectedCity = blocker.Kind == TurnOrderKind.Settlement ? blocker.EntityId : null;
                int plot = selectedUnit is int unit ? campaign.State.Units.First(u => u.Id == unit).Plot :
                    campaign.State.Settlements.First(c => c.Id == selectedCity).Plot;
                FocusPlot(plot);
                selectionPopup = true;
            }
            return;
        }
        // optionalAudio.PlayEffect(AudioCue.Turn);
        Act(campaign.EndTurn(aiAutoplay));
        if (!messageError && settings.AutoSave && !smokeTest)
            Save(false);
        if (messageError || campaign.State.Winner is not null)
            StopAutoplay();
        if (campaign.State.AwaitingCivilization)
            OpenScreen(Screen.World);
        else if (!messageError && !aiAutoplay && campaign.State.DiplomaticProposals.Count > 0)
            OpenDiplomaticInbox();
    }

    private void StopAutoplay()
    {
        aiAutoplay = false;
        autoplayClock = 0;
    }

    private void ToggleAutoplay()
    {
        if (aiAutoplay)
        {
            StopAutoplay();
            Act(CommandResult.Ok("Your council awaits your orders."));
            return;
        }

        if (!Live || campaign.State.Winner is not null || campaign.State.AwaitingCivilization)
        {
            Act(CommandResult.Fail("Return to an active chronicle before entrusting your council."));
            return;
        }

        aiAutoplay = true;
        autoplayClock = 0;
        Act(CommandResult.Ok("Your council commands your people. Select this seal again to reclaim command."));
    }

    private void Browse(int direction)
    {
        StopAutoplay();
        // optionalAudio.PlayEffect(AudioCue.Scroll);
        int index = historyIndex < 0 ? campaign.History.Count : historyIndex;
        index = Math.Clamp(index + direction, 0, campaign.History.Count);
        historyIndex = index == campaign.History.Count ? -1 : index;
        selectedUnit = null;
        selectedCity = null;
        Act(CommandResult.Ok(Live ? "Returned to the present." : "The past stands recorded. Return to the present to issue orders."));
    }

    private void Present()
    {
        // optionalAudio.PlayEffect(AudioCue.Select);
        historyIndex = -1;
    }

    private Campaign campaign = Campaign.Create(7241);

    private World View => historyIndex < 0 ? campaign.State : campaign.History[historyIndex];

    private bool Live => historyIndex < 0;

    private int historyIndex = -1;

    private int? selectedUnit;

    private int? selectedCity;

    private bool aiAutoplay;

    private double autoplayClock;

    private string message = "A new chronicle begins. Select your company; hold the right button to chart a march, then release to issue it.";

    private bool messageError;

    private double messageSeconds = 6;

    private bool hasCampaign;
}
