using UnityEngine;

/// <summary>
/// A word or icon that explains itself in a tooltip panel: a damage type, an activation phase, a target kind.
/// Descriptions refer to it as <c>[id]</c> or <c>[id|text]</c>; its own description may do the same, which is
/// what opens panels on top of panels. Read-only data: nothing here changes at runtime.
/// </summary>
[CreateAssetMenu(fileName = "KW_Keyword", menuName = "UI/Tooltips/Tooltip Keyword")]
public class TooltipKeywordSO : ScriptableObject
{
    [Tooltip("Unique id written in descriptions, e.g. damage_fire. Lowercase, no spaces, no ] or |.")]
    [SerializeField] private string _id;
    [Tooltip("Panel title, and the text shown when a description writes the bare [id].")]
    [SerializeField] private string _title;
    [Tooltip("Optional: shown in the panel, and used by the equipment card for the activation/target icons.")]
    [SerializeField] private Sprite _icon;
    [Tooltip("Color of the highlighted word in descriptions.")]
    [SerializeField] private Color _textColor = new Color(0.96f, 0.78f, 0.26f);
    [Tooltip("Panel body. May contain [other_id] to open a further panel.")]
    [SerializeField, TextArea(2, 6)] private string _description;

    public string Id => _id;
    public string Title => _title;
    public Sprite Icon => _icon;
    public Color TextColor => _textColor;
    public string Description => _description;

    /// <summary>Test seam: keywords are authored in the Inspector.</summary>
    internal void Configure(string id, string title, Color textColor, string description, Sprite icon = null)
    {
        _id = id;
        _title = title;
        _textColor = textColor;
        _description = description;
        _icon = icon;
    }
}
