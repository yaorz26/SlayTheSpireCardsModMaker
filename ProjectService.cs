using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CardImageModMaker;

internal static partial class ProjectService
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".webp"];

    internal static bool IsValidProjectName(string name)
    {
        return ProjectNameRegex().IsMatch(name ?? "");
    }

    internal static ProjectInfo CreateProject(string name)
    {
        if (!IsValidProjectName(name))
        {
            throw new InvalidOperationException("项目名只能包含英文、数字和下划线。");
        }

        var state = StateStore.LoadState();
        if (state.Projects.Any(project => string.Equals(project.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("已经存在同名项目。");
        }

        Directory.CreateDirectory(AppPaths.ProjectsDir);
        var project = new ProjectInfo
        {
            Name = name,
            FolderName = name,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
        };

        Directory.CreateDirectory(StateStore.GetProjectDir(project));
        Directory.CreateDirectory(StateStore.GetProjectImagesDir(project));
        StateStore.SaveProject(project, new ProjectData { Name = name });

        state.Projects.Add(project);
        StateStore.SaveState(state);
        return project;
    }

    internal static ProjectInfo RenameProject(ProjectInfo project, string newName)
    {
        if (!IsValidProjectName(newName))
        {
            throw new InvalidOperationException("项目名只能包含英文、数字和下划线。");
        }

        var state = StateStore.LoadState();
        if (state.Projects.Any(item =>
                !string.Equals(item.FolderName, project.FolderName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.Name, newName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("已经存在同名项目。");
        }

        var current = state.Projects.FirstOrDefault(item =>
            string.Equals(item.FolderName, project.FolderName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("找不到当前项目。");

        var oldDir = StateStore.GetProjectDir(current);
        var newFolderName = newName;
        var newDir = Path.Combine(AppPaths.ProjectsDir, newFolderName);
        if (!PathsEqual(oldDir, newDir))
        {
            if (Directory.Exists(newDir))
            {
                throw new InvalidOperationException("项目目录已存在。");
            }

            Directory.Move(oldDir, newDir);
            current.FolderName = newFolderName;
        }

        current.Name = newName;
        current.UpdatedUtc = DateTime.UtcNow;
        StateStore.SaveState(state);

        var data = StateStore.LoadProject(current);
        data.Name = newName;
        StateStore.SaveProject(current, data);

        return current;
    }

    internal static ProjectCardEntry AddOrUpdateCardImage(ProjectInfo project, ProjectData data, CardRecord card, string sourceImagePath, bool ancientStyle)
    {
        ValidateImagePath(sourceImagePath);
        var extension = Path.GetExtension(sourceImagePath).ToLowerInvariant();

        var imagesDir = StateStore.GetProjectImagesDir(project);
        Directory.CreateDirectory(imagesDir);

        var baseName = MakeImageBaseName(card);
        foreach (var oldFile in Directory.EnumerateFiles(imagesDir, $"{baseName}.*"))
        {
            File.Delete(oldFile);
        }

        var imageFile = $"{baseName}{extension}";
        var targetPath = Path.Combine(imagesDir, imageFile);
        File.Copy(sourceImagePath, targetPath, overwrite: true);

        var entry = data.Cards.FirstOrDefault(item => string.Equals(item.CardId, card.CardId, StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            entry = new ProjectCardEntry();
            data.Cards.Add(entry);
        }

        entry.CardId = card.CardId;
        entry.ModelType = card.ModelType;
        entry.Title = card.Title;
        entry.ImageFile = imageFile;
        entry.AncientStyle = ancientStyle;

        StateStore.SaveProject(project, data);
        TouchProject(project);
        return entry;
    }

    internal static void ValidateImagePath(string sourceImagePath)
    {
        if (!File.Exists(sourceImagePath))
        {
            throw new FileNotFoundException("找不到选择的图片。", sourceImagePath);
        }

        var extension = Path.GetExtension(sourceImagePath).ToLowerInvariant();
        if (!ImageExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("仅支持 png、jpg、jpeg、webp 图片。");
        }
    }

    internal static void SetAncientStyle(ProjectInfo project, ProjectData data, CardRecord card, bool ancientStyle)
    {
        var entry = data.Cards.FirstOrDefault(item => string.Equals(item.CardId, card.CardId, StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return;
        }

        entry.AncientStyle = ancientStyle;
        StateStore.SaveProject(project, data);
        TouchProject(project);
    }

    internal static bool RemoveCardImage(ProjectInfo project, ProjectData data, CardRecord card)
    {
        var entry = FindEntry(data, card);
        if (entry is null)
        {
            return false;
        }

        data.Cards.Remove(entry);
        StateStore.SaveProject(project, data);
        TouchProject(project);

        // Images normally have one deterministic file name per card. Keep the file when
        // legacy project data happens to reference it from another card entry.
        if (!string.IsNullOrWhiteSpace(entry.ImageFile) &&
            string.Equals(Path.GetFileName(entry.ImageFile), entry.ImageFile, StringComparison.Ordinal) &&
            !data.Cards.Any(item => string.Equals(item.ImageFile, entry.ImageFile, StringComparison.OrdinalIgnoreCase)))
        {
            var imagePath = Path.Combine(StateStore.GetProjectImagesDir(project), entry.ImageFile);
            try
            {
                if (File.Exists(imagePath))
                {
                    File.Delete(imagePath);
                }
            }
            catch
            {
                // The replacement is already removed from project.json; a locked file
                // can remain as unused local data and be replaced or removed later.
            }
        }

        return true;
    }

    internal static ProjectCardEntry? FindEntry(ProjectData data, CardRecord card)
    {
        return data.Cards.FirstOrDefault(item => string.Equals(item.CardId, card.CardId, StringComparison.OrdinalIgnoreCase));
    }

    internal static ExportResult ExportProject(ProjectInfo project, ProjectData data)
    {
        if (data.Cards.Count == 0)
        {
            throw new InvalidOperationException("项目中还没有任何卡图。");
        }

        RequireTemplate(AppPaths.TemplateDllPath, "CardImageReplacer.dll 模板");
        RequireTemplate(AppPaths.TemplateManifestPath, "CardImageReplacer.json 模板");

        var releaseDir = StateStore.GetProjectReleaseDir(project);
        var packageDir = Path.Combine(releaseDir, project.Name);
        if (Directory.Exists(packageDir))
        {
            Directory.Delete(packageDir, recursive: true);
        }

        Directory.CreateDirectory(packageDir);

        var dllPath = Path.Combine(packageDir, $"{project.Name}.dll");
        var manifestPath = Path.Combine(packageDir, $"{project.Name}.json");
        var pckPath = Path.Combine(packageDir, $"{project.Name}.pck");
        var replacementsPath = Path.Combine(packageDir, "replacements.json.tmp");

        DllAssemblyNameWriter.WriteWithAssemblyName(AppPaths.TemplateDllPath, dllPath, project.Name);
        File.WriteAllText(manifestPath, BuildManifest(project), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.WriteAllText(replacementsPath, BuildReplacements(data), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        var entries = new List<PckFileEntry>
        {
            new(replacementsPath, $"{project.Name}/replacements.json"),
        };

        var imagesDir = StateStore.GetProjectImagesDir(project);
        foreach (var card in data.Cards)
        {
            var imagePath = Path.Combine(imagesDir, card.ImageFile);
            if (!File.Exists(imagePath))
            {
                throw new FileNotFoundException($"项目图片不存在：{card.ImageFile}", imagePath);
            }

            entries.Add(new PckFileEntry(imagePath, $"{project.Name}/images/{card.ImageFile}"));
        }

        PckWriter.Write(pckPath, entries);
        File.Delete(replacementsPath);

        var zipPath = Path.Combine(releaseDir, $"{project.Name}.zip");
        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        ZipFile.CreateFromDirectory(packageDir, zipPath, CompressionLevel.Optimal, includeBaseDirectory: true);
        return new ExportResult(packageDir, zipPath);
    }

    /// <summary>
    /// Exports the project using the direct resource replacement approach (方案C).
    /// Card images are encoded as Godot .ctex (CompressedTexture2D) files and placed
    /// at .godot/imported/ paths to override the game's original textures.
    /// Corresponding .import remap files are also generated.
    /// 
    /// The DLL returns a project-specific portrait texture for all card views and
    /// handles CardModel.Rarity spoofing for ancient cards.
    /// </summary>
    internal static ExportResult ExportProjectDirect(ProjectInfo project, ProjectData data)
    {
        if (data.Cards.Count == 0)
        {
            throw new InvalidOperationException("项目中还没有任何卡图。");
        }

        var releaseDir = StateStore.GetProjectReleaseDir(project);
        var packageDir = Path.Combine(releaseDir, project.Name);
        if (Directory.Exists(packageDir))
        {
            Directory.Delete(packageDir, recursive: true);
        }

        Directory.CreateDirectory(packageDir);

        var manifestPath = Path.Combine(packageDir, $"{project.Name}.json");
        var pckPath = Path.Combine(packageDir, $"{project.Name}.pck");

        // Always include the DLL (handles portrait replacement + ancient UI spoofing)
        RequireTemplate(AppPaths.TemplateDirectDllPath, "CardImageDirectReplacer.dll 模板");
        var dllPath = Path.Combine(packageDir, $"{project.Name}.dll");
        DllAssemblyNameWriter.WriteWithAssemblyName(AppPaths.TemplateDirectDllPath, dllPath, project.Name);

        var tmpReplacementsPath = Path.Combine(packageDir, "card_replacements.json.tmp");
        File.WriteAllText(tmpReplacementsPath, BuildDirectCardReplacements(project, data),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        File.WriteAllText(manifestPath, BuildDirectManifest(project, hasDll: true),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        var imagesDir = StateStore.GetProjectImagesDir(project);
        var tempDir = Path.Combine(Path.GetTempPath(), $"cte_{project.Name}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var entries = new List<PckFileEntry>();

            // Add card_replacements.json (read by the DLL)
            entries.Add(new PckFileEntry(tmpReplacementsPath,
                $"{project.Name}/generated/card_replacements.json"));

            foreach (var card in data.Cards)
            {
                var imagePath = Path.Combine(imagesDir, card.ImageFile);
                if (!File.Exists(imagePath))
                {
                    throw new FileNotFoundException($"项目图片不存在：{card.ImageFile}", imagePath);
                }

                if (string.IsNullOrWhiteSpace(card.ModelType))
                {
                    throw new InvalidOperationException(
                        $"卡牌 {card.Title} ({card.CardId}) 缺少 ModelType 信息，无法生成资源路径。");
                }

                // Generate .ctex texture file. The original resource path covers the
                // game's default loading path, while the project-specific path is used
                // by the runtime fallback below. The latter cannot be shadowed by a
                // different mod replacing the same game card resource.
                var importResourcePath = CteWriter.GetImportResourcePath(card.ModelType);
                var tempCtePath = Path.Combine(tempDir, Path.GetFileName(importResourcePath));

                var cteData = CteWriter.EncodeToCte(imagePath, out _, out _);
                File.WriteAllBytes(tempCtePath, cteData);

                entries.Add(new PckFileEntry(tempCtePath, importResourcePath));
                entries.Add(new PckFileEntry(tempCtePath, GetBundledTextureResourcePath(project, card)));

                // Generate .import remap file
                var importFilePath = CteWriter.GetImportFilePath(card.ModelType);
                var importFileContent = CteWriter.GenerateImportFileContent(card.ModelType);
                var tempImportPath = Path.Combine(tempDir, Path.GetFileName(importFilePath));
                File.WriteAllText(tempImportPath, importFileContent, new UTF8Encoding(false));

                entries.Add(new PckFileEntry(tempImportPath, importFilePath));
            }

            PckWriter.Write(pckPath, entries);

            var zipPath = Path.Combine(releaseDir, $"{project.Name}.zip");
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            ZipFile.CreateFromDirectory(packageDir, zipPath, CompressionLevel.Optimal, includeBaseDirectory: true);
            return new ExportResult(packageDir, zipPath);
        }
        finally
        {
            try
            {
                if (tmpReplacementsPath is not null) File.Delete(tmpReplacementsPath);
                Directory.Delete(tempDir, recursive: true);
            }
            catch { /* best effort */ }
        }
    }

    internal static string GetImagePath(ProjectInfo project, ProjectCardEntry entry)
    {
        return Path.Combine(StateStore.GetProjectImagesDir(project), entry.ImageFile);
    }

    private static string BuildManifest(ProjectInfo project)
    {
        var json = File.ReadAllText(AppPaths.TemplateManifestPath);
        var manifest = JsonNode.Parse(json)?.AsObject() ?? new JsonObject();
        manifest["id"] = project.Name;
        manifest["pck_name"] = project.Name;
        manifest["name"] = project.Name;
        manifest["has_pck"] = true;
        manifest["has_dll"] = true;
        manifest["affects_gameplay"] = false;
        if (manifest["dependencies"] is null)
        {
            manifest["dependencies"] = new JsonArray();
        }

        return manifest.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }) + Environment.NewLine;
    }

    private static string BuildDirectManifest(ProjectInfo project, bool hasDll = false)
    {
        var root = new JsonObject
        {
            ["id"] = project.Name,
            ["name"] = project.Name,
            ["pck_name"] = project.Name,
            ["has_pck"] = true,
            ["has_dll"] = hasDll,
            ["affects_gameplay"] = false,
            ["dependencies"] = new JsonArray(),
        };

        return root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }) + Environment.NewLine;
    }

    private static string BuildDirectCardReplacements(ProjectInfo project, ProjectData data)
    {
        var cards = new JsonArray();
        foreach (var card in data.Cards.OrderBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            var entry = new JsonObject
            {
                ["cardId"] = card.ModelType,
                ["uiMode"] = card.AncientStyle ? "Ancient" : "Normal",
                ["image"] = $"res://{GetBundledTextureResourcePath(project, card)}",
                ["frame"] = "",
                ["frameMaterial"] = "",
                ["bannerTexture"] = "",
                ["bannerMaterial"] = "",
                ["portraitBorder"] = "",
                ["portraitBorderMaterial"] = "",
                ["ancientTextBg"] = "",
                ["textBackgroundMaterial"] = "",
                ["energyIcon"] = "",
                ["highlight"] = "",
                ["highlightMaterial"] = "",
            };

            cards.Add(entry);
        }

        var root = new JsonObject { ["cards"] = cards };
        return root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }) + Environment.NewLine;
    }

    private static string BuildReplacements(ProjectData data)
    {
        var root = new JsonObject
        {
            ["reloadOnEachLookup"] = false,
            ["logCardIds"] = false,
            ["logReplacements"] = false,
            ["dumpAllCardIdsOnStartup"] = false,
        };

        var cards = new JsonArray();
        foreach (var card in data.Cards.OrderBy(card => card.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            var rule = new JsonObject
            {
                ["enabled"] = true,
                ["name"] = card.Title,
                ["cardId"] = card.CardId,
                ["image"] = $"images/{card.ImageFile}",
                ["visualStyle"] = card.AncientStyle ? "Ancient" : "Auto",
            };

            if (card.AncientStyle)
            {
                rule["ancientTextBg"] = "Auto";
            }

            cards.Add(rule);
        }

        root["cards"] = cards;
        return root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }) + Environment.NewLine;
    }

    private static string MakeImageBaseName(CardRecord card)
    {
        return card.CardId
            .Replace("CARD.", "", StringComparison.OrdinalIgnoreCase)
            .Replace('.', '_')
            .Replace('-', '_');
    }

    private static string GetBundledTextureResourcePath(ProjectInfo project, ProjectCardEntry card)
    {
        var imageName = Path.GetFileNameWithoutExtension(card.ImageFile);
        return $"{project.Name}/generated/card_images/{imageName}.ctex";
    }

    private static void TouchProject(ProjectInfo project)
    {
        var state = StateStore.LoadState();
        var current = state.Projects.FirstOrDefault(item =>
            string.Equals(item.FolderName, project.FolderName, StringComparison.OrdinalIgnoreCase));
        if (current is null)
        {
            return;
        }

        current.UpdatedUtc = DateTime.UtcNow;
        StateStore.SaveState(state);
    }

    private static void RequireTemplate(string path, string name)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"缺少 {name}。请确认工具目录内存在 templates 文件夹。", path);
        }
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(
            Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ProjectNameRegex();
}

internal sealed record ExportResult(string PackageDirectory, string ZipPath);
