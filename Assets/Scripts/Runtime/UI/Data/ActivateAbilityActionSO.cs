using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(fileName = "ActivateAbilityActionSO", menuName = "UI/Interactions/Equipment/Activate Ability Action")]
public class ActivateAbilityActionSO : InteractionActionSO
{
    [SerializeField] private InteractableElementEventChannel _selectedAbilityChannel;
    public override bool ExecuteAction(IInteractableElement element, ITurnAgent interactingAgent)
    {
        if (element is not ShipEquipment shooter) return false;

        _selectedAbilityChannel.RaiseEvent(shooter);
        return true;
    }

    public override bool CanExecute(IInteractableElement element, ITurnAgent interactingAgent)
        => CanShow(element, interactingAgent) && IsReachableBy(element, interactingAgent);

    // Out of range the action stays visible, disabled: the range is only part of CanExecute.
    public override bool CanShow(IInteractableElement element, ITurnAgent interactingAgent)
    {
        if (element is not IAwakable awakable) return false;
        // Acts by itself once awake: the crew only awakens it, even if its interaction set offers this action.
        if (element is IAutoActivatedEquipment) return false;

        return awakable.IsAwake;
    }

    public override AbilityCostPayload GetHoverCost(IInteractableElement element, ITurnAgent agent)
    {
        if (element is IAbilityHolder holder)
            return new AbilityCostPayload(holder.ActiveAbilityController?.ActiveAbility?.ActionPointCost ?? 0, 0);
        return AbilityCostPayload.Empty;
    }
}
