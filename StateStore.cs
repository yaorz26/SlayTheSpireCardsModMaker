using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CardImageModMaker;

internal static class StateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    internal static AppState LoadState()
    {
        if (!File.Exists(AppPaths.StatePath))
        {
            return new AppState();
        }

        try
        {
            return JsonSerializer.Deserialize<AppState>(File.ReadAllText(AppPaths.StatePath), JsonOptions)
                ?? new AppState();
        }
        catch
        {
            return new AppState();
        }
    }

    internal static void SaveState(AppState state)
    {
        Directory.CreateDirectory(AppPaths.AppDir);
        File.WriteAllText(
            AppPaths.StatePath,
            JsonSerializer.Serialize(state, JsonOptions),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    internal static void SyncProjects()
    {
        if (!Directory.Exists(AppPaths.ProjectsDir))
        {
            return;
        }

        var state = LoadState();
        var knownFolders = new HashSet<string>(
            state.Projects.Select(p => p.FolderName),
            StringComparer.OrdinalIgnoreCase);
        var changed = false;

        foreach (var dir in Directory.EnumerateDirectories(AppPaths.ProjectsDir))
        {
            var folderName = Path.GetFileName(dir);
            if (knownFolders.Contains(folderName))
            {
                continue;
            }

            var projectJsonPath = Path.Combine(dir, "project.json");
            if (!File.Exists(projectJsonPath))
            {
                continue;
            }

            ProjectData data;
            try
            {
                data = JsonSerializer.Deserialize<ProjectData>(
                    File.ReadAllText(projectJsonPath), JsonOptions)
                    ?? new ProjectData { Name = folderName };
            }
            catch
            {
                data = new ProjectData { Name = folderName };
            }

            state.Projects.Add(new ProjectInfo
            {
                Name = data.Name,
                FolderName = folderName,
                CreatedUtc = Directory.GetCreationTimeUtc(dir),
                UpdatedUtc = File.GetLastWriteTimeUtc(projectJsonPath),
            });

            changed = true;
        }

        if (changed)
        {
            SaveState(state);
        }
    }

    internal static ProjectData LoadProject(ProjectInfo project)
    {
        var path = GetProjectDataPath(project);
        if (!File.Exists(path))
        {
            return new ProjectData { Name = project.Name };
        }

        try
        {
            return JsonSerializer.Deserialize<ProjectData>(File.ReadAllText(path), JsonOptions)
                ?? new ProjectData { Name = project.Name };
        }
        catch
        {
            return new ProjectData { Name = project.Name };
        }
    }

    internal static void SaveProject(ProjectInfo project, ProjectData data)
    {
        Directory.CreateDirectory(GetProjectDir(project));
        File.WriteAllText(
            GetProjectDataPath(project),
            JsonSerializer.Serialize(data, JsonOptions),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    internal static string GetProjectDir(ProjectInfo project)
    {
        return Path.Combine(AppPaths.ProjectsDir, project.FolderName);
    }

    internal static string GetProjectImagesDir(ProjectInfo project)
    {
        return Path.Combine(GetProjectDir(project), "images");
    }

    internal static string GetProjectReleaseDir(ProjectInfo project)
    {
        return Path.Combine(GetProjectDir(project), "release");
    }

    private static string GetProjectDataPath(ProjectInfo project)
    {
        return Path.Combine(GetProjectDir(project), "project.json");
    }
}
