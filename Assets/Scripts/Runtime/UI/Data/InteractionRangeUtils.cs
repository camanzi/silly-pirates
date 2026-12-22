/// <summary>
/// The interaction range check shared by the menu actions. Same measure as
/// <see cref="InteractableGridElement.CheckProximity"/>: the distance from the element's closest footprint cell
/// to the agent's cell, compared with the agent's <see cref="TurnAgentDataSO.InteractionRange"/>.
/// </summary>
public static class InteractionRangeUtils
{
    /// <summary>
    /// False when either side is not on the grid (an enemy, the ship, a null agent): only a crew member standing
    /// on the grid can be in range of an element.
    /// </summary>
    public static bool IsInRange(IInteractableElement element, ITurnAgent agent)
    {
        if (element is not GridElement target || agent is not GridElement actor || agent.AgentData == null)
            return false;

        return IsWithin(target.DistanceTo(actor.gridPosition), agent.AgentData.InteractionRange);
    }

    public static bool IsWithin(int distance, int range) => distance <= range;
}
