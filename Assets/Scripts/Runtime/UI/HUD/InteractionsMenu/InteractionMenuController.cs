using UnityEngine;
using UnityEngine.UIElements;
using PrimeTween;
using System.Collections.Generic;
using System.Linq;

public class InteractionMenuController : WorldSpaceContainer
{
    [Header("Menu settings")]
    [SerializeField] private InteractionSetSO _interactionSet;
    [SerializeField] private float _buttonRadius = 175f;

    [Header("Dependences")]
    [SerializeField] private InteractableGridElement _bindedMenuElement;
    [SerializeField] private TurnStateSO _currentTurnState;
    [SerializeField] private AbilityCostEventChannel _abilityHoverChannel;

    [Header("Combat Intro")]
    [Tooltip("When unassigned the menu behaves exactly as it does today: no regression in scenes without a CombatIntroSequencer.")]
    [SerializeField] private CombatIntroStateSO _introState;
    [Tooltip("Mandatory when _introState is assigned: it is the only signal that reopens the menu when the intro ends.")]
    [SerializeField] private VoidEventChannel _onCombatStarted;

    private Dictionary<InteractionActionSO, InteractionButton> _activeButtons = new();
    private VisualElement _statusContainer;
    private EquipmentStatusElement _statusElement;
    private Tween _statusVisibilityTween;
    private float _appliedStatusScale = -1f;

    // Two local gates ANDed into the base class's element-state slot: the intro and the ship's turn.
    // Kept apart so neither can reopen what the other closed.
    private bool _introAllowed = true;
    private bool _turnAllowed = true;

    protected override void Awake()
    {
        base.Awake();
        _statusContainer = _uiDocument.rootVisualElement.Q<VisualElement>("status-container");
        _statusContainer.pickingMode = PickingMode.Position;

        if (IsIntroGateActive)
        {
            // The "element state" slot is used rather than the "combat state" one: the latter is already
            // driven by the BoolChannelListener on ShowUIEventChannel, which CombatStateManager.Start()
            // raises back to true in the same frame on entering the Idle state — the intro gate would be
            // lost.
            _introAllowed = false;
            _isAllowedByElementState = false;
            ApplyVisibilityImmediate();
        }

        ApplyStatusVisibility(immediate: true);
    }

