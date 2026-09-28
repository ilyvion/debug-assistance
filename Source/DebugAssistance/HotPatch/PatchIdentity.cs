namespace DebugAssistance.HotPatch;

// Identifies "the same patch" across generations of a hot-patch assembly. Metadata tokens and
// MethodBase instances differ between generations, so each method is keyed by its declaring
// type's full name, its name, and its parameter signature instead.
internal readonly record struct PatchIdentity(
    string TargetKey,
    string PatchMethodKey,
    OnTheFlyPatchType PatchType
)
{
    internal static PatchIdentity Of(
        MethodBase target,
        MethodInfo patchMethod,
        OnTheFlyPatchType patchType
    ) => new(MethodKey(target), MethodKey(patchMethod), patchType);

    internal static PatchIdentity Of(OnTheFlyPatch patch) =>
        Of(patch.Target, patch.PatchMethod, patch.PatchType);

    internal static PatchIdentity Of(DiscoveredPatch patch) =>
        Of(patch.Target, patch.PatchMethod, patch.PatchType);

    internal static string MethodKey(MethodBase method)
    {
        var genericArity = method.IsGenericMethodDefinition
            ? $"`{method.GetGenericArguments().Length}"
            : "";
        var parameters = string.Join(", ", method.GetParameters().Select(ParameterKey));
        return $"{method.DeclaringType?.FullName}::{method.Name}{genericArity}({parameters})";
    }

    // CSharpTypeFormatter rather than Type.FullName, since the latter embeds assembly-qualified
    // generic arguments whose version differs between generations (see LiveAssemblyLoader).
    private static string ParameterKey(ParameterInfo parameter)
    {
        var modifier =
            !parameter.ParameterType.IsByRef ? ""
            : parameter.IsOut ? "out "
            : "ref ";
        return modifier + CSharpTypeFormatter.FormatType(parameter.ParameterType);
    }

    // The method in `assembly` with the same declaring type full name, name, and parameter
    // signature as `method`, or null if the assembly declares no such method.
    internal static MethodInfo? FindEquivalent(Assembly assembly, MethodInfo method)
    {
        if (method.DeclaringType?.FullName is not { } typeName)
        {
            return null;
        }

        if (assembly.GetType(typeName) is not { } type)
        {
            return null;
        }

        var key = MethodKey(method);
        return AccessTools
            .GetDeclaredMethods(type)
            .FirstOrDefault(candidate => MethodKey(candidate) == key);
    }
}
