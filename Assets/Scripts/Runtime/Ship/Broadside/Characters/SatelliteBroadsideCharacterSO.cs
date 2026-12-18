using UnityEngine;

/// <summary>
/// Base of the characters that aim at enemy parts ("satellites") instead of bodies.
///
/// Score: Primary = value × effectiveness, where the value comes from the subclass (Utility, Danger or a
/// weighted mix, evaluated by <see cref="EnemyPartSO.Evaluate"/> at the start of the wave) and the
/// effectiveness is how much of the part the whole shot takes (<see cref="BroadsideTargetView.Effectiveness"/>,
/// capped at 1). Secondary = effectiveness: on equal worth the shot that does more to its part wins.
/// A part the shot cannot hurt, or hurts below <see cref="MinEffectiveness"/>, is invalid (a fire cannon never
/// picks an ice shield): the picker moves on to the fallback, which may well be a body character.
/// </summary>
public abstract class SatelliteBroadsideCharacterSO : BroadsideCharacterSO
{
    [Tooltip("Below this share of the part's current HP taken by the whole shot (0-1), the part is not worth a shot and the fallback is used")]
    [SerializeField] [Range(0f, 1f)] private float _minEffectiveness = 0.1f;

    /// <summary>Internal setter: test seam, the field is authored in the Inspector.</summary>
    public float MinEffectiveness { get => _minEffectiveness; internal set => _minEffectiveness = value; }

    public override BroadsideTargetKind TargetKind => BroadsideTargetKind.Part;

    public sealed override BroadsideScore Score(in BroadsideTargetView target, in BroadsideScoringContext context)
    {
        float effectiveness = target.Effectiveness(context.Profile);
        if (effectiveness <= 0f || effectiveness < _minEffectiveness) return BroadsideScore.Invalid;
        return BroadsideScore.Valid(GetValue(target) * effectiveness, effectiveness);
    }

    /// <summary>How much this character values the part (before effectiveness). Pure.</summary>
    protected abstract float GetValue(in BroadsideTargetView target);
}
