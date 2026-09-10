using System.Text.RegularExpressions;

namespace CardImageModMaker;

internal static partial class CardCatalogService
{
    internal static List<CardRecord> LoadCards()
    {
        var source = File.Exists(AppPaths.LocalCardIdsPath) && new FileInfo(AppPaths.LocalCardIdsPath).Length > 0
            ? AppPaths.LocalCardIdsPath
            : AppPaths.FindCardIdsSource();

        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
        {
            return [];
        }

        var cards = new List<CardRecord>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in File.ReadLines(source))
        {
            var card = ParseLine(rawLine);
            if (card is null || string.IsNullOrWhiteSpace(card.CardId))
            {
                continue;
            }

            if (seen.Add(card.CardId))
            {
                cards.Add(card);
            }
        }

        return cards
            .OrderBy(card => card.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(card => card.CardId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static bool UpdateLocalCardIds(out string message)
    {
        Directory.CreateDirectory(AppPaths.DataDir);
        EnsureHelperModInstalled();

        var source = AppPaths.FindGameCardIdsSource() ?? AppPaths.FindCardIdsSource();
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source) || new FileInfo(source).Length == 0)
        {
            message = "没有找到卡名文件。请先启动一次游戏，进入主菜单或牌库后关闭游戏，再回来点击此按钮。";
            return false;
        }

        File.Copy(source, AppPaths.LocalCardIdsPath, overwrite: true);
        var count = LoadCards().Count;
        if (count == 0)
        {
            message = "卡名文件为空或格式无法识别。请启动游戏后重新更新。";
            return false;
        }

        message = $"卡名文件更新成功，共读取 {count} 张卡。";
        return true;
    }

    internal static List<CardRecord> Search(IReadOnlyList<CardRecord> cards, string query)
    {
        query = (query ?? "").Trim();
        if (query.Length == 0)
        {
            return [];
        }

        return cards
            .Where(card =>
                card.CardId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                card.ModelType.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                card.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .Take(80)
            .ToList();
    }

    private static CardRecord? ParseLine(string rawLine)
    {
        var line = (rawLine ?? "").Trim();
        if (line.Length == 0 || !line.Contains("CARD.", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var parts = line.Split('\t')
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .ToArray();

        if (parts.Length >= 3 &&
            parts[0].StartsWith("CARD.", StringComparison.OrdinalIgnoreCase) &&
            LooksLikeModelType(parts[1]))
        {
            return new CardRecord
            {
                CardId = parts[0],
                ModelType = parts[1],
                Title = parts[2],
            };
        }

        var cardIdMatch = CardIdRegex().Match(line);
        if (!cardIdMatch.Success)
        {
            return null;
        }

        var cardId = cardIdMatch.Value;
        var afterId = line[(cardIdMatch.Index + cardIdMatch.Length)..].Trim();
        var modelMatch = ModelTypeRegex().Match(afterId);
        if (!modelMatch.Success)
        {
            return new CardRecord { CardId = cardId, Title = cardId };
        }

        var modelType = modelMatch.Value;
        var afterModel = afterId[(modelMatch.Index + modelMatch.Length)..];
        var resIndex = afterModel.IndexOf("res://", StringComparison.OrdinalIgnoreCase);
        var title = (resIndex >= 0 ? afterModel[..resIndex] : afterModel)
            .Trim()
            .Trim('\t', ' ', '|', ',', ';');

        return new CardRecord
        {
            CardId = cardId,
            ModelType = modelType,
            Title = string.IsNullOrWhiteSpace(title) ? cardId : title,
        };
    }

    private static bool LooksLikeModelType(string value)
    {
        return ModelTypeRegex().IsMatch(value);
    }

    private static void EnsureHelperModInstalled()
    {
        var gameRoot = AppPaths.FindGameRoot();
        if (string.IsNullOrWhiteSpace(gameRoot))
        {
            return;
        }

        var modDir = Path.Combine(gameRoot, "Mods", "CardsReader");
        Directory.CreateDirectory(modDir);

        CopyTemplate(AppPaths.CardsReaderTemplateDllPath, Path.Combine(modDir, "CardsReader.dll"));
        CopyTemplate(AppPaths.CardsReaderTemplateManifestPath, Path.Combine(modDir, "CardsReader.json"));
    }

    private static void CopyTemplate(string source, string target)
    {
        if (!File.Exists(source))
        {
            return;
        }

        File.Copy(source, target, overwrite: true);
    }

    [GeneratedRegex(@"CARD\.[A-Z0-9_]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CardIdRegex();

    [GeneratedRegex(@"[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)+", RegexOptions.CultureInvariant)]
    private static partial Regex ModelTypeRegex();
}
