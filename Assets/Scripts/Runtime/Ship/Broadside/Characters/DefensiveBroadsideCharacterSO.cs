using UnityEngine;

/// <summary>Aims at the most dangerous enemy part: highest Danger × effectiveness.</summary>
[CreateAssetMenu(fileName = "BC_Defensive", menuName = "Ship/Broadside/Characters/Defensive (part danger)")]
public class DefensiveBroadsideCharacterSO : SatelliteBroadsideCharacterSO
{
    protected override float GetValue(in BroadsideTargetView target) => target.Danger;
}
