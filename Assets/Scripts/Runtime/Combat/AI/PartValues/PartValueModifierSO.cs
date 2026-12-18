using UnityEngine;

public enum PartValueModifierMode { Add, Multiply }

public enum PartValueChannel { Both, Utility, Danger }

/// <summary>
/// One step that adjusts a part's <see cref="PartValues"/>, applied by <see cref="EnemyPartSO.Evaluate"/> in
/// list order: the operand is either added to or multiplies the selected channel(s).
///
/// Stateless template shared by every part referencing it, and pure: it reads only the
/// <see cref="PartValueContext"/>, never a live object, so the broadside simulation can evaluate it on
/// predicted numbers.
/// </summary>
public abstract class PartValueModifierSO : ScriptableObject
{
    [Tooltip("Add: the operand is added to the value. Multiply: the value is multiplied by the operand")]
    [SerializeField] private PartValueModifierMode _mode = PartValueModifierMode.Multiply;

    [Tooltip("Which value the modifier changes")]
    [SerializeField] private PartValueChannel _affects = PartValueChannel.Both;

    /// <summary>Internal setter: test seam, the field is authored in the Inspector.</summary>
    public PartValueModifierMode Mode { get => _mode; internal set => _mode = value; }

    /// <summary>Internal setter: test seam, the field is authored in the Inspector.</summary>
    public PartValueChannel Affects { get => _affects; internal set => _affects = value; }

    /// <summary>
    /// The operand for this context. False when the modifier does not apply at all (the values pass through
    /// untouched, whatever the mode).
    /// </summary>
    protected abstract bool TryGetOperand(in PartValueContext context, out float operand);

    public PartValues Apply(PartValues values, in PartValueContext context)
    {
        if (!TryGetOperand(context, out float operand)) return values;

        float utility = values.Utility;
        float danger = values.Danger;
        if (_affects != PartValueChannel.Danger) utility = Combine(utility, operand);
        if (_affects != PartValueChannel.Utility) danger = Combine(danger, operand);
        return new PartValues(utility, danger);
    }

    private float Combine(float value, float operand)
        => _mode == PartValueModifierMode.Add ? value + operand : value * operand;
}
