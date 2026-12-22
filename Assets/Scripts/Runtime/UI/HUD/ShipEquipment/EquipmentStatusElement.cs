using UnityEngine;
using UnityEngine.UIElements;
using PrimeTween;
using System;

[UxmlElement]
public partial class EquipmentStatusElement : VisualElement
{
    private static readonly Color WhiteFull = new Color(1f, 1f, 1f, 1f);
    private static readonly Color WhiteEmpty = new Color(1f, 1f, 1f, 0.2f);
    private static readonly Color PreviewColor = new Color(0.267f, 1f, 0f, 0.7f);
    private static readonly Color RedFull  = new Color(1f, 0.2f, 0.2f, 1f);
    private static readonly Color RedEmpty = new Color(1f, 0.2f, 0.2f, 0.2f);

    private const float OuterRingRadius = 55f;
    private const float OuterRingWidth = 8f;
    private const float SegmentGapDeg = 6f;

    // Compact mode: the ring unrolls into a horizontal dashed bar of fixed length.
    private const float BarWidth = 110f;
    private const float BarGap = 6f;
    private const float BarLineWidth = 6f;
    private const float MorphDuration = 0.35f;
    private const int MorphSamples = 12;
    private static readonly Color BackgroundColor = new Color(0f, 0f, 0f, 0.1f);

    private VisualElement _iconElement;
    private VisualElement _radialMaskElement;
    private InteractionActionSO _data;
    private InteractionActionSO _awakeData;
    private Sprite _cooldownIcon;
    private Sprite _dormantIcon;
    private IInteractableElement _bindedElement;
    private ITurnAgent _interactingAgent;
    private IAwakable _awakable;
    private Action _onClickAction;
    private AbilityCostEventChannel _hoverChannel;
    private Tween _hoverTween;

    private int _hoverPreviewSegments;
    private int _prevCooldown;
    private int _initialCooldown;
    private bool _canExecute;

    // 0 = ring (Full), 1 = bar (Compact). Read by the controller to slide the anchor under the equipment.
    private float _morph;
    private Tween _morphTween;
    private float _iconBaseOpacity = 1f;

    public float Morph => _morph;
    public bool IsCompact { get; private set; }

    public EquipmentStatusElement()
    {
        AddToClassList("equipment-status");
        pickingMode = PickingMode.Position;

        _iconElement = new VisualElement();
        _iconElement.AddToClassList("equipment-status__icon");
        _iconElement.pickingMode = PickingMode.Ignore;
        Add(_iconElement);

        _radialMaskElement = new VisualElement();
        _radialMaskElement.AddToClassList("equipment-status__mask");
        _radialMaskElement.pickingMode = PickingMode.Ignore;
        _radialMaskElement.generateVisualContent += OnGenerateRadialMask;
        Add(_radialMaskElement);

        generateVisualContent += OnGenerateVisualContent;

        RegisterCallback<PointerEnterEvent>(OnPointerEnter);
        RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
        RegisterCallback<PointerDownEvent>(OnPointerClick);
    }

    public void SetData(InteractionActionSO mainAction, Sprite cooldownIcon, Sprite dormantIcon,
                        IInteractableElement bindedElement, ITurnAgent agent,
                        IAwakable awakable, Action onClickAction,
                        AbilityCostEventChannel hoverChannel = null,
                        InteractionActionSO awakeAction = null)
    {
        _data = mainAction;
        _awakeData = awakeAction;
        _cooldownIcon = cooldownIcon;
        _dormantIcon = dormantIcon;
        _bindedElement = bindedElement;
        _interactingAgent = agent;
        _awakable = awakable;
        _onClickAction = onClickAction;
        _hoverChannel = hoverChannel;
        _prevCooldown = _awakable?.Cooldown ?? 0;
        _initialCooldown = _prevCooldown;

        RefreshAwakening();
    }

    /// <summary>The action the ring stands for right now: the awake one, when set, once the equipment is awake.</summary>
    private InteractionActionSO CurrentAction
        => _awakeData != null && _awakable != null && _awakable.IsAwake ? _awakeData : _data;

