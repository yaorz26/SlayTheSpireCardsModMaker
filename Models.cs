using System.Text.Json.Serialization;

namespace CardImageModMaker;

internal sealed class AppState
{
    public List<ProjectInfo> Projects { get; set; } = [];
}

internal sealed class ProjectInfo
{
    public string Name { get; set; } = "";
    public string FolderName { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}

internal sealed class ProjectData
{
    public string Name { get; set; } = "";
    public List<ProjectCardEntry> Cards { get; set; } = [];
}

internal sealed class ProjectCardEntry
{
    public string CardId { get; set; } = "";
    public string ModelType { get; set; } = "";
    public string Title { get; set; } = "";
    public string ImageFile { get; set; } = "";
    public bool AncientStyle { get; set; }
}

internal sealed class CardRecord
{
    public string CardId { get; set; } = "";
    public string ModelType { get; set; } = "";
    public string Title { get; set; } = "";

    [JsonIgnore]
    public string SearchText => $"{CardId}\n{ModelType}\n{Title}";

    public override string ToString()
    {
        return string.IsNullOrWhiteSpace(Title) ? CardId : Title;
    }
}
