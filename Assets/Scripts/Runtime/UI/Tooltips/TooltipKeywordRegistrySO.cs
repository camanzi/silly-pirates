using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every <see cref="TooltipKeywordSO"/> the descriptions may link to, looked up by id. Read-only data: the lookup
/// table is a cache of the list, rebuilt whenever the list may have changed, so no reset between combats.
/// </summary>
[CreateAssetMenu(fileName = "TooltipKeywordRegistry", menuName = "UI/Tooltips/Tooltip Keyword Registry")]
public class TooltipKeywordRegistrySO : ScriptableObject, IKeywordLookup
{
    [SerializeField] private List<TooltipKeywordSO> _keywords = new List<TooltipKeywordSO>();

    private Dictionary<string, TooltipKeywordSO> _byId;

    public IReadOnlyList<TooltipKeywordSO> Keywords => _keywords;

    private void OnEnable() => _byId = null;
    private void OnValidate() => _byId = null;

    public bool TryGet(string id, out TooltipKeywordSO keyword)
    {
        keyword = null;
        if (string.IsNullOrEmpty(id)) return false;
        if (_byId == null) Rebuild();
        return _byId.TryGetValue(id, out keyword);
    }

    public bool TryGetKeyword(string id, out string title, out Color color)
    {
        if (TryGet(id, out TooltipKeywordSO keyword))
        {
            title = keyword.Title;
            color = keyword.TextColor;
            return true;
        }
        title = null;
        color = default;
        return false;
    }

    private void Rebuild()
    {
        _byId = new Dictionary<string, TooltipKeywordSO>(_keywords.Count);
        foreach (TooltipKeywordSO keyword in _keywords)
        {
            if (keyword == null || string.IsNullOrEmpty(keyword.Id)) continue;
            if (!_byId.TryAdd(keyword.Id, keyword))
                Debug.LogWarning($"{name}: keyword id '{keyword.Id}' is used twice; {keyword.name} is ignored.", this);
        }
    }

    /// <summary>Test seam: the list is authored in the Inspector.</summary>
    internal void Configure(IEnumerable<TooltipKeywordSO> keywords)
    {
        _keywords.Clear();
        if (keywords != null) _keywords.AddRange(keywords);
        _byId = null;
    }
}
