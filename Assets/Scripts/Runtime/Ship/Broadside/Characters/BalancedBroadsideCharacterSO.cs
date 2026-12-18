using UnityEngine;

/// <summary>
/// Aims at the enemy part with the best mix of worth and threat: highest
/// (UtilityWeight × Utility + DangerWeight × Danger) × effectiveness.
/// </summary>
[CreateAssetMenu(fileName = "BC_Balanced", menuName = "Ship/Broadside/Characters/Balanced (part utility + danger)")]
public class BalancedBroadsideCharacterSO : SatelliteBroadsideCharacterSO
{
    [Tooltip("Weight of the part's Utility")]
    [SerializeField] private float _utilityWeight = 1f;

    [Tooltip("Weight of the part's Danger")]
    [SerializeField] private float _dangerWeight = 1f;

    public float UtilityWeight { get => _utilityWeight; internal set => _utilityWeight = value; }
    public float DangerWeight { get => _dangerWeight; internal set => _dangerWeight = value; }

    protected override float GetValue(in BroadsideTargetView target)
        => _utilityWeight * target.Utility + _dangerWeight * target.Danger;
}
