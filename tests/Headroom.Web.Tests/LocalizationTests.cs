using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Listening;
using Headroom.Core.Training;
using Headroom.Web.Localization;
using Headroom.Web.Pages;
using Headroom.Web.Storage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public partial class LocalizationTests : WebTestContext
{
    private static readonly FilterKind[] HighPassKinds = [FilterKind.HighPass, FilterKind.HighPass24];

    /// <summary>The codes storage.ts can raise, plus "other" for any browser error.</summary>
    private static readonly string[] TrackErrorCodes = ["no-file", "too-large", "undecodable", "silent", "other"];

    private static readonly ResourceManager Resources = new("Headroom.Web.Resources.Strings", typeof(Strings).Assembly);

    private static Dictionary<string, string> Texts(CultureInfo culture) =>
        Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    [Theory]
    [InlineData("de", new string[0], "de")]
    [InlineData("en", new[] { "de-CH" }, "en")]
    [InlineData(null, new[] { "de-AT", "en" }, "de")]
    [InlineData(null, new[] { "fr-CH", "de-CH" }, "de")]
    [InlineData(null, new[] { "fr-CH", "it" }, "en")]
    [InlineData("xx", new[] { "en-GB" }, "en")]
    public void The_stored_choice_wins_then_the_browser_language_then_English(string? stored, string[] browser, string expected)
    {
        Assert.Equal(expected, Languages.Pick(stored, browser).Code);
    }

    [Fact]
    public void German_uses_Swiss_conventions()
    {
        Assert.Equal("de-CH", Languages.German.CultureName);
        Assert.Equal(".", Languages.German.Culture.NumberFormat.NumberDecimalSeparator);
    }

    [Fact]
    public void Every_text_exists_in_German_with_the_same_placeholders_and_Swiss_spelling()
    {
        var english = Texts(CultureInfo.InvariantCulture);
        var german = Texts(CultureInfo.GetCultureInfo("de"));

        Assert.True(english.Count > 300, $"only {english.Count} English texts");
        Assert.Empty(english.Keys.Except(german.Keys));
        Assert.Empty(german.Keys.Except(english.Keys));
        Assert.All(english, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(german[e.Key]), e.Key);
            Assert.Equal(Placeholders(e.Value), Placeholders(german[e.Key]));
            Assert.DoesNotContain('ß', german[e.Key]);
        });
    }

    [Fact]
    public void Every_key_the_app_asks_for_exists()
    {
        var known = Texts(CultureInfo.InvariantCulture).Keys.ToHashSet();
        var root = RepositoryRoot();
        var sources = Directory.EnumerateFiles(Path.Combine(root, "src", "Headroom.Web"), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".razor", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal)) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

        var literal = sources.SelectMany(f => LiteralKey().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value)).ToHashSet();
        var built = new List<string>();
        built.AddRange(Enum.GetNames<PlaybackDevice>().SelectMany(d => new[] { $"Device.{d}", $"Setup.Note.{d}" }));
        built.AddRange(Enum.GetNames<FilterKind>().Select(k => $"Filter.{k}"));
        built.AddRange(Enum.GetNames<Verdict>().Select(v => $"Verdict.{v}"));
        built.AddRange(HighPassKinds.Select(k => $"Hpf.Slope.{k}"));
        built.AddRange(TrackErrorCodes.Select(c => $"Tracks.Error.{c}"));
        built.AddRange(ExerciseCatalog.AllKinds.SelectMany(k => new[] { $"Exercise.{ExerciseCatalog.Slug(k)}.Name", $"Exercise.{ExerciseCatalog.Slug(k)}.Description" }));
        built.AddRange(ExerciseCatalog.Kinds.SelectMany(ExerciseCatalog.Levels).Select(l => $"Level.BandCount.{l.Bands.Count}"));
        built.AddRange(CorrectionCatalog.Levels.Select(l => $"Level.eq-correction.{l.Number}"));
        built.AddRange(RingOutCatalog.Levels.Select(l => $"Level.ring-out.{l.Number}"));
        built.AddRange(HighPassCatalog.Levels.Select(l => $"Level.high-pass.{l.Number}"));
        built.AddRange(Enumerable.Range(1, 3).Select(n => $"Octaves.{n}"));

        Assert.True(literal.Count > 200, $"only {literal.Count} keys found in the sources");
        Assert.Empty(literal.Concat(built).Where(k => !known.Contains(k)).Distinct());
    }

    [Fact]
    public async Task Pages_render_in_German_with_Swiss_dates()
    {
        GivenListeningSetup();
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Languages.German.Culture;
        try
        {
            var training = Services.GetRequiredService<Headroom.Web.Training.TrainingService>();
            var session = await training.StartAsync(ExerciseCatalog.Level(ExerciseKind.EqBandId, 1));
            await training.AnswerAsync(new Answer(session.Current.BandIndex));
            training.End();

            var cut = Render<Train>();

            cut.WaitForAssertion(() => Assert.Contains("Trainiere deine Ohren für Front of House", cut.Markup, StringComparison.Ordinal));
            Assert.Contains("Am Pult", cut.Markup, StringComparison.Ordinal);
            Assert.Contains("Level 1 starten", cut.Find("#start-eq-band").TextContent, StringComparison.Ordinal);
            Assert.Contains("3 Bänder · +12 dB · Pink Noise", cut.Markup, StringComparison.Ordinal);
            Assert.Matches(@"\d{1,2}\. \w+\.?, \d{2}:\d{2}", cut.Find(".recent tbody td").TextContent);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous;
        }
    }

    [Fact]
    public async Task Changing_the_language_stores_it_and_reloads()
    {
        var service = Services.GetRequiredService<LanguageService>();
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("train");

        await service.ChangeAsync("de");

        Assert.True(Store.Values.ContainsKey(Languages.StorageKey));
        Assert.Equal("\"de\"", Store.Values[Languages.StorageKey]);
        Assert.EndsWith("/train", navigation.Uri, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("headroom:too-large:200", "too-large", "200")]
    [InlineData("headroom:undecodable:My: song.mp3", "undecodable", "My: song.mp3")]
    [InlineData("QuotaExceededError: storage full", "other", "QuotaExceededError: storage full")]
    public void Track_import_errors_carry_a_code_for_the_page_to_translate(string message, string code, string detail)
    {
        var error = JsTrackLibrary.Parse(message);

        Assert.Equal((code, detail), (error.Code, error.Detail));
    }

    private static string Placeholders(string text) =>
        string.Join(',', Placeholder().Matches(text).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal));

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Headroom.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();

    /// <summary>L["Key"] and L.WithValues("Key"), plus keys in ListenOption records ("Exercise.Original").</summary>
    [GeneratedRegex(@"(?:L\[|WithValues\(|L\[\$?)""([A-Z][A-Za-z]+(?:\.[A-Za-z0-9-]+)+)""")]
    private static partial Regex LiteralKey();
}