    private bool IsIntroGateActive
    {
        get
        {
            if (_introState == null || !_introState.IsIntroActive) return false;

            if (_onCombatStarted == null)
            {
                Debug.LogWarning($"{nameof(InteractionMenuController)}: _introState assigned without _onCombatStarted, the menu would stay hidden forever. Gate ignored.", this);
                return false;
            }

            return true;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        if (Container != null)
        {
            Container.style.opacity = 0f;
            Container.style.display = DisplayStyle.None;
        }

        if (_statusContainer != null)
        {
            _statusElement = new EquipmentStatusElement();
            _statusContainer.Add(_statusElement);
            SetupStatusElement();
            ApplyStatusVisibility(immediate: true);
        }

        var awakable = _bindedMenuElement as IAwakable;
        if (awakable != null)
        {
            awakable.OnAwakeningCountersChanged += OnAwakeningStateChanged;
            awakable.OnCooldownChanged += OnCooldownStateChanged;
            awakable.OnAwakeningHoverPreview += OnHoverPreview;
        }

        // Pull-then-subscribe: a menu enabled mid-turn starts from the current turn, not from the next event.
        _turnAllowed = !IsHiddenForTurn(_currentTurnState);
        if (_currentTurnState != null && _currentTurnState.OnAgentActivated != null)
            _currentTurnState.OnAgentActivated.OnEventRaised += HandleAgentActivated;

        if (_onCombatStarted != null)
            _onCombatStarted.OnEventRaised += HandleCombatStarted;

        // Covers both re-activations after the combat start and scenes with no intro sequencer:
        // in either case the permission has to be granted right away.
        if (_introState == null || !_introState.IsIntroActive)
            SetIntroPermission(true);
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        _statusVisibilityTween.Stop();

        if (_statusContainer != null && _statusElement != null)
        {
            _statusContainer.Remove(_statusElement);
            _statusElement = null;
        }

        var awakable = _bindedMenuElement as IAwakable;
        if (awakable != null)
        {
            awakable.OnAwakeningCountersChanged -= OnAwakeningStateChanged;
            awakable.OnCooldownChanged -= OnCooldownStateChanged;
            awakable.OnAwakeningHoverPreview -= OnHoverPreview;
        }

        if (_currentTurnState != null && _currentTurnState.OnAgentActivated != null)
            _currentTurnState.OnAgentActivated.OnEventRaised -= HandleAgentActivated;

        if (_onCombatStarted != null)
            _onCombatStarted.OnEventRaised -= HandleCombatStarted;
    }

    // Standard fade-in (.25s) for when combat actually begins.
    private void HandleCombatStarted() => SetIntroPermission(true);

    private void SetIntroPermission(bool isAllowed)
    {
        _introAllowed = isAllowed;
        ApplyLocalPermissions();
    }

    // Single writer of the element-state slot.
    private void ApplyLocalPermissions()
    {
        SetElementStatePermission(_introAllowed && _turnAllowed);  // radial menu: the base class gate
        ApplyStatusVisibility(immediate: false);                   // status ring: local gate
    }

    // Raised by TurnController right after SetActiveCharacter, so IsShipTurn already reflects the new agent.
    private void HandleAgentActivated(ITurnAgent agent)
    {
        bool allowed = !IsHiddenForTurn(_currentTurnState);
        if (allowed == _turnAllowed) return;

        _turnAllowed = allowed;
        _statusElement?.UpdateAgent(_currentTurnState.ActiveAgent);
        ApplyLocalPermissions();
    }

    /// <summary>
    /// Equipment menus (radial buttons and status ring) are hidden for the whole ship's turn: the broadside
    /// is automatic and its wide shot must not be cluttered by the rings of the firing equipment.
    /// </summary>
    internal static bool IsHiddenForTurn(TurnStateSO turnState) => turnState != null && turnState.IsShipTurn;

    /// <summary>
    /// The equipment status ring lives outside the Container managed by
    /// <see cref="WorldSpaceContainer"/>, so none of the base class permissions touch it: without this it
    /// would stay on screen (and hoverable) for the whole intro. It follows the same
    /// _isAllowedByElementState flag as the radial menu, with the same .25s fade.
    /// </summary>
    private void ApplyStatusVisibility(bool immediate)
    {
        if (_statusContainer == null) return;

        bool visible = _isAllowedByElementState;
        _statusVisibilityTween.Stop();

        // Not pickable as soon as it starts hiding, not only once the fade reaches display:None.
        // The element sets its own picking mode, so the parent's alone would not stop the clicks.
        PickingMode picking = visible ? PickingMode.Position : PickingMode.Ignore;
        _statusContainer.pickingMode = picking;
        if (_statusElement != null) _statusElement.pickingMode = picking;

        if (immediate)
        {
            _statusContainer.style.opacity = visible ? 1f : 0f;
            _statusContainer.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            return;
        }

        // The container may be at display:None from an earlier fade-out: it has to be restored before
        // animating, or the tween writes to an element the layout does not render.
        if (visible) _statusContainer.style.display = DisplayStyle.Flex;

        _statusVisibilityTween = Tween.Custom(
            _statusContainer.style.opacity.value, visible ? 1f : 0f,
            duration: .25f, ease: Ease.OutQuad,
            onValueChange: newVal => _statusContainer.style.opacity = new StyleFloat(newVal))
            .OnComplete(() => {
                if (!_isAllowedByElementState)
                    _statusContainer.style.display = DisplayStyle.None;
            });
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();

        if (MainCamera == null || _statusContainer == null || _statusContainer.panel == null) return;
        if (_statusContainer.style.display == DisplayStyle.None) return;

        Vector3 worldPos = transform.position + _positionOffset;
        Vector2 panelPos = RuntimePanelUtils.CameraTransformWorldToPanel(_statusContainer.panel, worldPos, MainCamera);
        _statusContainer.style.left = panelPos.x;
        _statusContainer.style.top = panelPos.y;

        // Computed here rather than reusing the base value: the status ring stays visible while the radial
        // Container is at display:None, when the base class skips its update.
        if (ScalesWithCamera)
            ApplyUniformScale(_statusContainer, ComputeCameraScale(_statusContainer.panel, worldPos, panelPos), ref _appliedStatusScale);
    }

    protected override void ShowUI()
    {
        base.ShowUI();
        Container.style.display = DisplayStyle.Flex;
        BuildMenu();
    }

    public void BuildMenu()
    {
        Container.Clear();
        _activeButtons.Clear();
        float delay = 0f;

        foreach (InteractionActionSO action in _interactionSet.AvailableActions)
        {
            if (!ShouldShowAction(action)) continue;

            if (!_activeButtons.ContainsKey(action))
            {
                CreateInteractionButton(action, delay);
                delay += 0.1f;
            }
        }

        RepositionButtons();
        UpdateEnabledStates();
    }

    protected override void OnCompleteHide()
    {
        base.OnCompleteHide();
        _activeButtons.Clear();
        _abilityHoverChannel?.RaiseEvent(AbilityCostPayload.Empty);
        (_bindedMenuElement as IAwakable)?.OnAwakeningHoverPreview?.Invoke(0);
    }

    protected override void OnCompleteShow()
    {
        base.OnCompleteShow();
    }

    protected override void RefreshUI()
    {
        base.RefreshUI();
        List<InteractionActionSO> available = _interactionSet.AvailableActions;
        float delay = 0f;

        var toRemove = new List<InteractionActionSO>();
        foreach (KeyValuePair<InteractionActionSO, InteractionButton> pair in _activeButtons)
        {
            if (!available.Contains(pair.Key) || !ShouldShowAction(pair.Key))
                toRemove.Add(pair.Key);
        }

        var toAdd = new List<InteractionActionSO>();
        foreach (InteractionActionSO action in available)
        {
            if (ShouldShowAction(action) && !_activeButtons.ContainsKey(action) && !toAdd.Contains(action))
                toAdd.Add(action);
        }

        foreach (InteractionActionSO action in toRemove)
        {
            InteractionButton btn = _activeButtons[action];
            _activeButtons.Remove(action);

            Tween.Custom(1f, 0f, duration: 0.2f, onValueChange: v => {
                btn.style.scale = new StyleScale(new Scale(new Vector3(v, v, 1f)));
            }).OnComplete(() => {
                Container.Remove(btn);
                RepositionButtons();
            });
        }

        foreach (InteractionActionSO action in toAdd)
        {
            CreateInteractionButton(action, delay);
            delay += 0.1f;
        }

        RepositionButtons();
        UpdateEnabledStates();
    }

    private void CreateInteractionButton(InteractionActionSO action, float delay)
    {
        InteractionButton btn = new InteractionButton();
        btn.SetData(action, _bindedMenuElement, _currentTurnState.ActiveAgent, RefreshUI, _abilityHoverChannel);

        btn.style.position = Position.Absolute;
        btn.style.scale = new StyleScale(new Scale(Vector3.zero));
        Container.Add(btn);
        _activeButtons.Add(action, btn);

        Tween.Custom(0f, 1f, duration: 0.3f, startDelay: delay, ease: Ease.OutBack, onValueChange: v => {
            btn.style.scale = new StyleScale(new Scale(new Vector3(v, v, 1f)));
        });
    }

    private void RepositionButtons()
    {
        var buttons = _activeButtons.Values.ToList();
        int count = buttons.Count;
        if (count == 0) return;

        float angleStep = 360f / count;
        for (int i = 0; i < count; i++)
        {
            float rad = (-90f + i * angleStep) * Mathf.Deg2Rad;
            buttons[i].style.left = _buttonRadius * Mathf.Cos(rad);
            buttons[i].style.top = _buttonRadius * Mathf.Sin(rad);
        }
    }

    private void SetupStatusElement()
    {
        if (_statusElement == null || _interactionSet == null) return;
        _statusElement.SetData(
            _interactionSet.MainAction,
            _interactionSet.CooldownIcon,
            _interactionSet.DormantIcon,
            _bindedMenuElement,
            _currentTurnState?.ActiveAgent,
            _bindedMenuElement as IAwakable,
            OnStatusActionExecuted,
            _abilityHoverChannel);
    }

    private void OnStatusActionExecuted()
    {
        _statusElement?.RefreshAwakening();
        if (_isVisible) RefreshUI();
    }

    private void OnAwakeningStateChanged()
    {
        _statusElement?.UpdateAgent(_currentTurnState?.ActiveAgent);
        _statusElement?.RefreshAwakening();
        if (_isVisible) RefreshUI();
    }

    private void OnCooldownStateChanged(int cooldown)
    {
        _statusElement?.UpdateAgent(_currentTurnState?.ActiveAgent);
        _statusElement?.RefreshCooldown(cooldown);
        if (_isVisible) RefreshUI();
    }

    private void OnHoverPreview(int amount)
    {
        _statusElement?.SetHoverPreview(amount);
    }

    private bool ShouldShowAction(InteractionActionSO action)
        => action.CanShow(_bindedMenuElement, _currentTurnState.ActiveAgent);

    private void UpdateEnabledStates()
    {
        foreach (var pair in _activeButtons)
            pair.Value.SetEnabled(pair.Key.CanExecute(_bindedMenuElement, _currentTurnState.ActiveAgent));
    }
}
