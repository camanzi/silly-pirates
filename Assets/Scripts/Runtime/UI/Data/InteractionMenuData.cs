using UnityEngine;

public abstract class InteractionActionSO : ScriptableObject
{
    [SerializeField] private string _actionName;
    [SerializeField] private Sprite _icon;

    [Tooltip("When on, the action can be executed only while the acting crew member is within its interaction range. " +
             "Out of range it is still shown (the menu also opens on hover), but disabled.")]
    [SerializeField] private bool _requiresInteractionRange = true;

    public string ActionName => _actionName;
    public Sprite Icon => _icon;
    public bool RequiresInteractionRange => _requiresInteractionRange;

    public abstract bool ExecuteAction(IInteractableElement element, ITurnAgent interactingAgent);

    public abstract bool CanExecute(IInteractableElement element, ITurnAgent interactingAgent);

    public virtual bool CanShow(IInteractableElement element, ITurnAgent interactingAgent)
        => CanExecute(element, interactingAgent);

    public virtual AbilityCostPayload GetHoverCost(IInteractableElement element, ITurnAgent agent) => AbilityCostPayload.Empty;

    public virtual int GetHoverAwakeningPreview(IInteractableElement element, ITurnAgent agent) => 0;

    /// <summary>The icon to show for this action on <paramref name="element"/>. Default: the authored <see cref="Icon"/>.</summary>
    public virtual Sprite GetIcon(IInteractableElement element, ITurnAgent agent) => _icon;

    /// <summary>
    /// The range gate for <see cref="CanExecute"/>: always true when the action does not require the range.
    /// Kept out of <see cref="CanShow"/> on purpose, so an out-of-range action shows up disabled instead of
    /// disappearing.
    /// </summary>
    protected bool IsReachableBy(IInteractableElement element, ITurnAgent agent)
        => !_requiresInteractionRange || InteractionRangeUtils.IsInRange(element, agent);
}
