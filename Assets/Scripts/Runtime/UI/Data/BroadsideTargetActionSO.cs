using UnityEngine;

/// <summary>
/// The centre of an awake automatic equipment's menu: it shows WHO the equipment is aiming at in the next
/// broadside. Its icon is not fixed: it is the icon of the target frozen in the broadside roster (an enemy's
/// turn icon, or an enemy part's icon in Satellite mode), and the authored <see cref="InteractionActionSO.Icon"/>
/// only while there is no live target (not picked yet, or already dead).
///
/// Does nothing yet: it is the hook for the override picker, where clicking it will list the available targets
/// and let the crew "convince" the equipment to aim elsewhere (see <see cref="BroadsideRosterSO.SetOverrideTarget"/>).
/// </summary>
[CreateAssetMenu(fileName = "BroadsideTargetActionSO", menuName = "UI/Interactions/Equipment/Broadside Target Action")]
public class BroadsideTargetActionSO : InteractionActionSO
{
    public override bool ExecuteAction(IInteractableElement element, ITurnAgent interactingAgent) => false;

    // Only the range gate for now: in range the icon reads at full opacity, out of range dimmed like any other
    // action the crew member cannot reach.
    public override bool CanExecute(IInteractableElement element, ITurnAgent interactingAgent)
        => element is AutomaticOffensiveEquipment && IsReachableBy(element, interactingAgent);

    // Never among the radial buttons: it lives in the status ring only.
    public override bool CanShow(IInteractableElement element, ITurnAgent interactingAgent) => false;

    public override Sprite GetIcon(IInteractableElement element, ITurnAgent agent)
    {
        if (element is AutomaticOffensiveEquipment equipment && equipment.TryGetBroadsideTarget(out ITargettable target))
        {
            Sprite targetIcon = ResolveTargetIcon(target);
            if (targetIcon != null) return targetIcon;
        }

        return Icon;
    }

    /// <summary>
    /// The icon a broadside target stands for: its own <see cref="ITargetIconProvider"/> icon, else its turn icon.
    /// Null for a dead target or one with no icon authored, so the caller falls back to the action's icon.
    /// </summary>
    internal static Sprite ResolveTargetIcon(ITargettable target)
    {
        if (target == null) return null;
        if (target is IHealthOwner owner && owner.Health != null && !owner.Health.IsAlive) return null;

        if (target is ITargetIconProvider provider && provider.TargetIcon != null) return provider.TargetIcon;
        if (target is ITurnAgent agent && agent.RenderingData != null) return agent.RenderingData.TurnAgentIcon;
        return null;
    }
}
