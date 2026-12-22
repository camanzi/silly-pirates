using UnityEngine;

/// <summary>Resolves the keyword ids written in descriptions as <c>[keyword_id]</c>.</summary>
public interface IKeywordLookup
{
    /// <param name="title">The text shown when the description writes the bare <c>[keyword_id]</c>.</param>
    /// <param name="color">The color the keyword is highlighted with in the text.</param>
    bool TryGetKeyword(string id, out string title, out Color color);
}
