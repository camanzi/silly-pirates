using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

/// <summary>
/// The ability card shown at the bottom of the HUD while a ship equipment is hovered: name, description, and two
/// icons (what it targets, when it fires). Highlighted words and the icons open keyword panels, and a keyword
/// panel's own words open further panels, up to <see cref="_maxKeywordDepth"/>.
///
/// Shown only in the Idle combat state of a player turn. Idle is the one state that shows the HUD, so the show-UI
/// channel (true on entering Idle, false on Targeting/Execution) is the Idle signal.
///
/// Mouse rules: the card follows the world hover, but once the pointer moves onto the card or a panel they stay;
/// everything closes <see cref="_closeGraceMs"/> after the pointer has left all of them (the grace lets the
/// pointer cross the gap between the equipment and the card, or between a word and its panel).
///
/// Pinning (Player/PinTooltip, T by default) keeps the card open to read and explore it:
/// <list type="bullet">
/// <item>on a highlighted word or icon: pins the card and every panel up to the one that word opens;</item>
/// <item>elsewhere, nothing pinned yet: pins the card;</item>
/// <item>elsewhere, something pinned: closes everything.</item>
/// </list>
/// Pinned panels ignore the pointer leaving them, and a pinned card ignores the world hover. Panels opened above
/// the deepest pinned one behave as unpinned panels. Leaving Idle or a turn change still closes everything.
/// </summary>
public class EquipmentTooltipController : MonoBehaviour
{
    private const string CardInstanceName = "EquipmentTooltipInstance";
    private const string PinnedClass = "tooltip--pinned";

    [Header("UI")]
    [SerializeField] private UIDocument _hudDocument;
    [Tooltip("KeywordPanel.uxml: one copy is created per depth, up front.")]
    [SerializeField] private VisualTreeAsset _keywordPanelTemplate;

    [Header("Data")]
    [Tooltip("Resolves the [keyword_id] written in descriptions.")]
    [SerializeField] private TooltipKeywordRegistrySO _keywords;
    [Tooltip("Icon and panel of the activation icon for manual equipment.")]
    [SerializeField] private TooltipKeywordSO _manualKeyword;
    [Tooltip("Icon and panel of the activation icon for equipment that fires in the broadside.")]
    [SerializeField] private TooltipKeywordSO _broadsideKeyword;
    [Tooltip("Icon and panel of the target icon for equipment that hits enemies (turn agents).")]
    [SerializeField] private TooltipKeywordSO _enemiesKeyword;
    [Tooltip("Icon and panel of the target icon for equipment that hits enemy parts (satellites).")]
    [SerializeField] private TooltipKeywordSO _satellitesKeyword;
    [Tooltip("Icon and panel of the target icon for non-offensive equipment, which acts on the ship.")]
    [SerializeField] private TooltipKeywordSO _shipKeyword;

    [Header("Channels and state")]
    [SerializeField] private InteractableElementEventChannel _hoverChannel;
    [Tooltip("Raised true when the combat state machine enters Idle, false when it enters Targeting or Execution.")]
    [SerializeField] private BoolEventChannel _showUIChannel;
    [SerializeField] private TurnStateSO _turnState;
    [Tooltip("Raises the pin key (Player/PinTooltip).")]
    [SerializeField] private InputReader _inputReader;
    [Tooltip("Optional: the pin key is ignored while paused.")]
    [SerializeField] private PauseStateSO _pauseState;

    [Header("Behaviour")]
    [Tooltip("How many keyword panels can be stacked on top of the card.")]
    [SerializeField, Range(1, 6)] private int _maxKeywordDepth = 3;
    [Tooltip("Delay before closing what the pointer has left, in milliseconds.")]
    [SerializeField, Min(0)] private int _closeGraceMs = 0;
    [SerializeField, Min(0f)] private float _fadeDuration = 0.12f;
    [Tooltip("Gap between a keyword panel and the word or icon that opened it.")]
    [SerializeField, Min(0f)] private float _panelGap = 6f;

    /// <summary>One panel of the stack: the card at depth 0, keyword panels above it.</summary>
    private sealed class PanelView
    {
        public int Depth;
        public VisualElement Layer;   // full-screen, non-pickable parent the panel is positioned in
        public VisualElement Root;
        public VisualElement Icon;
        public Label Title;
        public Label Description;
        public Rect Anchor;           // panel space, what the panel opened from
        public IVisualElementScheduledItem PlaceItem;
    }

    private struct CardText
    {
        public string Title;
        public string Description;
    }

