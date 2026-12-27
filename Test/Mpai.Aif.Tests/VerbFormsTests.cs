using Mpai.Mmm.Client;
using Xunit;

namespace Mpai.Aif.Tests;

// VERB FORMS (2026-12-26): "while he walks to the library" was not read as walking.
public sealed class VerbFormsTests
{
    [Theory]
    [InlineData("walk", "walks walking walked")]
    [InlineData("go", "goes going went gone")]
    [InlineData("accompany", "accompanies accompanying accompanied")]
    [InlineData("sit", "sits sitting sat")]
    [InlineData("move", "moves moving moved")]
    [InlineData("return", "returns returning returned")]
    [InlineData("watch", "watches watching watched")]
    [InlineData("push", "pushes pushing pushed")]
    [InlineData("pass", "passes passing passed")]
    [InlineData("fix", "fixes fixing fixed")]
    [InlineData("carry", "carries carrying carried")]
    [InlineData("stop", "stops stopping stopped")]
    [InlineData("tie", "ties tying tied")]
    [InlineData("prefer", "prefers preferring preferred")]
    [InlineData("admit", "admits admitting admitted")]
    [InlineData("occur", "occurs occurring occurred")]
    [InlineData("visit", "visits visiting visited")]
    [InlineData("open", "opens opening opened")]
    [InlineData("quit", "quits quitting quit")]
    [InlineData("panic", "panics panicking panicked")]
    [InlineData("travel", "travels traveling traveled travelling travelled")]
    public void EachFormIsDerived(string verb, string forms) => Assert.Equal(forms.Split(' '), Mpai.Pgm.EnglishVerbs.FormsOf(verb));

    [Theory]
    [InlineData("accompany pete while he walks to the library", "Foot")]
    [InlineData("Pete is walking to the library", "Foot")]
    [InlineData("Pete goes to the library", null)]
    [InlineData("Pete drives to the library", "Ride")]
    public void TheMeansIsReadFromAnyForm(string order, string? means)
    {
        var going = new Mpai.Pgm.SentenceReader().Read(order, new(["Anna", "Pete"], "Leo", "Anna"))!.Propositions.Last();
        Assert.Contains("library", going.Object);
        if (going.IsAction) Assert.Equal(means switch { "Foot" => "walk to", "Ride" => "ride to", _ => "go to" }, going.Predicate);
        else Assert.StartsWith("walking", going.Object);       // "Pete is walking to the library" says what Pete does and orders nothing
    }
}
