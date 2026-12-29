using System.Text;
using GreekFlow.Core;
using GreekFlow.Core.Layouts;

namespace GreekFlow.Tests;

/// <summary>Newer words, names and brands, in both modes.</summary>
public class DictionaryTests : IClassFixture<ConverterFixture>, IClassFixture<LayoutFixture>
{
    private readonly ConverterFixture _greeklish;
    private readonly LayoutFixture _layout;
    public DictionaryTests(ConverterFixture greeklish, LayoutFixture layout) => (_greeklish, _layout) = (greeklish, layout);

    [Theory]
    [InlineData("koronoios", "κορονοϊός")]
    [InlineData("kryptonomisma", "κρυπτονόμισμα")]
    [InlineData("istotopos", "ιστότοπος")]
    [InlineData("ntaxei", "ντάξει")]
    [InlineData("tespa", "τέσπα")]
    [InlineData("frape", "φραπέ")]
    [InlineData("xaker", "χάκερ")]
    [InlineData("Peiraias", "Πειραιάς")]
    [InlineData("Kallithea", "Καλλιθέα")]
    [InlineData("Marousi", "Μαρούσι")]
    [InlineData("Loukas", "Λουκάς")]
    [InlineData("Natalia", "Ναταλία")]
    [InlineData("Ifigeneia", "Ιφιγένεια")]
    public void NewWordsAndNamesInGreeklish(string typed, string expected) => Assert.Equal(expected, _greeklish.Convert(typed));

    [Theory]
    [InlineData("chatgpt")]
    [InlineData("docker")]
    [InlineData("canva")]
    [InlineData("revolut")]
    [InlineData("skroutz")]
    [InlineData("efood")]
    [InlineData("Firefox")]
    [InlineData("javascript")]
    public void BrandsAndToolsStayAsTyped(string typed) => Assert.Null(_greeklish.Convert(typed));

    [Fact]
    public void NoNewWordIsAnEnglishOneOnTheGreekKeyboard()
    {
        // λινκ would be left as it is instead of becoming "link".
        const string greek = "αβψδεφγηιξκλμνοπρστθωςχυζ", english = "abcdefghijklmnoprstuvwxyz";
        foreach (string word in WordLists.ModernGreek)
        {
            string bare = LayoutLexicon.WithoutAccents(word);
            StringBuilder keys = new StringBuilder();
            foreach (char c in bare) keys.Append(english[greek.IndexOf(c)]);
            Assert.False(_layout.Lexicon.IsCommonEnglishWord(keys.ToString()) || WordLists.EverydayEnglish.Concat(WordLists.ExtraEnglish).Contains(keys.ToString()), word);
        }
    }
}
