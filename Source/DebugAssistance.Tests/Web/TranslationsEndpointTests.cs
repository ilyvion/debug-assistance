using System.Xml.Linq;
using DebugAssistance.Web;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class TranslationsEndpointTests
{
    [Test]
    public static void ExtractKeysStripsTheDebugAssistanceFrontEndPrefix()
    {
        var xml = XDocument.Parse(
            """
            <LanguageData>
                <DebugAssistance.FrontEnd.Common.Unresolved>unresolved</DebugAssistance.FrontEnd.Common.Unresolved>
                <DebugAssistance.FrontEnd.App.FilterPlaceholder>Filter…</DebugAssistance.FrontEnd.App.FilterPlaceholder>
            </LanguageData>
            """
        );

        var keys = TranslationsEndpoint.ExtractKeys(xml);

        Expect.AreEqual(2, keys.Count);
        Expect.IsTrue(keys.Contains("Common.Unresolved"));
        Expect.IsTrue(keys.Contains("App.FilterPlaceholder"));
    }

    [Test]
    public static void ExtractKeysIgnoresElementsOutsideTheDebugAssistanceFrontEndNamespace()
    {
        // Guards against a stray or misspelled key silently ending up in the discovered set, since
        // this file is now the single source of truth for which keys the frontend can request.
        var xml = XDocument.Parse(
            """
            <LanguageData>
                <DebugAssistance.FrontEnd.Common.Unresolved>unresolved</DebugAssistance.FrontEnd.Common.Unresolved>
                <SomeOtherMod.Keyed.Thing>irrelevant</SomeOtherMod.Keyed.Thing>
            </LanguageData>
            """
        );

        var keys = TranslationsEndpoint.ExtractKeys(xml);

        Expect.AreEqual(1, keys.Count);
        Expect.IsTrue(keys.Contains("Common.Unresolved"));
    }

    [Test]
    public static void ExtractKeysReturnsEmptyForAnEmptyLanguageData()
    {
        var xml = XDocument.Parse("<LanguageData></LanguageData>");

        var keys = TranslationsEndpoint.ExtractKeys(xml);

        Expect.IsEmpty(keys);
    }
}
