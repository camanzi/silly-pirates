using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Turns a description template into UI Toolkit rich text, in two passes:
/// <list type="number">
/// <item><c>{token}</c> → the value from an <see cref="IDescriptionTokenSource"/> (which may emit keyword markup).</item>
/// <item><c>[keyword_id]</c> / <c>[keyword_id|text]</c> → <c>&lt;link="keyword_id"&gt;&lt;color=#..&gt;text&lt;/color&gt;&lt;/link&gt;</c>,
/// so hovering the word opens the keyword's own panel.</item>
/// </list>
/// <c>{{</c> and <c>[[</c> write a literal brace or bracket. An unknown token stays visible as <c>{??token}</c>
/// and an unknown keyword as its plain text, so a typo shows up on screen; both are also reported to the caller.
/// The result is meant to be cached: formatting allocates the output string.
/// </summary>
public static class DescriptionFormatter
{
    public const string UnknownTokenMarker = "??";

    // Main thread only (UI): the two passes reuse the same builders.
    private static readonly StringBuilder _tokenPass = new StringBuilder(256);
    private static readonly StringBuilder _keywordPass = new StringBuilder(512);
    private static readonly StringBuilder _scratch = new StringBuilder(64);

    /// <summary>Both passes. Any argument but <paramref name="template"/> may be null.</summary>
    public static string Format(string template, IDescriptionTokenSource tokens, IInteractableElement caster,
                                IKeywordLookup keywords, List<string> unknownTokens = null,
                                List<string> unknownKeywords = null)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;

        _tokenPass.Clear();
        ExpandTokens(template, tokens, caster, _tokenPass, unknownTokens);

        _keywordPass.Clear();
        ExpandKeywords(_tokenPass.ToString(), keywords, _keywordPass, unknownKeywords);
        return _keywordPass.ToString();
    }

    /// <summary>Keyword pass only: for texts with no tokens (e.g. a keyword's own description).</summary>
    public static string FormatKeywords(string text, IKeywordLookup keywords, List<string> unknownKeywords = null)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        _keywordPass.Clear();
        ExpandKeywords(text, keywords, _keywordPass, unknownKeywords);
        return _keywordPass.ToString();
    }

    /// <summary>Pass 1. <c>[[</c> is left untouched for the keyword pass.</summary>
    public static void ExpandTokens(string template, IDescriptionTokenSource tokens, IInteractableElement caster,
                                    StringBuilder output, List<string> unknownTokens)
    {
        int i = 0;
        while (i < template.Length)
        {
            char c = template[i];
            if (c != '{') { output.Append(c); i++; continue; }

            if (i + 1 < template.Length && template[i + 1] == '{') { output.Append('{'); i += 2; continue; }

            int close = template.IndexOf('}', i + 1);
            if (close < 0) { output.Append(template, i, template.Length - i); break; }

            string token = template.Substring(i + 1, close - i - 1).Trim();
            if (tokens == null || !tokens.TryAppendToken(token, caster, output))
            {
                output.Append('{').Append(UnknownTokenMarker).Append(token).Append('}');
                unknownTokens?.Add(token);
            }
            i = close + 1;
        }
    }

    /// <summary>Pass 2.</summary>
    public static void ExpandKeywords(string text, IKeywordLookup keywords, StringBuilder output,
                                      List<string> unknownKeywords)
    {
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c != '[') { output.Append(c); i++; continue; }

            if (i + 1 < text.Length && text[i + 1] == '[') { output.Append('['); i += 2; continue; }

            int close = text.IndexOf(']', i + 1);
            if (close < 0) { output.Append(text, i, text.Length - i); break; }

            int pipe = text.IndexOf('|', i + 1, close - i - 1);
            string id = text.Substring(i + 1, (pipe < 0 ? close : pipe) - i - 1).Trim();
            string label = pipe < 0 ? null : text.Substring(pipe + 1, close - pipe - 1);

            if (keywords != null && keywords.TryGetKeyword(id, out string title, out Color color))
            {
                output.Append("<link=\"").Append(id).Append("\"><color=#")
                      .Append(ColorUtility.ToHtmlStringRGB(color)).Append('>')
                      .Append(label ?? title)
                      .Append("</color></link>");
            }
            else
            {
                output.Append(label ?? id);
                unknownKeywords?.Add(id);
            }
            i = close + 1;
        }
    }

    /// <summary>Helper for token sources: appends <c>[id|text]</c> markup for the keyword pass.</summary>
    public static StringBuilder AppendKeyword(StringBuilder output, string id, string text)
        => output.Append('[').Append(id).Append('|').Append(text).Append(']');

    /// <summary>
    /// Appends <c>[damage_x|amount Type]</c> (or <c>[damage_x|Type]</c> when <paramref name="amount"/> is null),
    /// or the bare amount for <see cref="DamageType.None"/>, which has no keyword.
    /// </summary>
    public static StringBuilder AppendDamage(StringBuilder output, DamageType type, int? amount)
    {
        if (type == DamageType.None)
        {
            if (amount.HasValue) output.Append(amount.Value);
            return output;
        }

        _scratch.Clear();
        if (amount.HasValue) _scratch.Append(amount.Value).Append(' ');
        _scratch.Append(DamageTypeKeywords.DisplayName(type));

        return output.Append('[').Append(DamageTypeKeywords.Id(type)).Append('|').Append(_scratch).Append(']');
    }
}
