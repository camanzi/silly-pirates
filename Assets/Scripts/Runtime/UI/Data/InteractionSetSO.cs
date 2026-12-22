using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewInteractionSet", menuName = "UI/Interactions/Set")]
public class InteractionSetSO : ScriptableObject
{
    [Header("Main Action")]
    [SerializeField] private InteractionActionSO _mainAction;
    [SerializeField] private Sprite _cooldownIcon;
    [Tooltip("Shown in the status ring while the equipment is not awake yet. Empty = the main action's icon")]
    [SerializeField] private Sprite _dormantIcon;
    [Tooltip("Optional: takes the main action's place in the status ring while the equipment is awake. Empty = the main action stays")]
    [SerializeField] private InteractionActionSO _awakeMainAction;

    [Header("Secondary Actions")]
    [SerializeField] private List<InteractionActionSO> _availableActions;

    public InteractionActionSO MainAction => _mainAction;
    public Sprite CooldownIcon => _cooldownIcon;
    public Sprite DormantIcon => _dormantIcon;
    public InteractionActionSO AwakeMainAction => _awakeMainAction;
    public List<InteractionActionSO> AvailableActions => _availableActions;
}