using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(EquipmentStateMachine))]
public abstract class ShipEquipment : InteractableGridElement, IAwakable, IEquipmentCooldownSource, ITargettable, IAbilityHolder, IMuzzleOwner
{
    [Header("Level")]
    [Tooltip("What this equipment is and its levels. The level's ability, awakening points, cooldown and " +
             "visual are applied once, when the equipment loads. Required: without it the equipment logs an error " +
             "and runs on safe defaults (authored ability, 1 awakening point, no cooldown).")]
    [SerializeField] private EquipmentDefinitionSO _definition;
    [Tooltip("The level this equipment has (1-based). Read once when it loads: levels never change during a combat.")]
    [SerializeField, Min(1)] private int _startingLevel = 1;
    [Tooltip("Where the level's visual prefab is instantiated (everything under it is replaced). " +
             "When empty, offensive equipment uses its aim pivot. Never the equipment's root.")]
    [SerializeField] private Transform _visualRoot;

    [Header("Ship Turn")]
    [Tooltip("Where the equipment registers while awake. Only used when the equipment is an IShipTurnParticipant")]
    [SerializeField] private ShipTurnRosterSO _shipTurnRoster;

    [Header("Feedback Events")]
    [SerializeField] private UnityEvent _onCommandExecuted;
    public UnityEvent OnCommandExecuted => _onCommandExecuted;

    // The origin of projectiles and muzzle VFX. Not serialized: it comes from the MuzzleAnchor of the level's
    // visual prefab, or failing that from any MuzzleAnchor among the children; with none, the root is used.
    private Transform _muzzleAnchor;
    public Transform Muzzle => _muzzleAnchor;

    public EquipmentDefinitionSO Definition => _definition;
    public int StartingLevel => _startingLevel;

    /// <summary>
    /// Awakening threshold used when no level is available (missing or empty definition). Never 0: with a
    /// threshold of 0 <see cref="AddAwakeningPoints"/> would awaken the equipment on any call, even adding 0.
    /// </summary>
    public const int FallbackAwakeningPoints = 1;

    /// <summary>The level applied when the equipment loaded (1-based), or 0 when it has no usable definition.</summary>
    public int Level => _levelApplied ? _currentLevel : 0;

    public int CooldownTurns => TryGetActiveLevel(out EquipmentLevel level) ? Mathf.Max(0, level.Cooldown) : 0;

    /// <summary>The level's awakening points, never below 1 (a misconfigured level is reported by validation).</summary>
    public int MaxAwakeningPoints => TryGetActiveLevel(out EquipmentLevel level)
        ? Mathf.Max(FallbackAwakeningPoints, level.AwakeningPoints)
        : FallbackAwakeningPoints;
    public int CurrentAwakeningPoints => _awakeningPoints;
    public bool IsAwake => _stateMachine?.IsActive ?? false;
    public bool IsOnCooldown => _stateMachine?.IsOnCooldown ?? false;
    public int Cooldown
    {
        get => _cooldown;
        set
        {
            _cooldown = value;
            if (_cooldown > 0)
            {
                OnCooldownChanged?.Invoke(_cooldown);
                _stateMachine.TransitionTo(new CooldownState(_stateMachine, this));
            } else
            {
                OnAwakeningCountersChanged?.Invoke();
            }
        }
    }
    public Action OnAwakeningCountersChanged { get; set; }
    public Action<int> OnCooldownChanged { get; set; }
    public Action<int> OnAwakeningHoverPreview { get; set; }

    public PassiveAbilityController PassiveAbilityController => _passiveAbilityController;

    private int _awakeningPoints = 0;
    private int _cooldown = 0;
    private EquipmentStateMachine _stateMachine;
    private PassiveAbilityController _passiveAbilityController;
    private AbilityController _abilityController;

    // The level applied by ApplyLevel: a copy of the definition's entry, so nothing is looked up afterwards.
    private bool _levelApplied;
    private int _currentLevel;
    private EquipmentLevel _activeLevel;

    public AbilityController ActiveAbilityController => _abilityController;

    /// <summary>Resolved in Awake, so it is already available to subclasses in OnEnable.</summary>
    protected EquipmentStateMachine StateMachine => _stateMachine;

    /// <summary>The ability class this equipment reads, when it needs a specific one. Used by validation only.</summary>
    protected virtual Type RequiredAbilityType => null;

    /// <summary>The visual root used when <c>_visualRoot</c> is empty. Null: no visual swap.</summary>
    protected virtual Transform DefaultVisualRoot => null;

    /// <summary>Where the level's visual prefab goes: <c>_visualRoot</c>, else <see cref="DefaultVisualRoot"/>. May be null.</summary>
    internal Transform VisualRoot => _visualRoot != null ? _visualRoot : DefaultVisualRoot;

