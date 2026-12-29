using GreekFlow.Core;
using GreekFlow.Core.SoftKeyboard;

namespace GreekFlow.Tests;

/// <summary>"tis" is τις or της: the words around it tell.</summary>
public class ContextTests : IClassFixture<ConverterFixture>
{
    private readonly GreeklishConverter _converter;
    public ContextTests(ConverterFixture fixture) => _converter = fixture.Converter;

    private SoftBox Box(bool undo = true) =>
        new SoftBox(new GreeklishTyping(new KeystrokeProcessor(_converter) { UndoAndKeepWords = undo }, _converter));

    [Theory]
    [InlineData("tis polis ", "της πόλης ")]
    [InlineData("tis gynaikes ", "τις γυναίκες ")]
    [InlineData("tis gynaikas.", "της γυναίκας.")]
    [InlineData("ton paidion ", "των παιδιών ")]
    [InlineData("ton kairo ", "τον καιρό ")]
    [InlineData("i nixtes ", "οι νύχτες ")]
    [InlineData("ti ora einai ", "τι ώρα είναι ")]
    [InlineData("Tis polis ", "Της πόλης ")]
    [InlineData("tis polis\n", "της πόλης\n")]      // Enter ends the word that tells
    [InlineData("i nixtes| ", "οι νύχτες ")]        // and so does a pause
    [InlineData("tis pol|is ", "της πόλης ")]       // a pause in the middle of it
    public void TheNextWordDecides(string typed, string expected) => Assert.Equal(expected, Box().Type(typed).Text);

    [Theory]
    [InlineData("ths polis tis ", "της πόλης ")]
    [InlineData("tis files ", "τις φίλες ")]
    public void SpelledOutWordsStay(string typed, string expected) => Assert.StartsWith(expected, Box().Type(typed).Text);

    [Fact]
    public void TypedAgainItIsMeantAsSpelled()
    {
        // The user deletes what was chosen and types it again: no second guess.
        SoftBox box = Box(undo: false).Type("tis polis ");
        Assert.Equal("της πόλης ", box.Text);
        Assert.Equal("τις πόλης ", box.Type(new string('<', box.Text.Length) + "tis polis ").Text);
    }

    [Fact]
    public void UndoStillPutsBackOnlyTheLastWord() =>
        Assert.Equal("της polis", Box().Type("tis polis <<").Text);

    [Fact]
    public void SomeoneWhoWritesHAndWMeansWhatTheySpell()
    {
        WordContext context = new WordContext();
        Assert.Equal("της", context.Choose("tis", "", "πόλης"));
        Assert.Null(context.Choose("ths", "", "πόλης"));
        string? unclear = null;
        foreach (string before in new[] { "λέει", "όλα", "είναι", "μετά", "δύο", "μέσα", "κάτω" })
            if (context.Choose("tis", before, null) == "της") unclear = before;
        Assert.NotNull(unclear);
        for (int i = 0; i < 3; i++) context.Follow("kalhmera", "καλημέρα");
        Assert.Equal("τις", context.Choose("tis", "", null));
    }

    [Fact]
    public void OnlyASpaceKeepsWordsTogether() => Assert.Equal("τι; πόλης ", Box().Type("ti; polis ").Text);
}