    public void RefreshCooldown(int cooldown)
    {
        if (_awakable == null) { MarkDirtyRepaint(); _radialMaskElement?.MarkDirtyRepaint(); return; }

        if (_prevCooldown == 0 && cooldown > 0)
            _initialCooldown = cooldown;
        _prevCooldown = cooldown;

        if (_cooldownIcon != null)
            _iconElement.style.backgroundImage = new StyleBackground(_cooldownIcon);

        _canExecute = false;
        _iconBaseOpacity = 0.4f;
        ApplyIconVisibility();
        _radialMaskElement.MarkDirtyRepaint();
        MarkDirtyRepaint();
    }

    public void RefreshAwakening()
    {
        if (_awakable == null) { MarkDirtyRepaint(); _radialMaskElement?.MarkDirtyRepaint(); return; }

        _prevCooldown = 0;

        InteractionActionSO action = CurrentAction;
        tooltip = action?.ActionName ?? string.Empty;

        // Not awake yet: the dormant icon, when the set provides one. Awake: the current action's icon, which may
        // depend on the equipment (e.g. the target an automatic equipment is aiming at).
        Sprite icon = !_awakable.IsAwake && _dormantIcon != null ? _dormantIcon : action?.GetIcon(_bindedElement, _interactingAgent);
        if (icon != null)
            _iconElement.style.backgroundImage = new StyleBackground(icon);

        _canExecute = action != null && action.CanExecute(_bindedElement, _interactingAgent);
        // Always fully clear while gathering awakening points, even with 0 AP or out of range: the icon is
        // information (what the equipment does, who it aims at), not only a button. Only the cooldown dims it.
        _iconBaseOpacity = 1f;
        ApplyIconVisibility();
        _radialMaskElement.MarkDirtyRepaint();
        MarkDirtyRepaint();
    }

    public void UpdateAgent(ITurnAgent agent) => _interactingAgent = agent;

    /// <summary>
    /// Compact: the ring unrolls into a dashed bar, the icon and the cooldown mask fade and shrink away, and the
    /// element stops acting as a button (it stays hoverable, so the menu can ask for the Full view back).
    /// Full: the reverse. <paramref name="immediate"/> snaps with no animation (e.g. while hidden).
    /// </summary>
    public void SetCompact(bool compact, bool immediate)
    {
        if (compact == IsCompact && !immediate) return;

        IsCompact = compact;
        _morphTween.Stop();
        _hoverTween.Stop();  // the icon's scale belongs to the morph from here on

        float target = compact ? 1f : 0f;
        if (immediate)
        {
            ApplyMorph(target);
            return;
        }

        _morphTween = Tween.Custom(this, _morph, target, MorphDuration,
            (self, value) => self.ApplyMorph(value), Ease.OutQuad);
    }

