using UnityEngine;

[CreateAssetMenu(fileName = "AwakeActionSO", menuName = "UI/Interactions/Equipment/Awake Action")]
public class AwakeActionSO : InteractionActionSO
{
    [SerializeField] private int _actionCost;

    protected int ActionCost => _actionCost;

    public override bool ExecuteAction(IInteractableElement element, ITurnAgent interactingAgent)
    {
        if (element is not IAwakable awakable) return false;

        var holder = interactingAgent as IAwakeningModifierHolder;
        int bonus = holder?.TotalAwakeningBonus ?? 0;

        if (bonus > 0)
            holder.NotifyAwakeningContribution(awakable);

        awakable.AddAwakeningPoints(1 + bonus);
        interactingAgent.RemainingActionPoints -= _actionCost;
        return true;
    }

    public override bool CanExecute(IInteractableElement element, ITurnAgent interactingAgent)
    {
        if (interactingAgent == null) return false;
        if (element is not IAwakable awakable || awakable.IsOnCooldown) return false;

        return interactingAgent.RemainingActionPoints >= _actionCost
            && !awakable.IsAwake
            && IsReachableBy(element, interactingAgent);
    }

    public override bool CanShow(IInteractableElement element, ITurnAgent interactingAgent)
    {
        if (element is not IAwakable awakable) return false;
        return !awakable.IsOnCooldown && !awakable.IsAwake;
    }

    public override AbilityCostPayload GetHoverCost(IInteractableElement element, ITurnAgent agent) => new AbilityCostPayload(_actionCost, 0);

    public override int GetHoverAwakeningPreview(IInteractableElement element, ITurnAgent agent)
    {
        var holder = agent as IAwakeningModifierHolder;
        int gain = 1 + (holder?.TotalAwakeningBonus ?? 0);

        // Same clamp as AddAwakeningPoints: the preview never shows points that would be discarded.
        if (element is IAwakable awakable)
            gain = Mathf.Min(gain, Mathf.Max(0, awakable.MaxAwakeningPoints - awakable.CurrentAwakeningPoints));

        return gain;
    }
}
