using UnityEngine;

/// <summary>
/// Aims at the turn agent that will act soonest (lowest rank in the turn queue). Meant for the net: slowing
/// whoever is about to act matters most. Targets that are not turn agents are never valid.
/// </summary>
[CreateAssetMenu(fileName = "BC_NextToAct", menuName = "Ship/Broadside/Characters/Next To Act")]
public class NextToActBroadsideCharacterSO : BroadsideCharacterSO
{
    public override BroadsideScore Score(in BroadsideTargetView target, in BroadsideScoringContext context)
    {
        if (!target.IsTurnAgent) return BroadsideScore.Invalid;
        return BroadsideScore.Valid(-target.TurnRank);
    }
}
