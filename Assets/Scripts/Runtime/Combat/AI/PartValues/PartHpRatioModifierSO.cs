using UnityEngine;

/// <summary>
/// Scales a part's value with its own HP ratio: e.g. a part already close to breaking is worth more, since
/// finishing it costs less.
/// </summary>
[CreateAssetMenu(fileName = "PVM_PartHpRatio", menuName = "Combat/AI/Part Value Modifiers/Part HP Ratio")]
public class PartHpRatioModifierSO : HpRatioModifierSO
{
    protected override float GetRatio(in PartValueContext context) => context.PartHpRatio;
}
