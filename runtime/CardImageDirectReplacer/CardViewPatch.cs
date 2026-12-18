using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CardImageModMaker;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace CardImageDirectReplacer;

[HarmonyPatch]
internal static class CardViewPatch
{
    private sealed record OriginalStretch(TextureRect.StretchModeEnum Normal, TextureRect.StretchModeEnum Ancient);
    private static readonly ConditionalWeakTable<NCard, OriginalStretch> Original = new();

    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(NCard), "UpdatePortrait");
        if (AccessTools.Method(typeof(NCard), "SetPortraitTexture") is { } set)
        {
            yield return set;
        }
    }

    private static void Prefix(NCard __instance, TextureRect ____portrait, TextureRect ____ancientPortrait)
    {
        // Restore before any project's postfix runs on this reused grid/inspect node.
        if (Original.TryGetValue(__instance, out var previous))
        {
            ____portrait.StretchMode = previous.Normal;
            ____ancientPortrait.StretchMode = previous.Ancient;
        }
    }

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(NCard __instance, TextureRect ____portrait, TextureRect ____ancientPortrait)
    {
        var entry = Entry.Find(__instance.Model);
        if (entry?.Load() is not { } texture)
        {
            Original.Remove(__instance);
            return;
        }

        if (!Original.TryGetValue(__instance, out _))
        {
            Original.Add(__instance, new OriginalStretch(____portrait.StretchMode, ____ancientPortrait.StretchMode));
        }
        var portrait = entry.IsAncient || __instance.Model!.Rarity == CardRarity.Ancient
            ? ____ancientPortrait : ____portrait;
        portrait.Texture = texture;
        portrait.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
    }
}

// In-place upgrades update the texture but do not rebind Model. Ask the game to
// recalculate the frame and mask only when this dagger crosses a layout boundary.
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
internal static class DaggerUpgradePatch
{
    private static readonly Action<NCard> Reload =
        AccessTools.MethodDelegate<Action<NCard>>(AccessTools.Method(typeof(NCard), "Reload"));

    private static void Prefix(NCard __instance, TextureRect ____ancientPortrait)
    {
        var card = __instance.Model;
        if (card?.GetType().FullName == CardVariants.DaggerType && __instance.IsNodeReady() &&
            !Entry.ManagedBySkinChanger && ____ancientPortrait.Visible != (Entry.Find(card)?.IsAncient == true))
        {
            Reload(__instance);
        }
    }
}

// Limit the visual rarity override to rendering decisions. Never patch the gameplay
// Rarity getter or infer callers from a stack trace (which changes with JIT inlining).
[HarmonyPatch]
internal static class AncientLayoutPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var name in new[] { "Reload", "UpdatePortrait", "SetPortraitTexture", "ReloadOverlay", "GetTitleLabelOutlineColor" })
        {
            if (AccessTools.Method(typeof(NCard), name) is { } method)
            {
                yield return method;
            }
        }
        foreach (var property in new[] { "AncientTextBgPath", "BannerMaterialPath" })
        {
            if (AccessTools.PropertyGetter(typeof(CardModel), property) is { } getter)
            {
                yield return getter;
            }
        }
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var rarity = AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Rarity));
        var adjust = AccessTools.Method(typeof(AncientLayoutPatch), nameof(VisualRarity));
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.Calls(rarity))
            {
                // Leave the original getter in place so multiple independent projects compose.
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, adjust);
            }
        }
    }

    private static CardRarity VisualRarity(CardRarity rarity, object view)
    {
        var card = view is NCard node ? node.Model : (CardModel)view;
        return Entry.Find(card)?.IsAncient == true ? CardRarity.Ancient : rarity;
    }
}
