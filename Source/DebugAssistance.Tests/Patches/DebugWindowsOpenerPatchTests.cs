using DebugAssistance.Patches;
using DevTools.Testing;

namespace DebugAssistance.Tests.Patches;

[TestFixture(TestType.MainMenu)]
internal sealed class DebugWindowsOpenerPatchTests
{
    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] Could not patch DebugWindowsOpener\.DrawButtons, ")]
    public static void UnexpectedILIsLoggedAndLeftUnchanged()
    {
        CodeInstruction[] original = [new(System.Reflection.Emit.OpCodes.Ret)];

        var result =
            (IEnumerable<CodeInstruction>)
                AccessTools
                    .Method(typeof(DebugWindowsOpenerPatch), "Transpiler")
                    .Invoke(null, [original])
                    .OrThrow();

        Expect.AreEqual(System.Reflection.Emit.OpCodes.Ret, result.Single().opcode);
        Expect.IsTrue(
            Log.Messages.Any(message =>
                message.text.StartsWith(
                    "[Debug Assistance] Could not patch DebugWindowsOpener.DrawButtons, ",
                    StringComparison.Ordinal
                )
            )
        );
    }
}
