using UnityEngine;

public class AbilityController : MonoBehaviour
{
    public AbilityBase DefaultAbility => _defaultAbility;
    public AbilityBase ActiveAbility => _activeAbility;

    [Header("Abilities")]
    [SerializeField] private AbilityBase _defaultAbility;
    [SerializeField] private AbilityBase _activeAbility;

    /// <summary>
    /// Replaces the default ability. Used by <see cref="ShipEquipment"/> to apply the ability of its level when
    /// it loads; not meant to be called during combat.
    /// </summary>
    public void SetDefaultAbility(AbilityBase ability) => _defaultAbility = ability;
}
