using UnityEngine;

/// <summary>
/// Aims at the target weakest to this shot's element: valid only where the predicted damage beats the raw
/// damage (multiplier above 1). Highest multiplier first, then the lowest HP. Resisted, immune and absorbing
/// targets are never valid here, so they are left to the fallback.
/// </summary>
[CreateAssetMenu(fileName = "BC_ElementalWeakness", menuName = "Ship/Broadside/Characters/Elemental Weakness")]
public class ElementalWeaknessBroadsideCharacterSO : BroadsideCharacterSO
{
    // Float noise from the rule chain must not turn a neutral hit into a "weakness".
    private const float Epsilon = 1e-4f;

    public override BroadsideScore Score(in BroadsideTargetView target, in BroadsideScoringContext context)
    {
        float multiplier = target.PredictMultiplier(context.Profile);
        if (multiplier <= 1f + Epsilon) return BroadsideScore.Invalid;
        return BroadsideScore.Valid(multiplier, -target.CurrentHp);
    }
}
