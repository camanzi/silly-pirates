using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Offensive equipment that aims and fires by itself. It is never fired by the crew directly: once awakened it
/// arms itself in the <see cref="BroadsideRosterSO"/> and fires during the ship's turn together with every other
/// armed equipment (see <see cref="ShipBroadsideController"/>). Its target is picked by its active
/// <see cref="Character"/> when the broadside plan is rebuilt right after it arms, and then frozen.
///
/// Every automatic equipment carries two target selections, one aimed at enemy bodies and one aimed at enemy
/// parts ("satellites"); <see cref="TargetMode"/> says which one is in use. The mode is configured outside
/// combat (Inspector today, a ship-configuration phase later) and stays fixed during a combat:
/// <see cref="SetTargetMode"/> neither re-picks frozen targets nor touches the roster.
/// </summary>
public class AutomaticOffensiveEquipment : OffensiveEquipment, IAutoActivatedEquipment
{
    [Header("Broadside")]
    [Tooltip("Where this equipment arms itself when awakened, to fire during the ship's turn")]
    [SerializeField] private BroadsideRosterSO _broadsideRoster;

    [Header("Target selection")]
    [Tooltip("Which of the two target selections below this equipment aims with")]
    [SerializeField] private BroadsideTargetMode _primaryTargetMode;
    [Tooltip("The criterion used in Enemy mode: it must aim at enemy bodies (and its fallback chain)")]
    [SerializeField, FormerlySerializedAs("_character")] private BroadsideCharacterSO _enemyCharacter;
    [Tooltip("The criterion used in Satellite mode: it aims at enemy parts (and its fallback chain)")]
    [SerializeField] private SatelliteBroadsideCharacterSO _satelliteCharacter;

    /// <summary>Raised by <see cref="SetTargetMode"/> when the mode actually changes.</summary>
    public event Action<BroadsideTargetMode> OnTargetModeChanged;

    /// <summary>
    /// Raised when the target this equipment committed to in the broadside roster changes (frozen, overridden,
    /// reset, or gone with the entry). Read it back with <see cref="TryGetBroadsideTarget"/>.
    /// </summary>
    public event Action OnBroadsideTargetChanged;

    /// <summary>
    /// The target this equipment committed to for the next broadside. False when it is not armed or its target
    /// has not been picked yet.
    /// </summary>
    public bool TryGetBroadsideTarget(out ITargettable target)
    {
        target = null;
        if (_broadsideRoster == null || !_broadsideRoster.TryGetChoice(this, out BroadsideTargetChoice choice)) return false;
        if (!choice.HasChoice) return false;

        target = choice.Target;
        return target != null;
    }

    public BroadsideTargetMode TargetMode => _primaryTargetMode;

    /// <summary>Internal setter: test seam, the field is authored in the Inspector.</summary>
    public BroadsideCharacterSO EnemyCharacter { get => _enemyCharacter; internal set => _enemyCharacter = value; }

    /// <summary>Internal setter: test seam, the field is authored in the Inspector.</summary>
    public SatelliteBroadsideCharacterSO SatelliteCharacter { get => _satelliteCharacter; internal set => _satelliteCharacter = value; }

    /// <summary>The criterion the broadside aims this equipment with: the character of the active mode.</summary>
    public BroadsideCharacterSO Character => CharacterFor(_primaryTargetMode);

    /// <summary>The ability the broadside fires: the equipment's default one.</summary>
    public AbilityBase BroadsideAbility => AbilityController != null ? AbilityController.DefaultAbility : null;

    /// <summary>
    /// Switches the target selection in use. Meant to be called outside combat only (ship configuration): it does
    /// not re-pick a target already frozen in the roster, the new mode applies from the next pick.
    /// No-op when the mode is the same.
    /// </summary>
    public void SetTargetMode(BroadsideTargetMode mode)
    {
        if (mode == _primaryTargetMode) return;

        _primaryTargetMode = mode;
        OnTargetModeChanged?.Invoke(mode);
    }

    public BroadsideCharacterSO CharacterFor(BroadsideTargetMode mode) =>
        mode == BroadsideTargetMode.Satellite ? _satelliteCharacter : _enemyCharacter;

    // The state machine is resolved in ShipEquipment.Awake, which always runs before this OnEnable.
    protected override void OnEnable()
    {
        base.OnEnable();
        if (StateMachine != null) StateMachine.OnActiveChanged += HandleActiveChanged;
        if (_broadsideRoster != null) _broadsideRoster.OnChoiceChanged += HandleChoiceChanged;

        // Re-enabled while still awake: arm again, the roster lost it in OnDisable.
        if (IsAwake) Arm();
    }

    protected override void OnDisable()
    {
        if (StateMachine != null) StateMachine.OnActiveChanged -= HandleActiveChanged;
        if (_broadsideRoster != null) _broadsideRoster.OnChoiceChanged -= HandleChoiceChanged;
        if (_broadsideRoster != null) _broadsideRoster.Unregister(this);
        base.OnDisable();
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        if (_enemyCharacter != null && _enemyCharacter.TargetKind != BroadsideTargetKind.Body)
            Debug.LogWarning($"[{nameof(AutomaticOffensiveEquipment)}] '{name}': the enemy character '{_enemyCharacter.name}' " +
                             $"aims at {_enemyCharacter.TargetKind}, not at enemy bodies. Use a body character for Enemy mode.", this);

        if (CharacterFor(_primaryTargetMode) == null)
            Debug.LogWarning($"[{nameof(AutomaticOffensiveEquipment)}] '{name}': no character for the active mode " +
                             $"({_primaryTargetMode}): the broadside shoots the first living target in stable order.", this);
    }

    private void HandleActiveChanged(bool isActive)
    {
        if (isActive) Arm();
        else if (_broadsideRoster != null) _broadsideRoster.Unregister(this);
    }

    private void HandleChoiceChanged(AutomaticOffensiveEquipment equipment)
    {
        if (equipment == this) OnBroadsideTargetChanged?.Invoke();
    }

    // No target here: the roster change triggers the plan rebuild, which picks and freezes it.
    private void Arm()
    {
        if (_broadsideRoster != null) _broadsideRoster.Register(this);
    }
}