    /// <summary>
    /// Editor seam: what the starting level swaps in when the equipment loads (its visual prefab, or a
    /// placeholder) and the root it goes under. Pure read of the configuration (no lifecycle needed), so the
    /// edit-mode preview shows exactly what <see cref="ApplyLevel"/> will instantiate.
    /// <paramref name="visualPrefab"/> is set only for <see cref="EquipmentVisualOutcome.Visual"/>;
    /// <paramref name="visualRoot"/> only when something is swapped in (the prefab or a placeholder).
    /// <paramref name="resolvedLevel"/> is the clamped level (0 without levels or definition).
    /// Without a definition the outcome is <see cref="EquipmentVisualOutcome.NoLevels"/>.
    /// </summary>
    internal EquipmentVisualOutcome GetPreviewVisual(out GameObject visualPrefab, out Transform visualRoot,
                                                     out int resolvedLevel)
    {
        EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(
            _definition != null ? _definition.Levels : null, _startingLevel, VisualRoot, transform,
            out visualPrefab, out resolvedLevel);

        visualRoot = outcome == EquipmentVisualOutcome.Visual || outcome.IsPlaceholder() ? VisualRoot : null;
        return outcome;
    }

    /// <summary>The console text for a placeholder outcome of the starting level (null when it is not one).</summary>
    internal string DescribePreviewPlaceholder(EquipmentVisualOutcome outcome, int resolvedLevel)
        => _definition == null
            ? null
            : EquipmentLevelUtils.DescribePlaceholder(outcome, _startingLevel, resolvedLevel, _definition.MaxLevel,
                                                      _definition.name);

    protected override void Awake()
    {
        base.Awake();
        // Resolved once and not on every shot; ApplyLevel replaces it with the level visual's own marker.
        MuzzleAnchor marker = GetComponentInChildren<MuzzleAnchor>(true);
        _muzzleAnchor = marker != null ? marker.transform : null;
        _stateMachine = GetComponent<EquipmentStateMachine>();
        _passiveAbilityController = GetComponent<PassiveAbilityController>();
        _abilityController = GetComponent<AbilityController>();

        // Before OnEnable, which probes the footprint: the level never touches the root's colliders, but the
        // visual it swaps in must already be in place for anything that reads the hierarchy from OnEnable on.
        ApplyLevel(_startingLevel);
    }

    /// <summary>
    /// Applies <paramref name="requestedLevel"/> (clamped to the definition's levels): ability, visual, muzzle,
    /// outline renderers; stats, awakening points and cooldown are read from the applied level from then on.
    /// Called once from <see cref="Awake"/>: levels only change outside combat. Internal as a test seam.
    /// When the requested level does not exist, or has no visual prefab, the visual root gets the
    /// <see cref="MissingVisualPlaceholder"/> (one warning) while gameplay still uses the clamped level.
    /// Without a definition (or with an empty one) one error is logged and the equipment runs on safe defaults:
    /// level 0, the authored ability, no stats, no cooldown, <see cref="FallbackAwakeningPoints"/>.
    /// </summary>
    internal void ApplyLevel(int requestedLevel)
    {
        _levelApplied = false;
        _currentLevel = 0;
        _activeLevel = default;

        if (_definition == null)
        {
            Debug.LogError($"[{nameof(ShipEquipment)}] '{name}' has no {nameof(EquipmentDefinitionSO)}: it keeps its " +
                           $"authored ability and runs with no stats, no cooldown and {FallbackAwakeningPoints} " +
                           "awakening point. Assign a definition.", this);
            return;
        }

        if (!_definition.TryGetLevel(requestedLevel, out EquipmentLevel level, out int resolvedLevel))
        {
            Debug.LogError($"[{nameof(ShipEquipment)}] '{name}': definition '{_definition.name}' has no levels: it " +
                           $"keeps its authored ability and runs with no stats, no cooldown and " +
                           $"{FallbackAwakeningPoints} awakening point.", this);
            return;
        }

        Transform visualRoot = VisualRoot;
        EquipmentVisualOutcome visualOutcome = EquipmentLevelUtils.ResolveVisual(
            _definition.Levels, requestedLevel, visualRoot, transform, out GameObject visualPrefab, out _);

        // One warning per problem: a missing level that gets a placeholder is reported by the placeholder's message.
        if (visualOutcome.IsPlaceholder())
            Debug.LogWarning($"[{nameof(ShipEquipment)}] '{name}': " +
                             EquipmentLevelUtils.DescribePlaceholder(visualOutcome, requestedLevel, resolvedLevel,
                                                                     _definition.MaxLevel, _definition.name), this);
        else if (resolvedLevel != requestedLevel)
            Debug.LogWarning($"[{nameof(ShipEquipment)}] '{name}': level {requestedLevel} is out of range for " +
                             $"'{_definition.name}' (1-{_definition.MaxLevel}). Level {resolvedLevel} is used.", this);

        _activeLevel = level;
        _currentLevel = resolvedLevel;
        _levelApplied = true;

        // An empty ability keeps the one authored on the AbilityController (validation reports it).
        if (level.Ability != null)
        {
            if (_abilityController != null) _abilityController.SetDefaultAbility(level.Ability);
            else Debug.LogWarning($"[{nameof(ShipEquipment)}] '{name}': level {resolvedLevel} has an ability but " +
                                  $"there is no {nameof(AbilityController)} to assign it to.", this);
        }

        switch (visualOutcome)
        {
            case EquipmentVisualOutcome.Visual:
                SwapVisual(visualRoot, visualPrefab);
                break;
            case EquipmentVisualOutcome.PlaceholderLevelMissing:
            case EquipmentVisualOutcome.PlaceholderNoVisual:
                SwapVisual(visualRoot, null);
                break;
            case EquipmentVisualOutcome.NoVisualRoot when level.VisualPrefab != null:
                Debug.LogWarning($"[{nameof(ShipEquipment)}] '{name}': level {_currentLevel} has a visual prefab but " +
                                 "no visual root (and the root itself is never cleared). The prefab's visual is kept.",
                                 this);
                break;
        }
    }

