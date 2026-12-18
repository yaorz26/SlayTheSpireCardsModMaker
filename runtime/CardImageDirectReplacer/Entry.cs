using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CardImageModMaker;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;

namespace CardImageDirectReplacer;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    private static readonly string ModId = typeof(Entry).Assembly.GetName().Name!;
    private static readonly Dictionary<(string Model, int Stage), Replacement> Images = new();
    private static bool? _managed;

    public static void Initialize()
    {
        var path = $"res://{ModId}/generated/framed_card_project.json";
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PushWarning($"[{ModId}] Missing {path}. Check that the DLL and PCK are from the same export.");
            return;
        }

        var config = JsonSerializer.Deserialize<ProjectConfig>(file.GetAsText())!;
        foreach (var entry in config.Entries.Concat(config.Variants))
        {
            Images[(entry.CardId, entry.Stage)] = entry;
        }

        var harmony = new Harmony($"local.cardimagedirect.{ModId}");
        harmony.CreateClassProcessor(typeof(PortraitPatch)).Patch();
        harmony.CreateClassProcessor(typeof(CardViewPatch)).Patch();
        if (Images.Values.Any(entry => entry.IsAncient))
        {
            harmony.CreateClassProcessor(typeof(AncientLayoutPatch)).Patch();
            if (config.Variants.Length > 0)
            {
                harmony.CreateClassProcessor(typeof(DaggerUpgradePatch)).Patch();
            }
        }
        GD.Print($"[{ModId}] Loaded {Images.Count} card portraits.");
    }

    internal static bool ManagedBySkinChanger => _managed ??=
        Harmony.GetPatchInfo(AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Portrait)))
            ?.Postfixes.Any(p => p.owner == "Gurio.SkinChanger") == true;

    internal static Replacement? Find(CardModel? card)
    {
        if (card?.GetType().FullName is not { } model)
        {
            return null;
        }

        // Defer the check until cards are displayed, after all mod initializers have run.
        // SkinChanger reads our framed_card_project.json and owns the user's per-card choice.
        if (ManagedBySkinChanger)
        {
            return null;
        }

        if (model == CardVariants.DaggerType &&
            Images.TryGetValue((model, CardVariants.Stage(card.CurrentUpgradeLevel)), out var variant))
        {
            return variant;
        }
        return Images.GetValueOrDefault((model, 0));
    }

    private sealed class ProjectConfig
    {
        [JsonPropertyName("entries")] public Replacement[] Entries { get; init; } = [];
        [JsonPropertyName("variants")] public Replacement[] Variants { get; init; } = [];
    }
}

internal sealed class Replacement
{
    [JsonPropertyName("cardId")] public required string CardId { get; init; }
    [JsonPropertyName("stage")] public int Stage { get; init; }
    [JsonPropertyName("uiMode")] public required string UiMode { get; init; }
    [JsonPropertyName("image")] public required string Image { get; init; }
    internal bool IsAncient => UiMode == "Ancient";

    private Texture2D? _texture;
    private bool _failed;

    internal Texture2D? Load()
    {
        if (_failed || GodotObject.IsInstanceValid(_texture))
        {
            return _texture;
        }
        try
        {
            _texture = GD.Load<Texture2D>(Image);
            _failed = _texture == null;
        }
        catch (Exception ex)
        {
            _failed = true;
            _texture = null;
            GD.PushWarning($"Failed to load {Image}: {ex.Message}");
        }
        return _texture;
    }
}

[HarmonyPatch]
internal static class PortraitPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Portrait));
        // Newer versions fetch a separate full-size portrait after updating the inspect view.
        if (AccessTools.PropertyGetter(typeof(CardModel), "BigPortrait") is { } big)
        {
            yield return big;
        }
    }

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(CardModel __instance, ref Texture2D __result)
    {
        if (Entry.Find(__instance)?.Load() is { } texture)
        {
            __result = texture;
        }
    }
}
