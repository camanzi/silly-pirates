using UnityEngine;

/// <summary>
/// Applies <see cref="Value"/> only when the part's owner has a given role (e.g. a boss's parts are worth
/// ×1.5). Multiply by default, as the name says; the mode stays configurable like every modifier.
/// </summary>
[CreateAssetMenu(fileName = "PVM_OwnerRole", menuName = "Combat/AI/Part Value Modifiers/Owner Role")]
public class OwnerRoleMultiplierSO : PartValueModifierSO
{
    [Tooltip("The owner role this modifier applies to")]
    [SerializeField] private EnemyRole _role = EnemyRole.Boss;

    [Tooltip("Operand applied when the owner has the role")]
    [SerializeField] private float _value = 1.5f;

    public EnemyRole Role { get => _role; internal set => _role = value; }
    public float Value { get => _value; internal set => _value = value; }

    protected override bool TryGetOperand(in PartValueContext context, out float operand)
    {
        operand = _value;
        return context.OwnerRole == _role;
    }
}
