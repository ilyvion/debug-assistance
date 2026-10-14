using System.Reflection.Emit;

namespace DebugAssistance.Tests;

// Builds a fixture assembly with Reflection.Emit and writes it to directory/fileName.
internal sealed class FixtureAssemblyBuilder
{
#if v1_7_OR_GREATER
    private readonly PersistedAssemblyBuilder assembly;
#else
    private readonly AssemblyBuilder assembly;
#endif

    // The full path on 1.7; on 1.6 the file name, which AssemblyBuilder.Save resolves against
    // the directory given to DefineDynamicAssembly.
    private readonly string savePath;

    internal FixtureAssemblyBuilder(AssemblyName assemblyName, string directory, string fileName)
    {
#if v1_7_OR_GREATER
        assembly = new PersistedAssemblyBuilder(assemblyName, typeof(object).Assembly);
        Module = assembly.DefineDynamicModule(assemblyName.Name!);
        savePath = Path.Combine(directory, fileName);
#else
        assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(
            assemblyName,
            AssemblyBuilderAccess.Save,
            directory
        );
        Module = assembly.DefineDynamicModule(assemblyName.Name, fileName);
        savePath = fileName;
#endif
    }

    internal ModuleBuilder Module { get; }

    internal void Save() => assembly.Save(savePath);
}