    private readonly Dictionary<ShipEquipment, CardText> _cardCache = new Dictionary<ShipEquipment, CardText>();
    private readonly Dictionary<TooltipKeywordSO, string> _keywordCache = new Dictionary<TooltipKeywordSO, string>();
    private readonly List<string> _unknownTokens = new List<string>();
    private readonly List<string> _unknownKeywords = new List<string>();

    private VisualElement _layer;
    private PanelView _card;
    private VisualElement _targetingIcon, _activationIcon;
    private PanelView[] _panels;              // index = depth; [0] is the card
    private TooltipStack _stack;
    private IVisualElementScheduledItem _evaluateItem;
    private Tween _fadeTween;

    private ShipEquipment _shownEquipment;
    private ShipEquipment _worldHoveredEquipment;
    private bool _uiAllowed;
    private int _hoveredSourceDepth = -1;     // depth of the word/icon the pointer is on, -1 when none
    private Vector2 _lastPointer = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
    private bool _initialized;

    private bool CanShow => _uiAllowed && _turnState != null && _turnState.IsPlayerTurn;

    private void Awake() => InitUI();

    private void OnEnable()
    {
        if (_hoverChannel != null) _hoverChannel.OnEventRaised += HandleWorldHover;
        if (_showUIChannel != null) _showUIChannel.OnEventRaised += HandleShowUI;
        if (_turnState != null && _turnState.OnAgentActivated != null)
            _turnState.OnAgentActivated.OnEventRaised += HandleAgentActivated;
        if (_inputReader != null) _inputReader.PinTooltipEvent += HandlePinPressed;
    }

    private void OnDisable()
    {
        if (_hoverChannel != null) _hoverChannel.OnEventRaised -= HandleWorldHover;
        if (_showUIChannel != null) _showUIChannel.OnEventRaised -= HandleShowUI;
        if (_turnState != null && _turnState.OnAgentActivated != null)
            _turnState.OnAgentActivated.OnEventRaised -= HandleAgentActivated;
        if (_inputReader != null) _inputReader.PinTooltipEvent -= HandlePinPressed;

        _fadeTween.Stop();
        HideImmediate();
        _cardCache.Clear();
        _keywordCache.Clear();
    }

    // ---------------------------------------------------------------- setup

    private void InitUI()
    {
        if (_initialized) return;
        if (_hudDocument == null || _keywordPanelTemplate == null)
        {
            Debug.LogError($"{nameof(EquipmentTooltipController)}: assign the HUD document and the keyword panel template.", this);
            return;
        }

        VisualElement root = _hudDocument.rootVisualElement;
        _layer = root.Q<VisualElement>(CardInstanceName);
        VisualElement cardRoot = root.Q<VisualElement>("equipment-tooltip");
        if (_layer == null || cardRoot == null)
        {
            Debug.LogError($"{nameof(EquipmentTooltipController)}: the HUD has no {CardInstanceName} with an equipment-tooltip.", this);
            return;
        }
        _layer.pickingMode = PickingMode.Ignore;
        _layer.BringToFront();

        _stack = new TooltipStack(_maxKeywordDepth);
        _panels = new PanelView[_stack.MaxDepth + 1];

        _card = new PanelView
        {
            Depth = 0,
            Layer = _layer,
            Root = cardRoot,
            Title = cardRoot.Q<Label>("equipment-tooltip-title"),
            Description = cardRoot.Q<Label>("equipment-tooltip-description"),
        };
        _panels[0] = _card;
        RegisterPanelCallbacks(_card);

        _targetingIcon = cardRoot.Q<VisualElement>("equipment-tooltip-targeting-icon");
        _activationIcon = cardRoot.Q<VisualElement>("equipment-tooltip-activation-icon");
        _targetingIcon.RegisterCallback<PointerEnterEvent>(OnIconEnter);
        _targetingIcon.RegisterCallback<PointerLeaveEvent>(OnSourceLeave);
        _activationIcon.RegisterCallback<PointerEnterEvent>(OnIconEnter);
        _activationIcon.RegisterCallback<PointerLeaveEvent>(OnSourceLeave);

        for (int depth = 1; depth <= _stack.MaxDepth; depth++)
        {
            TemplateContainer container = _keywordPanelTemplate.Instantiate();
            container.pickingMode = PickingMode.Ignore;
            container.style.position = Position.Absolute;
            container.style.left = 0;
            container.style.top = 0;
            container.style.right = 0;
            container.style.bottom = 0;
            _layer.Add(container);

            VisualElement panelRoot = container.Q<VisualElement>("keyword-panel");
            var view = new PanelView
            {
                Depth = depth,
                Layer = container,
                Root = panelRoot,
                Icon = panelRoot.Q<VisualElement>("keyword-panel-icon"),
                Title = panelRoot.Q<Label>("keyword-panel-title"),
                Description = panelRoot.Q<Label>("keyword-panel-description"),
            };
            view.PlaceItem = panelRoot.schedule.Execute(() => Place(view));
            view.PlaceItem.Pause();
            _panels[depth] = view;
            RegisterPanelCallbacks(view);
        }

        _evaluateItem = _layer.schedule.Execute(Evaluate);
        _evaluateItem.Pause();
        _initialized = true;
    }

