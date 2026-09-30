using DebugAssistance.Web;
using DebugAssistance.Web.Dtos;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class JsonSerializationTests
{
    [Test]
    public static void SerializeJsonCamelCasesDtoPropertyNames()
    {
        var json = DebugAssistanceServerExtensions.SerializeJson(new ErrorDto { Error = "boom" });

        Expect.AreEqual("""{"error":"boom"}""", json);
    }

    [Test]
    public static void SerializeJsonLeavesDictionaryKeysUntouched()
    {
        // Translation keys (e.g. "ErrorDetail.DecompileAll") are looked up verbatim by the
        // frontend, so they must round-trip unchanged even though the enclosing DTO's own
        // property name ("Translations") still gets camelCased.
        var json = DebugAssistanceServerExtensions.SerializeJson(
            new TranslationsResponseDto
            {
                Translations = new Dictionary<string, string>
                {
                    ["ErrorDetail.DecompileAll"] = "Decompile all",
                },
            }
        );

        Expect.AreEqual("""{"translations":{"ErrorDetail.DecompileAll":"Decompile all"}}""", json);
    }
}
