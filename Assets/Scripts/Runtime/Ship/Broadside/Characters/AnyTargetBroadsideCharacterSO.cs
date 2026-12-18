using UnityEngine;

/// <summary>
/// The terminal fallback: every target is equally valid, so the picker's stable order decides. Ends every
/// chain; it needs no fallback of its own.
/// </summary>
[CreateAssetMenu(fileName = "BC_AnyTarget", menuName = "Ship/Broadside/Characters/Any Target")]
public class AnyTargetBroadsideCharacterSO : BroadsideCharacterSO
{
    protected override bool RequiresFallback => false;

    public override BroadsideScore Score(in BroadsideTargetView target, in BroadsideScoringContext context)
        => BroadsideScore.Valid(0f, 0f);
}