    private void RegisterPanelCallbacks(PanelView view)
    {
        view.Root.userData = view;
        view.Root.RegisterCallback<PointerEnterEvent>(OnPanelPointerEnter);
        view.Root.RegisterCallback<PointerMoveEvent>(OnPanelPointerMove);
        view.Root.RegisterCallback<PointerLeaveEvent>(OnPanelPointerLeave);

        // A keyword panel is placed once its size is known: the layout after its content changed.
        if (view.Depth > 0) view.Root.RegisterCallback<GeometryChangedEvent>(OnPanelGeometryChanged);

        view.Description.userData = view;
        view.Description.RegisterCallback<PointerOverLinkTagEvent>(OnLinkOver);
        view.Description.RegisterCallback<PointerOutLinkTagEvent>(OnLinkOut);
    }

    // ---------------------------------------------------------------- game signals

    private void HandleWorldHover(IInteractableElement element)
    {
        _worldHoveredEquipment = element as ShipEquipment;

        // A pinned card belongs to the reader until the pin key closes it.
        if (_initialized && _stack.IsPinned) return;

        if (_worldHoveredEquipment != null && CanShow)
        {
            if (_worldHoveredEquipment != _shownEquipment) Show(_worldHoveredEquipment);
            return;
        }

        // Off the equipment: maybe onto the card. Decide after the grace delay.
        if (_shownEquipment != null) ScheduleEvaluate();
    }

    private void HandleShowUI(bool show)
    {
        _uiAllowed = show;
        if (!show) Hide();
    }

    private void HandleAgentActivated(ITurnAgent _) => Hide();

    private void HandlePinPressed()
    {
        if (!_initialized || _shownEquipment == null) return;
        if (_pauseState != null && _pauseState.IsPaused) return;

        // On a word or icon: pin down to the panel it opened (when it could open one: a cycle or the depth limit
        // leaves nothing new to pin, and the press is then ignored rather than closing what is being read).
        if (_hoveredSourceDepth >= 0)
        {
            if (_stack.Pin(_hoveredSourceDepth + 1)) { _evaluateItem.Pause(); SyncPanels(); }
            return;
        }

        if (!_stack.IsPinned)
        {
            _stack.Pin(0);
            _evaluateItem.Pause();
            SyncPanels();
            return;
        }

        Hide();
    }

    // ---------------------------------------------------------------- card

    private void Show(ShipEquipment equipment)
    {
        if (!_initialized) return;

        AbilityBase ability = equipment.ActiveAbilityController != null
            ? equipment.ActiveAbilityController.DefaultAbility
            : null;
        if (ability == null) { Hide(); return; }

        _shownEquipment = equipment;
        _stack.Clear();
        SyncPanels();
        _hoveredSourceDepth = -1;
        _lastPointer = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        _evaluateItem.Pause();

        CardText text = GetCardText(equipment, ability);
        _card.Title.text = text.Title;
        _card.Description.text = text.Description;

        SetIcon(_activationIcon, EquipmentTooltipUtils.GetActivation(equipment) == EquipmentActivation.Broadside
            ? _broadsideKeyword
            : _manualKeyword);
        SetIcon(_targetingIcon, EquipmentTooltipUtils.GetTargeting(equipment) switch
        {
            EquipmentTargeting.Satellites => _satellitesKeyword,
            EquipmentTargeting.Ship => _shipKeyword,
            _ => _enemiesKeyword
        });

        VisualElement card = _card.Root;
        card.style.display = DisplayStyle.Flex;
        _fadeTween.Stop();
        _fadeTween = Tween.Custom(card, card.resolvedStyle.opacity, 1f, _fadeDuration,
            static (el, v) => el.style.opacity = v, Ease.OutQuad);
    }

