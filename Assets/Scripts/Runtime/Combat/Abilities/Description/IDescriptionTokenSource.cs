using System.Collections.Generic;
using System.Text;

/// <summary>
/// An ability that can fill the <c>{token}</c> placeholders of its description with its own numbers, so a
/// description never repeats a value by hand and never goes stale when the value is rebalanced.
/// </summary>
public interface IDescriptionTokenSource
{
    /// <summary>The tokens <see cref="TryAppendToken"/> understands, for validation and authoring help.</summary>
    IReadOnlyList<string> TokenNames { get; }

    /// <summary>
    /// Appends the value of <paramref name="token"/> to <paramref name="output"/>. The value may itself contain
    /// keyword markup (<c>[keyword_id|text]</c>), e.g. a damage type that opens its own panel.
    /// </summary>
    /// <param name="caster">The element that owns the ability: some values depend on it (e.g. the damage element).
    /// May be null when no caster is known (e.g. an asset preview).</param>
    /// <returns>False when the token is unknown; nothing is appended then.</returns>
    bool TryAppendToken(string token, IInteractableElement caster, StringBuilder output);
}
