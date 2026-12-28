using System.Text.Json;
using RepopulateTheWasteland.Bonds;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The bond talk's translations (<c>Bonds/Locale</c>): files only for Kenshi's languages, every key a line the mod ships, no dashes or
/// semicolons, and English for a line without one.
/// </summary>
public sealed class BondTextTests
{
    static readonly string LocaleFolder = Path.Combine(BoardTests.Root(), "RepopulateTheWasteland", "Bonds", "Locale");

    /// <summary>
    /// Each file is named for one of the ten languages (Kenshi's nine and Ukrainian) and translates only lines the mod still ships (the fill script prunes the rest).
    /// </summary>
    [Fact]
    public void EveryTranslationIsOfAShippedLine()
    {
        var shipped = BondLines.Embedded().Texts().ToHashSet(StringComparer.Ordinal);
        foreach (string file in Files())
        {
            Assert.Contains(Path.GetFileNameWithoutExtension(file), GutenStructure.Localisation.ModText.Languages);
            var stale = Read(file).Keys.Where(k => !shipped.Contains(k)).Take(5).ToList();
            Assert.True(stale.Count == 0, $"{Path.GetFileName(file)} translates lines the mod no longer has: {string.Join(" | ", stale)}");
        }
    }

    /// <summary>
    /// No translation is blank or has a dash or a semicolon (the in-game dialogue style).
    /// </summary>
    [Fact]
    public void TranslationsFollowTheDialogueStyle()
    {
        foreach (string file in Files())
        {
            var bad = Read(file).Where(p => p.Value.Trim().Length == 0 || p.Value.IndexOfAny(['\u2013', '\u2014', ';', '\uff1b']) >= 0)
                .Select(p => p.Key).Take(5).ToList();
            Assert.True(bad.Count == 0, $"{Path.GetFileName(file)}: {string.Join(" | ", bad)}");
        }
    }

    /// <summary>
    /// The embedded catalogue is the file's, and a line it lacks (or English) comes back as written.
    /// </summary>
    [Fact]
    public void LookupFallsBackToEnglish()
    {
        Assert.Equal("Not a line anyone says.", BondText.Lookup("de_DE", "Not a line anyone says."));
        Assert.Empty(BondText.Catalogue("en_GB"));
        foreach (string file in Files())
        {
            string code = Path.GetFileNameWithoutExtension(file);
            Assert.Equal(Read(file).Count, BondText.Catalogue(code).Count);
        }
    }

    static IEnumerable<string> Files() => Directory.Exists(LocaleFolder) ? Directory.GetFiles(LocaleFolder, "*.json") : [];

    static Dictionary<string, string> Read(string file) => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? [];
}
