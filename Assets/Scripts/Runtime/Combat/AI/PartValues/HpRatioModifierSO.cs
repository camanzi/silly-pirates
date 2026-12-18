using UnityEngine;

/// <summary>
/// Base of the modifiers driven by an HP ratio: the operand is a linear interpolation between
/// <see cref="ValueAtZeroHp"/> (ratio 0) and <see cref="ValueAtFullHp"/> (ratio 1). Subclasses only pick
/// which ratio. Defaults are neutral for Multiply (1 → 1).
/// </summary>
public abstract class HpRatioModifierSO : PartValueModifierSO
{
    [Tooltip("Operand when the HP ratio is 0 (nearly dead)")]
    [SerializeField] private float _valueAtZeroHp = 1f;

    [Tooltip("Operand when the HP ratio is 1 (full health)")]
    [SerializeField] private float _valueAtFullHp = 1f;

    public float ValueAtZeroHp { get => _valueAtZeroHp; internal set => _valueAtZeroHp = value; }
    public float ValueAtFullHp { get => _valueAtFullHp; internal set => _valueAtFullHp = value; }

    /// <summary>The ratio in [0, 1] this modifier reads from the context.</summary>
    protected abstract float GetRatio(in PartValueContext context);

    protected override bool TryGetOperand(in PartValueContext context, out float operand)
    {
        operand = Mathf.Lerp(_valueAtZeroHp, _valueAtFullHp, GetRatio(context));
        return true;
    }
}