    /// <summary>
    /// The ability the starting level assigns to the <see cref="AbilityController"/>: the definition's ability at
    /// <c>_startingLevel</c>, clamped like <see cref="ApplyLevel"/> clamps it (same <c>TryGetLevel</c>). False
    /// without a definition, without levels or when that level has no ability: the authored one is then kept.
    /// Pure read of the configuration, so the editor shows and saves exactly what the runtime will use.
    /// </summary>
    public bool TryGetLevelAbility(out AbilityBase ability, out int resolvedLevel)
    {
        ability = null;
        resolvedLevel = 0;
        if (_definition == null || !_definition.TryGetLevel(_startingLevel, out EquipmentLevel level, out resolvedLevel))
            return false;

        ability = level.Ability;
        return ability != null;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
#if UNITY_EDITOR
        SyncAbilityControllerInEditor();
#endif
    }

#if UNITY_EDITOR
    /// <summary>
    /// Keeps the saved <see cref="AbilityController"/> default ability equal to the starting level's, so prefabs and
    /// scenes show what <see cref="ApplyLevel"/> will assign. Edit mode only: at runtime ApplyLevel owns it.
    /// A change to a level's ability inside the definition asset realigns on the next validate (or Inspector draw).
    /// </summary>
    private void SyncAbilityControllerInEditor()
    {
        if (Application.isPlaying || !TryGetLevelAbility(out AbilityBase ability, out _)) return;

        AbilityController controller = GetComponent<AbilityController>();
        if (controller == null || controller.DefaultAbility == ability) return;

        controller.SetDefaultAbility(ability);
        UnityEditor.EditorUtility.SetDirty(controller);
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(controller))
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
    }
