using UnityEngine;

/// <summary>Aims at the enemy part whose break gains the player the most: highest Utility × effectiveness.</summary>
[CreateAssetMenu(fileName = "BC_Tactical", menuName = "Ship/Broadside/Characters/Tactical (part utility)")]
public class TacticalBroadsideCharacterSO : SatelliteBroadsideCharacterSO
{
    protected override float GetValue(in BroadsideTargetView target) => target.Utility;
}
