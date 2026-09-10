namespace CardImageModMaker;

internal static class AppPaths
{
    internal static string AppDir => AppContext.BaseDirectory;
    internal static string DataDir => Path.Combine(AppDir, "data");
    internal static string ProjectsDir => Path.Combine(AppDir, "projects");
    internal static string TemplatesDir => Path.Combine(AppDir, "templates");
    internal static string StatePath => Path.Combine(AppDir, "projects.json");
    internal static string LocalCardIdsPath => Path.Combine(DataDir, "CardsReader.card_ids.txt");
    internal static string LegacyLocalCardIdsPath => Path.Combine(DataDir, "CardImageReplacer.card_ids.txt");
    internal static string TemplateDllPath => Path.Combine(TemplatesDir, "CardImageReplacer.dll");
    internal static string TemplateDirectDllPath => Path.Combine(TemplatesDir, "CardImageDirectReplacer.dll");
    internal static string TemplateDirectManifestPath => Path.Combine(TemplatesDir, "CardImageDirectReplacer.json");
    internal static string TemplateManifestPath => Path.Combine(TemplatesDir, "CardImageReplacer.json");
    internal static string CardsReaderTemplateDllPath => Path.Combine(TemplatesDir, "CardsReader.dll");
    internal static string CardsReaderTemplateManifestPath => Path.Combine(TemplatesDir, "CardsReader.json");

    internal static string? FindGameRoot()
    {
        foreach (var root in CandidateRoots())
        {
            if (!File.Exists(Path.Combine(root, "SlayTheSpire2.exe")))
            {
                continue;
            }

            var modsDir = Path.Combine(root, "Mods");
            if (!Directory.Exists(modsDir))
            {
                Directory.CreateDirectory(modsDir);
            }

            return root;
        }

        return null;
    }

    internal static string? FindCardIdsSource()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppDir, "CardsReader.card_ids.txt"),
            LocalCardIdsPath,
            Path.Combine(AppDir, "CardImageReplacer.card_ids.txt"),
            LegacyLocalCardIdsPath,
        };

        var gameRoot = FindGameRoot();
        if (!string.IsNullOrWhiteSpace(gameRoot))
        {
            candidates.Add(Path.Combine(gameRoot, "Mods", "CardsReader", "CardsReader.card_ids.txt"));
            candidates.Add(Path.Combine(gameRoot, "Mods", "CardImageReplacer", "CardImageReplacer.card_ids.txt"));
        }

        return candidates.FirstOrDefault(path => File.Exists(path) && new FileInfo(path).Length > 0);
    }

    internal static string? FindGameCardIdsSource()
    {
        var gameRoot = FindGameRoot();
        if (string.IsNullOrWhiteSpace(gameRoot))
        {
            return null;
        }

        var candidates = new[]
        {
            Path.Combine(gameRoot, "Mods", "CardsReader", "CardsReader.card_ids.txt"),
            Path.Combine(gameRoot, "Mods", "CardImageReplacer", "CardImageReplacer.card_ids.txt"),
        };

        return candidates.FirstOrDefault(path => File.Exists(path) && new FileInfo(path).Length > 0);
    }

    private static IEnumerable<string> CandidateRoots()
    {
        var startDirs = new[]
        {
            AppDir,
            Directory.GetCurrentDirectory(),
        };

        foreach (var startDir in startDirs)
        {
            var current = new DirectoryInfo(startDir);
            while (current is not null)
            {
                yield return current.FullName;
                current = current.Parent;
            }
        }
    }
}