#endif

    /// <summary>
    /// The applied level, or — before <see cref="Awake"/> (Inspector, validation) — the one the starting level
    /// resolves to. False when there is no usable definition (the safe defaults apply).
    /// </summary>
    private bool TryGetActiveLevel(out EquipmentLevel level)
    {
        if (_levelApplied)
        {
            level = _activeLevel;
            return true;
        }

        if (_definition != null && _definition.TryGetLevel(_startingLevel, out level, out _)) return true;

        level = default;
        return false;
    }

    /// <summary>
    /// Replaces everything under <paramref name="root"/> (a usable visual root, checked by the caller) with an
    /// instance of <paramref name="visualPrefab"/>, or with the <see cref="MissingVisualPlaceholder"/> when null.
    /// </summary>
    private void SwapVisual(Transform root, GameObject visualPrefab)
    {
        // The muzzle survives only if it does not live inside the visual being discarded.
        bool muzzleDiscarded = _muzzleAnchor != null && _muzzleAnchor != root && _muzzleAnchor.IsChildOf(root);

        for (int i = root.childCount - 1; i >= 0; i--)
            DiscardVisual(root.GetChild(i).gameObject);

        GameObject visual;
        if (visualPrefab != null)
        {
            visual = Instantiate(visualPrefab, root, false);
            visual.name = visualPrefab.name;
        }
        else
        {
            visual = MissingVisualPlaceholder.Create(root);
        }

        MuzzleAnchor anchor = visual.GetComponentInChildren<MuzzleAnchor>(true);
        if (anchor != null)
        {
            _muzzleAnchor = anchor.transform;
        }
        else if (muzzleDiscarded)
        {
            _muzzleAnchor = null;
            // The placeholder never has one and its own warning already names the problem: no second warning.
            if (visualPrefab != null)
                Debug.LogWarning($"[{nameof(ShipEquipment)}] '{name}': visual prefab '{visualPrefab.name}' has no " +
                                 $"{nameof(MuzzleAnchor)}. Projectiles start from the equipment's root.", this);
        }

        // OutlinerHelper may have cached the old renderers already (its OnEnable can run before this Awake).
        if (_outlinerHelper != null) _outlinerHelper.RefreshRenderers();
    }

    private static void DiscardVisual(GameObject visual)
    {
        // Deactivated first: Destroy is deferred to the end of the frame, and GetComponentsInChildren must not
        // pick up the old renderers in the meantime.
        visual.SetActive(false);
        if (Application.isPlaying) Destroy(visual);
        else DestroyImmediate(visual);
    }

    /// <summary>
    /// Every configuration problem of this equipment's levels, for the Inspector to display.
    /// Appends to <paramref name="issues"/> without clearing it.
    /// </summary>
    public void ValidateLevels(List<EquipmentLevelIssue> issues)
    {
        if (_definition == null)
        {
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, 0,
                $"No definition: the equipment keeps its authored ability and runs with no cooldown and " +
                $"{FallbackAwakeningPoints} awakening point. Assign an {nameof(EquipmentDefinitionSO)}."));
            return;
        }

        EquipmentLevelUtils.ValidateLevels(_definition.Levels, RequiredAbilityType, issues);
        EquipmentLevelUtils.ValidateStartingLevel(_startingLevel, _definition.MaxLevel, issues);

        // Every level must carry a visual (reported per level above), so a missing visual root always means the
        // levels' looks are never shown.
        Transform root = VisualRoot;
        if (_definition.MaxLevel > 0 && (root == null || root == transform))
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, 0,
                "No visual root (or it is the equipment's root, which is never cleared): the levels' visual " +
                "prefabs are ignored. Assign a visual root."));
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (this is not IShipTurnParticipant participant) return;

        if (_stateMachine != null) _stateMachine.OnActiveChanged += HandleShipTurnActiveChanged;
        // Re-enabled while still awake: register again, the roster lost it in OnDisable.
        if (IsAwake && _shipTurnRoster != null) _shipTurnRoster.Register(participant);
    }

    protected override void OnDisable()
    {
        if (this is IShipTurnParticipant participant)
        {
            if (_stateMachine != null) _stateMachine.OnActiveChanged -= HandleShipTurnActiveChanged;
            if (_shipTurnRoster != null) _shipTurnRoster.Unregister(participant);
        }
        base.OnDisable();
    }

    // Awake → in the roster; any way out of the active state (cooldown, an undone awakening) → out of it.
    private void HandleShipTurnActiveChanged(bool isActive)
    {
        if (_shipTurnRoster == null) return;
        var participant = (IShipTurnParticipant)this;
        if (isActive) _shipTurnRoster.Register(participant);
        else _shipTurnRoster.Unregister(participant);
    }

    /// <summary>
    /// Adds points up to <see cref="MaxAwakeningPoints"/>: anything beyond the threshold is discarded, there
    /// is no overcap. Reaching the threshold awakens the equipment.
    /// </summary>
    public void AddAwakeningPoints(int count)
    {
        int threshold = MaxAwakeningPoints;
        int newPoints = Mathf.Min(_awakeningPoints + count, threshold);
        if (newPoints >= threshold && !IsAwake)
            _stateMachine.TransitionTo(new ActiveState(_stateMachine, this));
        SetAwakeningPoints(newPoints);
    }

    public void RemoveAwakeningPoints(int count)
    {
        int newPoints = Mathf.Max(0, _awakeningPoints - count);
        if (newPoints < MaxAwakeningPoints && IsAwake)
            _stateMachine.TransitionTo(new AwakableState(_stateMachine, this));
        SetAwakeningPoints(newPoints);
    }

    public void ConsumeAllAwakeningPoints() => SetAwakeningPoints(0);

    private void SetAwakeningPoints(int value)
    {
        _awakeningPoints = value;
        OnAwakeningCountersChanged?.Invoke();
    }

    public void OnTurnChange(ITurnAgent agent)
    {
        // Cooldowns tick once per crew turn: neither enemies nor the ship advance them.
        if (!TurnAgentRoles.IsCrewMember(agent)) return;
        _stateMachine.OnTurnChange();
    }
}
