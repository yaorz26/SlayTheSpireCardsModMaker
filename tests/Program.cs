using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using CardImageModMaker;
using SkiaSharp;

static void Check(bool result, string message)
{
    if (!result) throw new Exception(message);
}

// Use a unique project in the test executable's own output folder.
var name = "Test_" + Guid.NewGuid().ToString("N");
var project = new ProjectInfo { Name = name, FolderName = name };
var dir = StateStore.GetProjectDir(project);
Directory.CreateDirectory(dir);
try
{
    var source = Path.Combine(dir, "cards.txt");
    File.WriteAllLines(source, [
        "CARD.DINGY_DAGGER\tMegaCrit.Sts2.Core.Models.Cards.DingyDagger\t黯淡匕首",
        "CARD.DINGY_DAGGER\tMegaCrit.Sts2.Core.Models.Cards.DingyDagger\t黯淡匕首",
        "CARD.STRIKE_IRONCLAD\tMegaCrit.Sts2.Core.Models.Cards.StrikeIronclad\t打击",
    ]);
    var cards = CardCatalogService.ReadCards(source);
    var dagger = CardCatalogService.Search(cards, "黯淡匕首");
    Check(cards.Count == 4 && dagger.Count == 3, "Missing or duplicate stages");
    Check(CardCatalogService.Search(cards, "精致匕首").Single().CardId == CardVariants.Fine, "Fine dagger lookup");
    Check(CardCatalogService.Search(cards, "无瑕匕首").Single().CardId == CardVariants.Pristine, "Pristine dagger lookup");
    Check(new[] { 0, 2, 3, 5, 6, 7 }.Select(CardVariants.Stage).SequenceEqual([0, 0, 3, 3, 6, 6]), "Stage boundaries");

    var data = new ProjectData { Name = name };
    var image = Path.Combine(dir, "source.png");
    foreach (var card in cards)
    {
        using var bitmap = new SKBitmap(64, 64);
        bitmap.Erase(new SKColor((byte)(data.Cards.Count * 70), 100, 200));
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(image, encoded.ToArray());
        ProjectService.AddOrUpdateCardImage(project, data, card, image, card.CardId == CardVariants.Fine);
    }
    data = StateStore.LoadProject(project);
    Check(data.Cards.Single(c => c.AncientStyle).CardId == CardVariants.Fine, "Style lost during project load");
    var result = ProjectService.ExportProjectDirect(project, data);
    var dll = Path.Combine(result.PackageDirectory, name + ".dll");
    Check(AssemblyName.GetAssemblyName(dll).Name == name, "Assembly name");
    using (var template = Mono.Cecil.ModuleDefinition.ReadModule(AppPaths.TemplateDirectDllPath))
    using (var output = Mono.Cecil.ModuleDefinition.ReadModule(dll))
    {
        Check(output.Mvid != template.Mvid, "Reused template module ID");
    }
    using (var zip = ZipFile.OpenRead(result.ZipPath))
    {
        Check(zip.Entries.Count == 3 && new[] { "dll", "pck", "json" }.All(ext => zip.GetEntry($"{name}/{name}.{ext}") != null), "Unexpected ZIP contents");
    }

    using (var pck = new BinaryReader(File.OpenRead(Path.Combine(result.PackageDirectory, name + ".pck"))))
    {
        Check(pck.ReadUInt32() == 0x43504447, "PCK magic");
        pck.BaseStream.Position = 24;
        var offset = pck.ReadInt64();
        pck.BaseStream.Position = pck.ReadInt64();
        var count = pck.ReadInt32();
        var files = new Dictionary<string, byte[]>();
        for (int i = 0; i < count; i++)
        {
            var path = Encoding.UTF8.GetString(pck.ReadBytes(pck.ReadInt32())).TrimEnd('\0');
            var at = offset + pck.ReadInt64();
            var size = checked((int)pck.ReadInt64());
            var next = pck.BaseStream.Position + 20;
            pck.BaseStream.Position = at;
            files.Add("res://" + path, pck.ReadBytes(size));
            pck.BaseStream.Position = next;
        }
        using var config = JsonDocument.Parse(files[$"res://{name}/generated/framed_card_project.json"]);
        var entries = config.RootElement.GetProperty("entries").EnumerateArray().ToArray();
        var variants = config.RootElement.GetProperty("variants").EnumerateArray().ToArray();
        Check(entries.Length == 2 && variants.Length == 2, "SkinChanger and variant lists");
        Check(variants.Single(v => v.GetProperty("stage").GetInt32() == 3).GetProperty("uiMode").GetString() == "Ancient", "Exported style");
        var images = entries.Concat(variants).Select(e => files[e.GetProperty("image").GetString()!]);
        Check(images.Select(bytes => Convert.ToBase64String(bytes)).Distinct().Count() == 4, "Stage textures overwritten");
    }

    var previous = File.ReadAllBytes(result.ZipPath);
    File.Delete(ProjectService.GetImagePath(project, data.Cards[0]));
    try
    {
        ProjectService.ExportProjectDirect(project, data);
        throw new Exception("Missing image should stop export");
    }
    catch (FileNotFoundException) { }
    Check(previous.SequenceEqual(File.ReadAllBytes(result.ZipPath)), "Lost previous export");
    Console.WriteLine("Catalog, project, DLL, ZIP, PCK and failed-export checks passed.");
}
finally
{
    Directory.Delete(dir, recursive: true);
}
