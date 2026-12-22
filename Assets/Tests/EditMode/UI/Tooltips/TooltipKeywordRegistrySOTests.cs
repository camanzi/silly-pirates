using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode.UI.Tooltips
{
    /// <summary>
    /// TooltipKeywordRegistrySO: id → keyword lookup over an Inspector-authored list. Spec from the class: null/empty
    /// ids never match, null entries and empty ids are skipped, a duplicate id keeps the first entry and warns, the
    /// cache is invalidated when the list is reconfigured. Fresh instances per test, never the project asset.
    /// </summary>
    public class TooltipKeywordRegistrySOTests : ScriptableObjectFixture
    {
        private TooltipKeywordRegistrySO _registry;

        [SetUp]
        public void SetUp() => _registry = NewSO<TooltipKeywordRegistrySO>();

        private TooltipKeywordSO NewKeyword(string id, string title, Color color)
        {
            TooltipKeywordSO keyword = NewSO<TooltipKeywordSO>();
            keyword.name = "KW_" + title;
            keyword.Configure(id, title, color, "desc of " + title);
            return keyword;
        }

        [Test]
        public void TryGet_RegisteredId_ReturnsThatKeyword()
        {
            TooltipKeywordSO fire = NewKeyword("damage_fire", "Fire", Color.red);
            TooltipKeywordSO ice = NewKeyword("damage_ice", "Ice", Color.blue);
            _registry.Configure(new[] { fire, ice });

            bool found = _registry.TryGet("damage_ice", out TooltipKeywordSO keyword);

            Assert.That(found, Is.True);
            Assert.That(keyword, Is.SameAs(ice));
        }

        [Test]
        public void TryGet_UnregisteredId_ReturnsFalseAndNull()
        {
            _registry.Configure(new[] { NewKeyword("damage_fire", "Fire", Color.red) });

            bool found = _registry.TryGet("damage_ice", out TooltipKeywordSO keyword);

            Assert.That(found, Is.False);
            Assert.That(keyword, Is.Null);
        }

        [TestCase(null)]
        [TestCase("")]
        public void TryGet_NullOrEmptyId_ReturnsFalse(string id)
        {
            _registry.Configure(new[] { NewKeyword("damage_fire", "Fire", Color.red) });

            bool found = _registry.TryGet(id, out TooltipKeywordSO keyword);

            Assert.That(found, Is.False);
            Assert.That(keyword, Is.Null);
        }

        [Test]
        public void TryGet_DuplicateId_FirstEntryWinsAndWarns()
        {
            TooltipKeywordSO first = NewKeyword("burn", "First", Color.red);
            TooltipKeywordSO second = NewKeyword("burn", "Second", Color.blue);
            _registry.Configure(new[] { first, second });
            LogAssert.Expect(LogType.Warning, new Regex("keyword id 'burn' is used twice; KW_Second is ignored"));

            bool found = _registry.TryGet("burn", out TooltipKeywordSO keyword);

            Assert.That(found, Is.True);
            Assert.That(keyword, Is.SameAs(first));
        }

        [Test]
        public void TryGet_ListWithNullAndEmptyIdEntries_SkipsThemSilently()
        {
            TooltipKeywordSO blank = NewKeyword("", "Blank", Color.white);
            TooltipKeywordSO fire = NewKeyword("damage_fire", "Fire", Color.red);
            _registry.Configure(new[] { null, blank, fire });

            bool found = _registry.TryGet("damage_fire", out TooltipKeywordSO keyword);

            Assert.That(found, Is.True);
            Assert.That(keyword, Is.SameAs(fire));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TryGet_AfterReconfigure_SeesTheNewList()
        {
            _registry.Configure(new[] { NewKeyword("damage_fire", "Fire", Color.red) });
            _registry.TryGet("damage_fire", out _); // builds the cache
            TooltipKeywordSO ice = NewKeyword("damage_ice", "Ice", Color.blue);

            _registry.Configure(new[] { ice });

            Assert.That(_registry.TryGet("damage_ice", out TooltipKeywordSO keyword), Is.True);
            Assert.That(keyword, Is.SameAs(ice));
            Assert.That(_registry.TryGet("damage_fire", out _), Is.False);
        }

        [Test]
        public void TryGetKeyword_RegisteredId_ReturnsTitleAndColor()
        {
            var color = new Color(0.2f, 0.4f, 0.6f);
            _registry.Configure(new[] { NewKeyword("damage_fire", "Fire", color) });

            bool found = _registry.TryGetKeyword("damage_fire", out string title, out Color result);

            Assert.That(found, Is.True);
            Assert.That(title, Is.EqualTo("Fire"));
            Assert.That(result, Is.EqualTo(color));
        }

        [Test]
        public void TryGetKeyword_UnregisteredId_ReturnsFalseWithNullTitleAndDefaultColor()
        {
            _registry.Configure(new[] { NewKeyword("damage_fire", "Fire", Color.red) });

            bool found = _registry.TryGetKeyword("damage_ice", out string title, out Color color);

            Assert.That(found, Is.False);
            Assert.That(title, Is.Null);
            Assert.That(color, Is.EqualTo(default(Color)));
        }
    }
}
