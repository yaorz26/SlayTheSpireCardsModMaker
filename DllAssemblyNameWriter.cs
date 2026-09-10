using Mono.Cecil;

namespace CardImageModMaker;

internal static class DllAssemblyNameWriter
{
    internal static void WriteWithAssemblyName(string templatePath, string outputPath, string assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName))
        {
            throw new InvalidOperationException("程序集名不能为空。");
        }

        var resolver = new DefaultAssemblyResolver();
        var templateDirectory = Path.GetDirectoryName(Path.GetFullPath(templatePath));
        if (!string.IsNullOrWhiteSpace(templateDirectory))
        {
            resolver.AddSearchDirectory(templateDirectory);
        }

        var parameters = new ReaderParameters
        {
            AssemblyResolver = resolver,
            InMemory = true,
            ReadSymbols = false,
        };

        using var assembly = AssemblyDefinition.ReadAssembly(templatePath, parameters);
        assembly.Name.Name = assemblyName;
        assembly.MainModule.Name = $"{assemblyName}.dll";
        assembly.Write(outputPath, new WriterParameters { WriteSymbols = false });
    }
}
