using System.Text;
using MegaCrit.Sts2.Core.Models;

namespace CardsReader;

internal static class CardCatalogDumper
{
    private static readonly object Sync = new();
    private static bool _dumpedAll;

    internal static void DumpAllOnce()
    {
        lock (Sync)
        {
            if (_dumpedAll)
            {
                return;
            }

            try
            {
                var cards = ModelDb.AllCards
                    .OrderBy(CardInfo.GetId, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                Directory.CreateDirectory(Entry.ModDirectory);
                if (cards.Count == 0)
                {
                    return;
                }

                var path = GetAllCardsPath();
                using (var writer = new StreamWriter(path + ".tmp", append: false, new UTF8Encoding(false)))
                {
                    foreach (var card in cards)
                    {
                        WriteCardLine(writer, card);
                    }
                }
                File.Move(path + ".tmp", path, overwrite: true);
                _dumpedAll = true;
                Entry.Log($"dumped {cards.Count} card id(s) to {GetAllCardsPath()}");
            }
            catch (Exception ex)
            {
                Entry.Log($"failed to dump card ids: {ex.Message}");
            }
        }
    }

    private static void WriteCardLine(TextWriter writer, CardModel card)
    {
        writer.Write(Escape(CardInfo.GetId(card)));
        writer.Write('\t');
        writer.Write(Escape(CardInfo.GetModelType(card)));
        writer.Write('\t');
        writer.Write(Escape(CardInfo.GetTitle(card)));
        writer.Write('\t');
        writer.Write(Escape(CardInfo.GetPortraitPath(card)));
        writer.Write('\t');
        writer.Write(Escape(CardInfo.GetPortraitPngPath(card)));
        writer.Write('\t');
        writer.Write(Escape(CardInfo.GetBetaPortraitPath(card)));
        writer.Write('\t');
        writer.WriteLine(Escape(CardInfo.GetBetaPortraitPngPath(card)));
    }

    private static string GetAllCardsPath()
    {
        return Path.Combine(Entry.ModDirectory, $"{Entry.ModId}.card_ids.txt");
    }

    private static string Escape(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n")
            .Replace("\t", "\\t");
    }
}
