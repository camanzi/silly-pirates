/// <summary>
/// Which of its two target selections an <see cref="AutomaticOffensiveEquipment"/> aims with. Chosen outside
/// combat (Inspector today, by the player in a ship-configuration UI later) and fixed during a combat.
/// </summary>
public enum BroadsideTargetMode
{
    /// <summary>Aims at enemy bodies, through a body <see cref="BroadsideCharacterSO"/>.</summary>
    Enemy = 0,
    /// <summary>Aims at enemy parts ("satellites"), through a <see cref="SatelliteBroadsideCharacterSO"/>.</summary>
    Satellite = 1
}