    private static void SetIcon(VisualElement icon, TooltipKeywordSO keyword)
    {
        icon.userData = keyword;
        // Without a keyword there is nothing to show nor to explain; without a sprite (not imported yet) the
        // slot stays, empty but hoverable, so the panel can still be tried.
        icon.style.display = keyword != null ? DisplayStyle.Flex : DisplayStyle.None;
        icon.style.backgroundImage = keyword != null && keyword.Icon != null
            ? new StyleBackground(keyword.Icon)
            : new StyleBackground(StyleKeyword.None);
    }

    /// <summary>Fades the card out and closes every panel.</summary>
    private void Hide()
    {
        if (!_initialized || _shownEquipment == null) return;

        _shownEquipment = null;
        _stack.Clear();
        SyncPanels();
        _hoveredSourceDepth = -1;
        _evaluateItem.Pause();

        VisualElement card = _card.Root;
        _fadeTween.Stop();
        _fadeTween = Tween.Custom(card, card.resolvedStyle.opacity, 0f, _fadeDuration,
                static (el, v) => el.style.opacity = v, Ease.OutQuad)
            .OnComplete(card, static el => el.style.display = DisplayStyle.None);
    }

    private void HideImmediate()
    {
        if (!_initialized) return;
        _shownEquipment = null;
        _stack.Clear();
        SyncPanels();
        _evaluateItem.Pause();
        _card.Root.style.opacity = 0f;
        _card.Root.style.display = DisplayStyle.None;
    }

    // ---------------------------------------------------------------- keyword panels

    private void OnIconEnter(PointerEnterEvent evt)
    {
        var icon = (VisualElement)evt.currentTarget;
        _lastPointer = evt.position;
        OpenKeyword(0, icon.userData as TooltipKeywordSO, icon.worldBound);
    }

    private void OnLinkOver(PointerOverLinkTagEvent evt)
    {
        var view = (PanelView)((VisualElement)evt.currentTarget).userData;
        _lastPointer = evt.position;
        if (_keywords == null || !_keywords.TryGet(evt.linkID, out TooltipKeywordSO keyword)) return;

        // The link's own rect is not exposed: open from a small box around the pointer.
        OpenKeyword(view.Depth, keyword, new Rect(evt.position.x - 4f, evt.position.y - 8f, 8f, 16f));
    }

    private void OnLinkOut(PointerOutLinkTagEvent evt) => OnSourceLeave(null);

    private void OnSourceLeave(PointerLeaveEvent evt)
    {
        if (evt != null) _lastPointer = evt.position;
        _hoveredSourceDepth = -1;
        ScheduleEvaluate();
    }

    private void OpenKeyword(int fromDepth, TooltipKeywordSO keyword, Rect anchor)
    {
        if (keyword == null || _shownEquipment == null) return;

        // Recorded even when the open is refused (cycle, depth limit, pinned depth): the pointer is on a keyword,
        // so the pin key must not read it as "nothing under the pointer" and close everything.
        _hoveredSourceDepth = fromDepth;

        int depth = _stack.TryOpen(fromDepth, keyword.Id, out bool changed);
        if (depth < 0) return;

        _evaluateItem.Pause();
        SyncPanels();
        if (!changed) return;

        PanelView view = _panels[depth];
        view.Title.text = keyword.Title;
        view.Description.text = GetKeywordText(keyword);
        view.Icon.style.display = keyword.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (keyword.Icon != null) view.Icon.style.backgroundImage = new StyleBackground(keyword.Icon);

        view.Anchor = anchor;
        view.Root.BringToFront();
        view.Layer.BringToFront();
        view.Root.style.visibility = Visibility.Hidden;   // until placed: its size is known after the next layout
        view.Root.style.display = DisplayStyle.Flex;
        view.PlaceItem.ExecuteLater(0);
    }

    /// <summary>Shows the panels the stack holds, hides the rest, and marks the pinned ones.</summary>
    private void SyncPanels()
    {
        for (int depth = 0; depth < _panels.Length; depth++)
        {
            _panels[depth].Root.EnableInClassList(PinnedClass, depth <= _stack.PinnedDepth);
            if (depth == 0 || depth <= _stack.Count) continue;
            PanelView view = _panels[depth];
            view.PlaceItem.Pause();
            view.Root.style.display = DisplayStyle.None;
            view.Root.style.visibility = Visibility.Hidden;
        }
    }

    /// <summary>Above the anchor, centered on it, clamped inside the screen; below it when there is no room above.</summary>
    private void OnPanelGeometryChanged(GeometryChangedEvent evt)
    {
        var view = (PanelView)((VisualElement)evt.currentTarget).userData;
        if (view.Root.resolvedStyle.display == DisplayStyle.None) return;
        Place(view);
    }

