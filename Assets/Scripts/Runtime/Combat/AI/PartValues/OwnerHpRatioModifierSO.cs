using UnityEngine;

/// <summary>
/// Scales a part's value with its owner's HP ratio: e.g. the parts of a nearly dead owner are worth less,
/// since killing the body will silence them anyway.
/// </summary>
[CreateAssetMenu(fileName = "PVM_OwnerHpRatio", menuName = "Combat/AI/Part Value Modifiers/Owner HP Ratio")]
public class OwnerHpRatioModifierSO : HpRatioModifierSO
{
    protected override float GetRatio(in PartValueContext context) => context.OwnerHpRatio;
}