    private void ApplyMorph(float morph)
    {
        _morph = morph;
        ApplyIconVisibility();

        // Scale only here, never in the refreshes: in the Full ring (no morph running) it belongs to the hover tweens.
        float scale = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(1f - _morph * 2f));
        _iconElement.style.scale = new StyleScale(new Scale(new Vector3(scale, scale, 1f)));
        MarkDirtyRepaint();
    }

    // The icon, its mask and the round background live in the first half of the morph: gone by t = 0.5 on the
    // way to the bar, back from t = 0.5 on the way to the ring.
    private void ApplyIconVisibility()
    {
        float visibility = Mathf.Clamp01(1f - _morph * 2f);

        _iconElement.style.opacity = _iconBaseOpacity * visibility;
        _radialMaskElement.style.opacity = visibility;

        Color background = BackgroundColor;
        background.a *= visibility;
        style.backgroundColor = background;
    }

    public void SetHoverPreview(int segments)
    {
        _hoverPreviewSegments = segments;
        MarkDirtyRepaint();
        _radialMaskElement.MarkDirtyRepaint();
    }

    private void GetPrimaryRingState(out int total, out int filled)
    {
        if (_awakable.IsOnCooldown)
        {
            int ic = _initialCooldown > 0 ? _initialCooldown : 1;
            total = ic;
            filled = ic - _awakable.Cooldown;
        }
        else
        {
            total = Mathf.Max(1, _awakable.MaxAwakeningPoints);
            filled = _awakable.CurrentAwakeningPoints;
        }
    }

    private void OnGenerateVisualContent(MeshGenerationContext ctx)
    {
        if (_awakable == null) return;

        var painter = ctx.painter2D;
        float cx = contentRect.width / 2f;
        float cy = contentRect.height / 2f;

        GetPrimaryRingState(out int primarySegments, out int primaryFilled);

        bool isOnCooldown = _awakable.IsOnCooldown;
        int ringFilled   = isOnCooldown ? _awakable.Cooldown : primaryFilled;
        Color fullColor  = isOnCooldown ? RedFull  : WhiteFull;
        Color emptyColor = isOnCooldown ? RedEmpty : WhiteEmpty;

        // No preview in the bar: it is only fed by hovering the Full ring's action.
        int preview = IsCompact ? 0 : _hoverPreviewSegments;

        DrawRing(painter, cx, cy, OuterRingRadius, OuterRingWidth,
                 primarySegments, ringFilled, preview,
                 fullColor, emptyColor, PreviewColor);
    }

    // Only the cooldown is masked: while gathering awakening points the icon stays fully clear, the progress
    // is told by the ring segments alone.
    private void OnGenerateRadialMask(MeshGenerationContext ctx)
    {
        if (_awakable == null || !_awakable.IsOnCooldown) return;

        GetPrimaryRingState(out int total, out int filled);
        int previewFilled = Mathf.Min(filled + _hoverPreviewSegments, total);
        float revealedDeg = total > 0 ? (float)previewFilled / total * 360f : 0f;
        if (revealedDeg >= 360f) return;

        var painter = ctx.painter2D;
        float cx = ctx.visualElement.contentRect.width / 2f;
        float cy = ctx.visualElement.contentRect.height / 2f;
        float radius = Mathf.Min(cx, cy);
        var center = new Vector2(cx, cy);
        painter.fillColor = new Color(0f, 0f, 0f, 0.75f);

        // Mask covers the remaining cooldown arc (top, clockwise) so it clears
        // counter-clockwise, matching how red segments empty in OnGenerateVisualContent.
        float remainingDeg = 360f - revealedDeg;
        if (remainingDeg >= 360f)
        {
            painter.BeginPath();
            painter.Arc(center, radius, 0f, 360f);
            painter.Fill();
            return;
        }
        float unrevealedEnd = -90f + remainingDeg;
        painter.BeginPath();
        painter.MoveTo(center);
        painter.LineTo(new Vector2(cx, cy - radius));
        painter.Arc(center, radius, -90f, unrevealedEnd, ArcDirection.Clockwise);
        painter.ClosePath();
        painter.Fill();
    }

    private void DrawRing(Painter2D painter, float cx, float cy, float radius, float width,
                          int totalSegments, int filled, int preview,
                          Color fullColor, Color emptyColor, Color previewColor)
    {
        if (totalSegments <= 0) return;

        float gapDeg = totalSegments > 1 ? SegmentGapDeg : 0f;
        float segmentDeg = (360f - gapDeg * totalSegments) / totalSegments;
        if (segmentDeg <= 0f) return;

        painter.lineWidth = Mathf.Lerp(width, BarLineWidth, _morph);
        var center = new Vector2(cx, cy);

        for (int i = 0; i < totalSegments; i++)
        {
            if (i < filled)
                painter.strokeColor = fullColor;
            else if (i < filled + preview)
                painter.strokeColor = previewColor;
            else
                painter.strokeColor = emptyColor;

            painter.BeginPath();

            if (_morph <= 0f)
            {
                // The exact ring, as before the morph existed.
                float segStart = -90f + i * (segmentDeg + gapDeg);
                painter.Arc(center, radius, segStart, segStart + segmentDeg);
            }
            else
            {
                painter.MoveTo(SegmentPoint(i, totalSegments, 0f, _morph, center, radius));
                for (int k = 1; k <= MorphSamples; k++)
                    painter.LineTo(SegmentPoint(i, totalSegments, (float)k / MorphSamples, _morph, center, radius));
            }

            painter.Stroke();
        }
    }

    /// <summary>
    /// A point of segment <paramref name="index"/> (of <paramref name="count"/>), at <paramref name="along"/> (0..1)
    /// from its start, between its place on the ring (<paramref name="morph"/> = 0: an arc clockwise from the top)
    /// and its place on the bar (<paramref name="morph"/> = 1: a dash left to right on a horizontal line of fixed
    /// length through <paramref name="center"/>). Same segment order and gaps in both shapes.
    /// </summary>
    internal static Vector2 SegmentPoint(int index, int count, float along, float morph, Vector2 center, float radius)
    {
        float gapDeg = count > 1 ? SegmentGapDeg : 0f;
        float segmentDeg = (360f - gapDeg * count) / count;
        float angle = (-90f + index * (segmentDeg + gapDeg) + segmentDeg * along) * Mathf.Deg2Rad;
        var ringPoint = new Vector2(center.x + radius * Mathf.Cos(angle), center.y + radius * Mathf.Sin(angle));

        float barGap = count > 1 ? BarGap : 0f;
        float dash = (BarWidth - barGap * (count - 1)) / count;
        float x = center.x - BarWidth * 0.5f + index * (dash + barGap) + dash * along;
        var barPoint = new Vector2(x, center.y);

        return Vector2.LerpUnclamped(ringPoint, barPoint, morph);
    }

    private void OnPointerEnter(PointerEnterEvent evt)
    {
        InteractionActionSO action = CurrentAction;
        // Also while morphing (_morph > 0): the icon's scale belongs to the morph until the ring is whole again.
        if (IsCompact || _morph > 0f || !_canExecute || action == null) return;
        _hoverTween.Stop();
        _hoverTween = Tween.Custom(Vector3.one, new Vector3(1.15f, 1.15f, 1f), duration: 0.15f, ease: Ease.OutBack,
            onValueChange: v => _iconElement.style.scale = new StyleScale(new Scale(v)));

        _hoverChannel?.RaiseEvent(action.GetHoverCost(_bindedElement, _interactingAgent));
        int awakePreview = action.GetHoverAwakeningPreview(_bindedElement, _interactingAgent);
        if (awakePreview > 0)
            (_bindedElement as IAwakable)?.OnAwakeningHoverPreview?.Invoke(awakePreview);
    }

    private void OnPointerLeave(PointerLeaveEvent evt)
    {
        _hoverTween.Stop();
        // While morphing the icon's scale belongs to the morph: no hover tween fighting it.
        if (_morph <= 0f)
            _hoverTween = Tween.Custom(_iconElement.resolvedStyle.scale.value, Vector3.one, duration: 0.15f, ease: Ease.OutQuad,
                onValueChange: v => _iconElement.style.scale = new StyleScale(new Scale(v)));

        _hoverChannel?.RaiseEvent(AbilityCostPayload.Empty);
        (_bindedElement as IAwakable)?.OnAwakeningHoverPreview?.Invoke(0);
    }

    private void OnPointerClick(PointerDownEvent evt)
    {
        InteractionActionSO action = CurrentAction;
        if (IsCompact || !_canExecute || action == null) return;
        Tween.Custom(_iconElement.resolvedStyle.scale.value, new Vector3(0.9f, 0.9f, 1f), duration: 0.05f,
            cycleMode: CycleMode.Rewind, cycles: 2,
            onValueChange: v => _iconElement.style.scale = new StyleScale(new Scale(v)));

        bool result = action.ExecuteAction(_bindedElement, _interactingAgent);
        if (result) _onClickAction?.Invoke();
    }
}
