using System.Reflection;
using MegaCrit.Sts2.Core.Models;

namespace CardsReader;

internal static class CardInfo
{
    private static readonly PropertyInfo? PortraitPngPathProperty = GetStringProperty("PortraitPngPath");
    private static readonly PropertyInfo? BetaPortraitPngPathProperty = GetStringProperty("BetaPortraitPngPath");

    internal static string GetId(CardModel card)
    {
        return Safe(() => card.Id.ToString()) ?? GetModelType(card);
    }

    internal static string GetModelType(CardModel card)
    {
        return card.GetType().FullName ?? card.GetType().Name;
    }

    internal static string GetTitle(CardModel card)
    {
        return Safe(() => card.Title) ?? "";
    }

    internal static string GetPortraitPath(CardModel card)
    {
        return Safe(() => card.PortraitPath) ?? "";
    }

    internal static string GetPortraitPngPath(CardModel card)
    {
        return Safe(() => PortraitPngPathProperty?.GetValue(card) as string) ?? "";
    }

    internal static string GetBetaPortraitPath(CardModel card)
    {
        return Safe(() => card.BetaPortraitPath) ?? "";
    }

    internal static string GetBetaPortraitPngPath(CardModel card)
    {
        return Safe(() => BetaPortraitPngPathProperty?.GetValue(card) as string) ?? "";
    }

    private static PropertyInfo? GetStringProperty(string name)
    {
        var property = typeof(CardModel).GetProperty(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        return property?.PropertyType == typeof(string) ? property : null;
    }

    private static string? Safe(Func<string?> read)
    {
        try
        {
            return read();
        }
        catch
        {
            return null;
        }
    }
}
