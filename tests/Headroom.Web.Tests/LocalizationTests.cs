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

        var areas = known.Select(k => k[..k.IndexOf('.', StringComparison.Ordinal)]).ToHashSet();
        var literal = sources.SelectMany(f => KeysIn(File.ReadAllText(f), areas)).ToHashSet();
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

    [Fact]
    public void The_key_collector_sees_every_way_the_code_writes_a_key()
    {
        const string sample = """
            @L["Train.Title"]
            @(cond ? L["Hpf.A"] : L["Hpf.B"])
            L[score.Pulled ? "Ring.ResultPulled" : "Ring.ResultMissed"]
            new(Listen.Original, "original", "1", "Exercise.Original", "Hpf.OriginalDetail")
            Get(l, "Level.Frequency", bands)
            L.WithValues("Exercise.ResultEq", a, b)
            "./js/page.js" "Headroom.Web.Resources.Strings" "Exercise"
            <button @onclick="Training.End">
            """;

        var keys = KeysIn(sample, ["Train", "Training", "Hpf", "Ring", "Exercise", "Level"]);

        Assert.Equal(
            ["Exercise.Original", "Exercise.ResultEq", "Hpf.A", "Hpf.B", "Hpf.OriginalDetail", "Level.Frequency", "Ring.ResultMissed", "Ring.ResultPulled", "Train.Title"],
            keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("de", "en", "de")]
    [InlineData(null, "de", "de")]
    [InlineData("xx", "de", "de")]
    public void A_language_requested_in_the_address_wins_over_the_stored_one(string? requested, string stored, string expected)
    {
        Assert.Equal(expected, Languages.Pick(requested, stored, []).Code);
    }

    [Fact]
    public async Task A_language_the_browser_refuses_to_store_travels_in_the_address()
    {
        Store.Unavailable = true;
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("train?lang=en");

        await Services.GetRequiredService<LanguageService>().ChangeAsync("de");

        Assert.EndsWith("/train?lang=de", navigation.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Switching_during_a_session_asks_first_and_can_be_cancelled()
    {
        GivenListeningSetup();
        await Services.GetRequiredService<Headroom.Web.Training.TrainingService>().StartRingOutAsync(RingOutCatalog.Level(3), track: null);
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("train/ring-out");
        var cut = Render<Headroom.Web.Layout.MainLayout>();

        cut.Find("#language").Change("de");
        Assert.Contains("ends your Ring out session", cut.Find(".language-confirm").TextContent, StringComparison.Ordinal);
        Assert.False(Store.Values.ContainsKey(Languages.StorageKey));

        cut.Find("#language-cancel").Click();
        Assert.Empty(cut.FindAll(".language-confirm"));
        Assert.Equal("en", cut.Find("#language").GetAttribute("value"));

        cut.Find("#language").Change("de");
        cut.Find("#language-confirm").Click();
        Assert.Equal("\"de\"", Store.Values[Languages.StorageKey]);
    }

    [Fact]
    public void Without_a_session_the_switch_reloads_at_once()
    {
        var cut = Render<Headroom.Web.Layout.MainLayout>();

        cut.Find("#language").Change("de");

        Assert.Empty(cut.FindAll(".language-confirm"));
        Assert.Equal("\"de\"", Store.Values[Languages.StorageKey]);
    }

    /// <summary>Every "Area.Name" string literal whose area exists in the resources: keys however the code writes them.</summary>
    private static IEnumerable<string> KeysIn(string source, HashSet<string> areas) =>
        StringLiteralKey().Matches(source)
            .Select(m => m.Groups[1].Value)
            .Where(key => areas.Contains(key[..key.IndexOf('.', StringComparison.Ordinal)]))
            .Distinct();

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

    /// <summary>
    /// A string literal that looks like a key: "Area.Name", "Exercise.eq-band.Name". Not right after "=",
    /// where Razor attributes hold C# expressions (@onclick="Training.End").
    /// </summary>
    [GeneratedRegex(@"(?<!=)""([A-Z][A-Za-z]+(?:\.[A-Za-z0-9-]+)+)""")]
    private static partial Regex StringLiteralKey();
}
