using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.Combat.Abilities.Description
{
    /// <summary>
    /// DescriptionFormatter, two passes. Spec from the class docs: {token} → value from the token source (which may
    /// emit keyword markup), [id] / [id|text] → &lt;link="id"&gt;&lt;color=#RRGGBB&gt;text&lt;/color&gt;&lt;/link&gt;;
    /// {{ and [[ escape; an unknown token shows as {??token}, an unknown keyword as its plain text, and both are
    /// reported to the caller's lists.
    /// </summary>
    public class DescriptionFormatterTests
    {
        // ---------------------------------------------------------------- fakes

        private sealed class FakeTokenSource : IDescriptionTokenSource
        {
            private readonly Dictionary<string, Action<StringBuilder>> _tokens = new();

            public FakeTokenSource With(string token, string value)
            {
                _tokens[token] = sb => sb.Append(value);
                return this;
            }

            public FakeTokenSource With(string token, Action<StringBuilder> writer)
            {
                _tokens[token] = writer;
                return this;
            }

            public IReadOnlyList<string> TokenNames => new List<string>(_tokens.Keys);

            public bool TryAppendToken(string token, IInteractableElement caster, StringBuilder output)
            {
                if (!_tokens.TryGetValue(token, out Action<StringBuilder> writer)) return false;
                writer(output);
                return true;
            }
        }

        private sealed class FakeKeywordLookup : IKeywordLookup
        {
            private readonly Dictionary<string, (string title, Color color)> _keywords = new();

            public FakeKeywordLookup With(string id, string title, Color color)
            {
                _keywords[id] = (title, color);
                return this;
            }

            public bool TryGetKeyword(string id, out string title, out Color color)
            {
                if (_keywords.TryGetValue(id, out var entry))
                {
                    title = entry.title;
                    color = entry.color;
                    return true;
                }
                title = null;
                color = default;
                return false;
            }
        }

        // Pure channel colors so ColorUtility.ToHtmlStringRGB has an exact, hand-derivable output.
        private static readonly Color Red = new Color(1f, 0f, 0f);
        private static readonly Color Blue = new Color(0f, 0f, 1f);

        // ---------------------------------------------------------------- empty input

        [TestCase(null)]
        [TestCase("")]
        public void Format_NullOrEmptyTemplate_ReturnsEmptyString(string template)
        {
            string result = DescriptionFormatter.Format(template, new FakeTokenSource(), null, new FakeKeywordLookup());

            Assert.That(result, Is.EqualTo(string.Empty));
        }

        [TestCase(null)]
        [TestCase("")]
        public void FormatKeywords_NullOrEmptyText_ReturnsEmptyString(string text)
        {
            string result = DescriptionFormatter.FormatKeywords(text, new FakeKeywordLookup());

            Assert.That(result, Is.EqualTo(string.Empty));
        }

        // ---------------------------------------------------------------- token pass

        [Test]
        public void Format_KnownTokens_AreReplacedByTheirValues()
        {
            var tokens = new FakeTokenSource().With("dmg", "12").With("range", "3");

            string result = DescriptionFormatter.Format("Deals {dmg} within {range} cells.", tokens, null, null);

            Assert.That(result, Is.EqualTo("Deals 12 within 3 cells."));
        }

        [Test]
        public void Format_TokenWithSurroundingSpaces_IsTrimmedBeforeLookup()
        {
            var tokens = new FakeTokenSource().With("dmg", "12");

            string result = DescriptionFormatter.Format("Deals { dmg } damage.", tokens, null, null);

            Assert.That(result, Is.EqualTo("Deals 12 damage."));
        }

        [Test]
        public void Format_UnknownToken_IsMarkedInTextAndReported()
        {
            var tokens = new FakeTokenSource().With("dmg", "12");
            var unknownTokens = new List<string>();

            string result = DescriptionFormatter.Format("Deals {dmgg}.", tokens, null, null, unknownTokens);

            Assert.That(result, Is.EqualTo("Deals {??dmgg}."));
            Assert.That(unknownTokens, Is.EqualTo(new[] { "dmgg" }));
        }

        [Test]
        public void Format_NullTokenSource_TreatsEveryTokenAsUnknown()
        {
            var unknownTokens = new List<string>();

            string result = DescriptionFormatter.Format("{a} and {b}", null, null, null, unknownTokens);

            Assert.That(result, Is.EqualTo("{??a} and {??b}"));
            Assert.That(unknownTokens, Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void Format_DoubleOpenBrace_WritesLiteralBrace()
        {
            var tokens = new FakeTokenSource().With("x", "SHOULD-NOT-APPEAR");
            var unknownTokens = new List<string>();

            string result = DescriptionFormatter.Format("a {{x} b", tokens, null, null, unknownTokens);

            Assert.That(result, Is.EqualTo("a {x} b"));
            Assert.That(unknownTokens, Is.Empty);
        }

        [Test]
        public void Format_UnclosedBrace_IsKeptLiterally()
        {
            var unknownTokens = new List<string>();

            string result = DescriptionFormatter.Format("Deals {dmg damage", new FakeTokenSource(), null, null, unknownTokens);

            Assert.That(result, Is.EqualTo("Deals {dmg damage"));
            Assert.That(unknownTokens, Is.Empty);
        }

        // ---------------------------------------------------------------- keyword pass

        [Test]
        public void Format_BareKeyword_BecomesLinkWithTitleAndColor()
        {
            var keywords = new FakeKeywordLookup().With("burn", "Burn", Red);

            string result = DescriptionFormatter.Format("Applies [burn].", null, null, keywords);

            Assert.That(result, Is.EqualTo("Applies <link=\"burn\"><color=#FF0000>Burn</color></link>."));
        }

        [Test]
        public void Format_KeywordWithText_UsesTheTextInsteadOfTitle()
        {
            var keywords = new FakeKeywordLookup().With("burn", "Burn", Blue);

            string result = DescriptionFormatter.Format("[burn|burning] foes", null, null, keywords);

            Assert.That(result, Is.EqualTo("<link=\"burn\"><color=#0000FF>burning</color></link> foes"));
        }

        [Test]
        public void Format_UnknownBareKeyword_WritesIdAsPlainTextAndReports()
        {
            var unknownKeywords = new List<string>();

            string result = DescriptionFormatter.Format("Applies [brun].", null, null, new FakeKeywordLookup(),
                                                        null, unknownKeywords);

            Assert.That(result, Is.EqualTo("Applies brun."));
            Assert.That(unknownKeywords, Is.EqualTo(new[] { "brun" }));
        }

        [Test]
        public void Format_UnknownKeywordWithText_WritesTextAsPlainTextAndReports()
        {
            var unknownKeywords = new List<string>();

            string result = DescriptionFormatter.Format("[brun|burning] foes", null, null, null, null, unknownKeywords);

            Assert.That(result, Is.EqualTo("burning foes"));
            Assert.That(unknownKeywords, Is.EqualTo(new[] { "brun" }));
        }

        [Test]
        public void Format_DoubleOpenBracket_WritesLiteralBracket()
        {
            var keywords = new FakeKeywordLookup().With("burn", "Burn", Red);
            var unknownKeywords = new List<string>();

            string result = DescriptionFormatter.Format("a [[burn] b", null, null, keywords, null, unknownKeywords);

            Assert.That(result, Is.EqualTo("a [burn] b"));
            Assert.That(unknownKeywords, Is.Empty);
        }

        [Test]
        public void Format_UnclosedBracket_IsKeptLiterally()
        {
            string result = DescriptionFormatter.Format("a [burn b", null, null, new FakeKeywordLookup());

            Assert.That(result, Is.EqualTo("a [burn b"));
        }

        // ---------------------------------------------------------------- the two passes together

        [Test]
        public void Format_TokenEmittingDamageMarkup_IsConvertedByKeywordPass()
        {
            var tokens = new FakeTokenSource()
                .With("dmg", sb => DescriptionFormatter.AppendDamage(sb, DamageType.Fire, 5));
            var keywords = new FakeKeywordLookup().With(DamageTypeKeywords.Fire, "Fire", Red);

            string result = DescriptionFormatter.Format("Deals {dmg} damage.", tokens, null, keywords);

            Assert.That(result, Is.EqualTo("Deals <link=\"damage_fire\"><color=#FF0000>5 Fire</color></link> damage."));
        }

        [Test]
        public void FormatKeywords_TextWithBraces_LeavesThemUntouched()
        {
            var keywords = new FakeKeywordLookup().With("burn", "Burn", Red);

            string result = DescriptionFormatter.FormatKeywords("{dmg} {{ [burn]", keywords);

            Assert.That(result, Is.EqualTo("{dmg} {{ <link=\"burn\"><color=#FF0000>Burn</color></link>"));
        }

        // ---------------------------------------------------------------- AppendDamage / AppendKeyword

        [Test]
        public void AppendDamage_NoneWithAmount_WritesBareAmount()
        {
            var sb = new StringBuilder("x");

            DescriptionFormatter.AppendDamage(sb, DamageType.None, 7);

            Assert.That(sb.ToString(), Is.EqualTo("x7"));
        }

        [Test]
        public void AppendDamage_NoneWithoutAmount_WritesNothing()
        {
            var sb = new StringBuilder("x");

            DescriptionFormatter.AppendDamage(sb, DamageType.None, null);

            Assert.That(sb.ToString(), Is.EqualTo("x"));
        }

        [TestCase(DamageType.Physical, "[damage_physical|4 Physical]")]
        [TestCase(DamageType.Fire, "[damage_fire|4 Fire]")]
        [TestCase(DamageType.Ice, "[damage_ice|4 Ice]")]
        [TestCase(DamageType.Lightning, "[damage_lightning|4 Lightning]")]
        public void AppendDamage_TypedWithAmount_WritesKeywordMarkupWithAmountAndName(DamageType type, string expected)
        {
            var sb = new StringBuilder();

            DescriptionFormatter.AppendDamage(sb, type, 4);

            Assert.That(sb.ToString(), Is.EqualTo(expected));
        }

        [Test]
        public void AppendDamage_TypedWithoutAmount_WritesKeywordMarkupWithNameOnly()
        {
            var sb = new StringBuilder();

            DescriptionFormatter.AppendDamage(sb, DamageType.Ice, null);

            Assert.That(sb.ToString(), Is.EqualTo("[damage_ice|Ice]"));
        }

        [Test]
        public void AppendKeyword_Always_WritesIdPipeTextMarkup()
        {
            var sb = new StringBuilder();

            DescriptionFormatter.AppendKeyword(sb, "burn", "burning");

            Assert.That(sb.ToString(), Is.EqualTo("[burn|burning]"));
        }
    }
}
