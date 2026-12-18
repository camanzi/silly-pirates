using UnityEngine;

/// <summary>
/// Finishes off the weakest: the target with the fewest absolute HP at the start of the wave, then the
/// lowest max HP. Valid only where the shot would actually hurt (predicted damage above 0): immune and
/// absorbing targets, and every target for a damageless shot, are left to the fallback.
/// </summary>
[CreateAssetMenu(fileName = "BC_LowestHp", menuName = "Ship/Broadside/Characters/Lowest HP")]
public class LowestHpBroadsideCharacterSO : BroadsideCharacterSO
{
    public override BroadsideScore Score(in BroadsideTargetView target, in BroadsideScoringContext context)
    {
        if (target.PredictDamage(context.Profile) <= 0f) return BroadsideScore.Invalid;
        return BroadsideScore.Valid(-target.CurrentHp, -target.MaxHp);
    }
}
