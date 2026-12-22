using UnityEngine;

/// <summary>
/// The "snoring" of a dormant equipment: a local particle system (rising cubes standing in for Z letters) that
/// emits while the equipment is neither awake nor cooling down. It stops emitting rather than clearing, so the
/// cubes already in the air finish their fade.
///
/// A local, always-owned effect, not a cue: it never goes through the VfxDirector, so the cue
/// initialization window does not apply. It is also silenced during the ship's turn, the same gate as the
/// equipment menus, to keep the broadside's wide shot clean.
/// </summary>
[DisallowMultipleComponent]
public class EquipmentSleepVFX : MonoBehaviour
{
    [Tooltip("The snoring particle system. Its Play On Awake must be off: this component decides when it plays")]
    [SerializeField] private ParticleSystem _particles;
    [Tooltip("Optional: when assigned, the snoring stops for the whole ship's turn")]
    [SerializeField] private TurnStateSO _turnState;

    private IAwakable _awakable;

    private void Awake()
    {
        _awakable = GetComponentInParent<IAwakable>();

        if (_awakable == null)
            Debug.LogWarning($"[{nameof(EquipmentSleepVFX)}] '{name}': no {nameof(IAwakable)} in the parents, the snoring never plays.", this);
        if (_particles == null)
            Debug.LogWarning($"[{nameof(EquipmentSleepVFX)}] '{name}': no particle system assigned.", this);
    }

    private void OnEnable()
    {
        if (_awakable != null)
        {
            _awakable.OnAwakeningCountersChanged += Apply;
            _awakable.OnCooldownChanged += HandleCooldownChanged;
        }

        if (_turnState != null && _turnState.OnAgentActivated != null)
            _turnState.OnAgentActivated.OnEventRaised += HandleAgentActivated;
    }

    // Pulled in Start rather than OnEnable: the equipment resolves its state machine in its own Awake, which is
    // not guaranteed to have run when a child's OnEnable does.
    private void Start() => Apply();

    private void OnDisable()
    {
        if (_awakable != null)
        {
            _awakable.OnAwakeningCountersChanged -= Apply;
            _awakable.OnCooldownChanged -= HandleCooldownChanged;
        }

        if (_turnState != null && _turnState.OnAgentActivated != null)
            _turnState.OnAgentActivated.OnEventRaised -= HandleAgentActivated;

        if (_particles != null) _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void HandleCooldownChanged(int _) => Apply();

    private void HandleAgentActivated(ITurnAgent _) => Apply();

    private void Apply()
    {
        if (_particles == null) return;

        bool snoring = ShouldSnore(_awakable, _turnState != null && _turnState.IsShipTurn);

        if (snoring && !_particles.isEmitting)
            _particles.Play(true);
        else if (!snoring && _particles.isEmitting)
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    internal static bool ShouldSnore(IAwakable awakable, bool isShipTurn)
        => awakable != null && !awakable.IsAwake && !awakable.IsOnCooldown && !isShipTurn;
}