    // Runs on the scheduled tick after opening (covers a panel whose size did not change) and on every
    // geometry change (covers a new size). Placing an already placed panel sets the same values again, which
    // raises no further geometry change.
    private void Place(PanelView view)
    {
        VisualElement layer = view.Layer;
        Rect anchor = view.Anchor;
        float width = view.Root.layout.width;
        float height = view.Root.layout.height;
        if (width <= 0f || height <= 0f) return;   // not laid out yet: the geometry change will call back

        float maxX = Mathf.Max(0f, layer.layout.width - width);
        float maxY = Mathf.Max(0f, layer.layout.height - height);

        Vector2 top = layer.WorldToLocal(new Vector2(anchor.center.x, anchor.yMin));
        Vector2 bottom = layer.WorldToLocal(new Vector2(anchor.center.x, anchor.yMax));

        float x = Mathf.Clamp(top.x - width * 0.5f, 0f, maxX);
        float y = top.y - height - _panelGap;
        if (y < 0f) y = bottom.y + _panelGap;

        view.Root.style.left = x;
        view.Root.style.top = Mathf.Clamp(y, 0f, maxY);
        view.Root.style.visibility = Visibility.Visible;
    }

    // ---------------------------------------------------------------- pointer tracking

    private void OnPanelPointerEnter(PointerEnterEvent evt) => _lastPointer = evt.position;

    private void OnPanelPointerMove(PointerMoveEvent evt) => _lastPointer = evt.position;

    private void OnPanelPointerLeave(PointerLeaveEvent evt)
    {
        _lastPointer = evt.position;
        ScheduleEvaluate();
    }

    private void ScheduleEvaluate()
    {
        if (_initialized) _evaluateItem.ExecuteLater(_closeGraceMs);
    }

    /// <summary>
    /// Keeps the deepest panel the pointer is on (or the one its hovered word/icon opened) and everything below
    /// it; closes the rest. With the pointer on none of them, the card stays only while its equipment is hovered.
    /// </summary>
    private void Evaluate()
    {
        _evaluateItem.Pause();
        if (_shownEquipment == null) return;

        int alive = -1;
        for (int depth = 0; depth <= _stack.Count; depth++)
            if (_panels[depth].Root.worldBound.Contains(_lastPointer)) alive = depth;
        if (_hoveredSourceDepth >= 0) alive = Mathf.Max(alive, Mathf.Min(_hoveredSourceDepth + 1, _stack.Count));
        alive = Mathf.Max(alive, _stack.PinnedDepth);

        if (alive < 0)
        {
            if (_worldHoveredEquipment == _shownEquipment && CanShow) { _stack.Clear(); SyncPanels(); }
            else Hide();
            return;
        }

        _stack.CloseAbove(alive);
        SyncPanels();
    }

    // ---------------------------------------------------------------- text

    // Levels never change during a combat, so an equipment's text is formatted once.
    private CardText GetCardText(ShipEquipment equipment, AbilityBase ability)
    {
        if (_cardCache.TryGetValue(equipment, out CardText cached)) return cached;

        _unknownTokens.Clear();
        _unknownKeywords.Clear();
        var text = new CardText
        {
            Title = ability.DisplayName,
            Description = DescriptionFormatter.Format(ability.Description, ability as IDescriptionTokenSource,
                equipment, _keywords, _unknownTokens, _unknownKeywords),
        };
        ReportUnknown(ability, _unknownTokens, _unknownKeywords);
        _cardCache[equipment] = text;
        return text;
    }

    private string GetKeywordText(TooltipKeywordSO keyword)
    {
        if (_keywordCache.TryGetValue(keyword, out string cached)) return cached;

        _unknownKeywords.Clear();
        string text = DescriptionFormatter.FormatKeywords(keyword.Description, _keywords, _unknownKeywords);
        ReportUnknown(keyword, null, _unknownKeywords);
        _keywordCache[keyword] = text;
        return text;
    }

    private static void ReportUnknown(Object owner, List<string> tokens, List<string> keywords)
    {
        if (tokens != null && tokens.Count > 0)
            Debug.LogWarning($"{owner.name}: unknown description token(s) {{{string.Join("}, {", tokens)}}}.", owner);
        if (keywords != null && keywords.Count > 0)
            Debug.LogWarning($"{owner.name}: unknown keyword(s) [{string.Join("], [", keywords)}]: add them to the registry.", owner);
    }
}
