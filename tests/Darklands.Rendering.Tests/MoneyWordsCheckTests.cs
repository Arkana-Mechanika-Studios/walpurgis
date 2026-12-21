using Darklands.Content;
using Darklands.Localization;
using Darklands.Presentation;

namespace Darklands.Rendering.Tests;

/// <summary>
/// GitHub issue 20, point 3: the pack check warns when a pack translates card texts that write an amount ($Money1..$Money5) but not the
/// money words those amounts are written from (id:rw.money.* in ui.ftl): the coins would stay in English. The pack is the repository's
/// Russian sample (its church card uses $Money1), with and without its ui.ftl. Skipped without the game's files.
/// </summary>
public sealed class MoneyWordsCheckTests
{
    private static string Sample()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Darklands.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return Path.Combine(dir ?? ".", "docs", "language-samples", "sample-ru");
    }

    // the sample's pack.json and church card, with its ui.ftl (the money words) when asked
    private static IReadOnlyList<LanguagePackCheck.Finding> Check(bool withMoneyWords)
    {
        var files = GameFolder.Files!;
        var sample = Sample();
        var folder = Path.Combine(Path.GetTempPath(), "dl-money-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "text", "ru", "msg"));
            File.Copy(Path.Combine(sample, "pack.json"), Path.Combine(folder, "pack.json"));
            File.Copy(Path.Combine(sample, "text", "ru", "msg", "$CITYC00.ftl"), Path.Combine(folder, "text", "ru", "msg", "$CITYC00.ftl"));
            if (withMoneyWords)
            {
                File.Copy(Path.Combine(sample, "text", "ru", "ui.ftl"), Path.Combine(folder, "text", "ru", "ui.ftl"));
            }
            return LanguagePackCheck.Run(LanguagePack.Load(folder, out _)!, new GameAssets(files), TranslatorTemplate.Build(files, []), []);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void CardTextsWithAmountsButNoMoneyWordsGetAWarning()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var warning = Assert.Single(Check(withMoneyWords: false), f => f.Message.Contains("money words", StringComparison.Ordinal));
        Assert.Equal(LanguagePackCheck.Severity.Note, warning.Severity);
        Assert.Equal("text/ru/ui.ftl", warning.Where);
        Assert.Equal("id-rw-money-florins", warning.Id);
        Assert.StartsWith("warning:", warning.Message, StringComparison.Ordinal);
        Assert.Contains("id-rw-money-groschen", warning.Message, StringComparison.Ordinal);
        Assert.Contains("sample-ru", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithTheMoneyWordsThereIsNone()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        Assert.DoesNotContain(Check(withMoneyWords: true), f => f.Message.Contains("money words", StringComparison.Ordinal));
    }
}
