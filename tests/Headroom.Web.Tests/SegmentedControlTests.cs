using Bunit;
using Headroom.Web.Components;

namespace Headroom.Web.Tests;

public class SegmentedControlTests : WebTestContext
{
    private static readonly IReadOnlyList<SegmentOption<int>> Options =
        [new(1, "One"), new(2, "Two"), new(3, "Three")];

    [Fact]
    public void Marks_only_the_selected_option_as_pressed()
    {
        var cut = Render<SegmentedControl<int>>(p => p
            .Add(c => c.Label, "Numbers")
            .Add(c => c.Options, Options)
            .Add(c => c.Value, 2));

        var pressed = cut.FindAll("button").Select(b => b.GetAttribute("aria-pressed")).ToList();
        Assert.Equal(["false", "true", "false"], pressed);
        Assert.Equal("Numbers", cut.Find("[role=group]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Clicking_another_option_raises_ValueChanged()
    {
        int? changed = null;
        var cut = Render<SegmentedControl<int>>(p => p
            .Add(c => c.Label, "Numbers")
            .Add(c => c.Options, Options)
            .Add(c => c.Value, 1)
            .Add(c => c.ValueChanged, (int v) => changed = v));

        cut.FindAll("button")[2].Click();

        Assert.Equal(3, changed);
    }

    [Fact]
    public void Clicking_the_selected_option_does_not_raise_ValueChanged()
    {
        var calls = 0;
        var cut = Render<SegmentedControl<int>>(p => p
            .Add(c => c.Label, "Numbers")
            .Add(c => c.Options, Options)
            .Add(c => c.Value, 1)
            .Add(c => c.ValueChanged, (int _) => calls++));

        cut.FindAll("button")[0].Click();

        Assert.Equal(0, calls);
    }
}
