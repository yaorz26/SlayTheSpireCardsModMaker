using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;

namespace CardsReader;

[ModInitializer(nameof(Initialize))]
[HarmonyPatch(typeof(ModelDb), nameof(ModelDb.Preload))]
public static class Entry
{
    internal const string ModId = "CardsReader";
    internal static string ModDirectory => Path.GetDirectoryName(typeof(Entry).Assembly.Location)!;

    public static void Initialize()
    {
        // The mod initializer runs before the game assigns model IDs and initializes localization.
        new Harmony("local.cardsreader").PatchAll(typeof(Entry).Assembly);
    }

    private static void Postfix() => CardCatalogDumper.DumpAllOnce();

    internal static void Log(string message) => GD.Print($"[{ModId}] {message}");
}
