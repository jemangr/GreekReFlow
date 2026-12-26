using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.SoftKeyboard;

namespace GreekFlow.Tests;

/// <summary>A text box typed into with an on-screen keyboard, and GreekReFlow following it.</summary>
public sealed class SoftBox
{
    private readonly TextFollower _follower;
    public string Text { get; private set; }
    public int Caret { get; private set; }

    public SoftBox(ITypingEngine engine, string text = "")
    {
        _follower = new TextFollower(engine);
        Text = text;
        Caret = text.Length;
        Tell();
    }

    /// <summary>Letter by letter; &lt; is Backspace, | a pause.</summary>
    public SoftBox Type(string keys)
    {
        foreach (char key in keys)
        {
            if (key == '|') Apply(_follower.FinishWord());
            else if (key == '<') Replace(1, "");
            else Replace(0, key.ToString());
        }
        return this;
    }

    /// <summary>What a swipe, a suggestion or an autocorrection does: all at once.</summary>
    public SoftBox Replace(int erase, string insert)
    {
        Text = Text[..(Caret - erase)] + insert + Text[Caret..];
        Caret += insert.Length - erase;
        Tell();
        return this;
    }

    public SoftBox Tap(int caret)
    {
        Caret = caret;
        Tell();
        return this;
    }

    private void Tell()
    {
        for (int i = 0; i < 3; i++) // a fix is reported back like any change, and must not cause another
        {
            int start = Math.Max(0, Caret - FieldText.Window), end = Math.Min(Text.Length, Caret + FieldText.Window);
            Fix? fix = _follower.Update(new FieldText(Text[start..Caret], Text[Caret..end], start));
            if (fix == null) return;
            Assert.True(i == 0, "A fix caused another fix");
            Apply(fix);
        }
    }

    private void Apply(Fix? fix)
    {
        if (fix is not var (erase, insert)) return;
        Text = Text[..(Caret - erase)] + insert + Text[Caret..];
        Caret += insert.Length - erase;
    }
}

public class SoftKeyboardGreeklishTests : IClassFixture<ConverterFixture>
{
    private readonly ConverterFixture _fixture;
    public SoftKeyboardGreeklishTests(ConverterFixture fixture) => _fixture = fixture;

    private SoftBox Box(string text = "", bool undo = true) =>
        new SoftBox(new GreeklishTyping(new KeystrokeProcessor(_fixture.Converter) { UndoAndKeepWords = undo }, _fixture.Converter), text);

    [Theory]
    [InlineData("kaneis", "kaneis ", "κάνεις ")] // a space as the last word was being fixed for the pause
    [InlineData("kaneis", "kaneis, ", "κάνεις, ")]
    [InlineData("kaneis", "kaneis", "κάνεις")]
    [InlineData("kali", "kalim", "kalim")]       // or the word goes on
    public void AWordTheKeyboardWritesAgainIsNotDoubled(string typed, string again, string expected) =>
        Assert.Equal(expected, Box().Type(typed + "|").Replace(0, again).Text);

    [Theory]
    [InlineData("Kalimera, ti kaneis? ", "Καλημέρα, τι κάνεις? ")]
    [InlineData("s'agapw ", "σ'αγαπώ ")]
    [InlineData("kalimera\nkalimera\n", "καλημέρα\nκαλημέρα\n")]
    [InlineData("(kalimera) ", "(καλημέρα) ")]
    [InlineData("καλημέρα file ", "καλημέρα φίλε ")]
    [InlineData("kalimera@gmail.com kalimera ", "kalimera@gmail.com καλημέρα ")]
    [InlineData("www.spiti.gr/kalimera spiti ", "www.spiti.gr/kalimera σπίτι ")]
    [InlineData("kalimerr<a ", "καλημέρα ")]
    [InlineData("kalimera😀 ", "καλημέρα😀 ")]
    public void Letters(string typed, string expected) => Assert.Equal(expected, Box().Type(typed).Text);

    [Fact]
    public void SwipedWordsSuggestionsAndCorrections()
    {
        Assert.Equal("καλημέρα φίλε ", Box().Replace(0, "kalimera ").Replace(0, "file ").Text);
        Assert.Equal("καλημέρα φίλε ", Box().Replace(0, "kalimera").Replace(0, " file").Type(" ").Text);
        Assert.Equal("καλημέρα ", Box().Type("kalim").Replace(5, "kalimera ").Text);
        Assert.Equal("Καλημέρα ", Box().Type("kalimera").Replace(8, "Kalimera ").Text);
        Assert.Equal("καλημέρα. Τι ", Box().Type("kalimera ").Replace(1, ". ").Type("Ti ").Text); // double space
    }

    [Fact]
    public void AutocorrectionToEnglishIsNotTrusted()
    {
        Assert.Equal("τι ", Box().Type("ti").Replace(2, "to ").Text);
        Assert.Equal("τι κάνεις ", Box().Type("ti").Replace(1, "o ").Type("kaneis ").Text);
        Assert.Equal("καλημέρα ", Box().Type("kalimrea").Replace(8, "kalimera ").Text); // a real slip, corrected
        Assert.Equal("the ", Box().Type("teh").Replace(2, "he ").Text);
    }

    [Fact]
    public void PastedTextIsLeftAlone() =>
        Assert.Equal("kalimera se olous ti kanete ", Box().Replace(0, "kalimera se olous ti kanete ").Text);

    [Fact]
    public void BackspaceTwicePutsBackWhatWasTyped()
    {
        Assert.Equal("kalimera", Box().Type("kalimera <<").Text);
        Assert.Equal("kalimera ", Box().Type("kalimera << ").Text);
        Assert.Equal("καλημέρ", Box(undo: false).Type("kalimera <<").Text);
    }

    [Fact]
    public void MovingTheCaretIsNotTyping()
    {
        Assert.Equal("kalimera mou ", Box("kalimera mou ").Tap(8).Tap(13).Tap(12).Tap(13).Text);
        Assert.Equal("καλημέρα φίλε", Box().Type("kalimera φίλε").Tap(8).Tap(9).Tap(13).Text);
        Assert.Equal("kali mera", Box("kalimera").Tap(4).Type(" ").Text); // split, not finished
        Assert.Equal("καλημέρα ", Box("kali").Tap(2).Tap(4).Type("mera ").Text); // goes on with an older word
    }

    [Fact]
    public void APauseFinishesTheWord()
    {
        Assert.Equal("καλημέρα", Box().Type("kalimera|").Text);
        Assert.Equal("καλημέρα ", Box().Type("kalimera| ").Text);
        Assert.Equal("καλημέρα, ", Box().Type("kalimera|, ").Text);
        Assert.Equal("καλημέρα ", Box().Type("kali|mera ").Text);
        Assert.Equal("καλημέρα", Box().Type("kali|me|ra|").Text);
        Assert.Equal("hello ", Box().Type("hel|lo| ").Text);
        Assert.Equal("kalimera", Box().Type("kalimera|<").Text);
        Assert.Equal("καλημέρα", Box().Type("kalimera||").Text);
        Assert.Equal("Καλημέρα φίλε μου", Box().Type("Kalimera| file| mou|").Text);
    }

    [Fact]
    public void LongTextsSlideTheWindow()
    {
        string typed = string.Concat(Enumerable.Repeat("kalimera ", 120));
        Assert.Equal(string.Concat(Enumerable.Repeat("καλημέρα ", 120)), Box().Type(typed).Text);
    }

    [Fact]
    public void ASentMessageEmptiesTheBox() =>
        Assert.Equal("καλημέρα ", Box().Type("ti kaneis").Replace(9, "").Type("kalimera ").Text);
}

public class SoftKeyboardLayoutTests : IClassFixture<LayoutFixture>
{
    private static readonly AccentRestorer Accents = AccentRestorer.LoadEmbedded();
    private readonly LayoutFixture _fixture;
    public SoftKeyboardLayoutTests(LayoutFixture fixture) => _fixture = fixture;

    private SoftBox Box(bool undo = true) => new SoftBox(new LayoutTyping(
        new LayoutFixer(_fixture.Lexicon, LayoutTyping.Keyboard) { SwitchKeyboard = false, PasswordBoxesAreKnown = true, UndoAndKeepWords = undo }, Accents));

    [Theory]
    [InlineData("Kalhmera ti kaneiw; ", "Καλημέρα τι κάνεις; ")]
    [InlineData("kal;hm;era ", "καλήμέρα ")] // the accents typed are kept, even a wrong one
    [InlineData("kalhm;era ", "καλημέρα ")]
    [InlineData("ηελλο ", "hello ")]
    [InlineData("Κάνε μεργε στο βρανψη και στείλε μου το λινκ. ", "Κάνε merge στο branch και στείλε μου το link. ")]
    [InlineData("Εμαιλ: ", "Email: ")]
    [InlineData("to sp;iti ", "το σπίτι ")]
    [InlineData("This is a test; yes. ", "This is a test; yes. ")]
    [InlineData("Είναι ωραία; Ναι! ", "Είναι ωραία; Ναι! ")]
    [InlineData("kalhmera@gmail.com ", "kalhmera@gmail.com ")]
    [InlineData("«ηελλο» ", "«hello» ")]
    [InlineData("ηελλο\nηελλο\n", "hello\nhello\n")]
    [InlineData("που πως ", "που πως ")]
    public void Letters(string typed, string expected) => Assert.Equal(expected, Box().Type(typed).Text);

    [Fact]
    public void AutocorrectionIsNotTrusted()
    {
        Assert.Equal("καλημέρα στο ", Box().Type("kalhmera").Replace(8, "Kalimera ").Type("sto ").Text);
        Assert.Equal("hello ", Box().Type("ηελλο").Replace(5, "γέλιο ").Text);
        Assert.Equal("the ", Box().Type("teh").Replace(2, "he ").Text);
    }

    [Fact]
    public void SwipesAndUndo()
    {
        Assert.Equal("καλημέρα στο σπίτι ", Box().Replace(0, "kalhmera ").Replace(0, "sto ").Replace(0, "spiti ").Text);
        Assert.Equal("kalhmera", Box().Type("kalhmera <<").Text);
        Assert.Equal("καλημέρ", Box(undo: false).Type("kalhmera <<").Text);
        Assert.Equal("ηελλο ", Box().Type("ηελλο << ").Text);
    }

    [Fact]
    public void APauseFinishesTheWord()
    {
        Assert.Equal("hello", Box().Type("ηελλο|").Text);
        Assert.Equal("hello there ", Box().Type("ηελ|λο| τηερε| ").Text);
        Assert.Equal("Καλημέρα, τι κάνεις", Box().Type("Kalhmera|, ti| kaneiw|").Text);
    }

    [Theory]
    [InlineData("καλημερα", "καλημέρα")]
    [InlineData("Καλημερα ΚΑΛΗΜΕΡΑ που η hello", "Καλημέρα ΚΑΛΗΜΕΡΑ που η hello")]
    [InlineData("Εχω", "Έχω")]
    public void AccentsComeBack(string text, string expected) => Assert.Equal(expected, Accents.Restore(text));

    [Theory]
    [InlineData("ηελλο ςορλδ", "hello world")]
    [InlineData("kalhmera kosmos", "καλημέρα κόσμος")]
    [InlineData("k;aneiw!", "κάνεις!")]
    public void SelectedTextSwaps(string text, string expected) => Assert.Equal(expected, LayoutTyping.Swap(text, Accents));

    [Fact]
    public void ALayoutWordTheKeyboardWritesAgainIsNotDoubled() =>
        Assert.Equal("καλημέρα στο ", Box().Type("kalhmera sto|").Replace(0, "sto ").Text);

    [Fact]
    public void SelectedTextIsConvertedWhole() => Assert.Equal("Καλημέρα, στείλε μου το link", TextFollower.Convert(
        new LayoutTyping(new LayoutFixer(_fixture.Lexicon, LayoutTyping.Keyboard) { PasswordBoxesAreKnown = true }, Accents), "Kalhmera, steile moy to λινκ"));

    [Theory]
    [InlineData("Καλημέρα,", " ", "", " ")]          // a space typed as the fix was made
    [InlineData("Καλημέρα,t", " ", "", " t")]        // and a letter after it
    [InlineData("Καλημέρα,t", " και εσύ", "και εσύ", " t")]
    [InlineData("Καλημέρα,", "", "", null)]
    [InlineData("Καλημέρα, t", "", "", null)]
    [InlineData("Καλημέρα,", "και εσύ", "και εσύ", null)]
    [InlineData("Καλημέρα,", "κάτι άλλο", "και εσύ", null)]
    public void LettersTypedDuringAFixAreFound(string before, string after, string afterThen, string? typed) =>
        Assert.Equal(typed, new FieldText(before, after).PassedByFix("Καλημέρα,", afterThen)?.Typed);

    [Fact]
    public void LettersTypedDuringAFixAreFoundInALongText()
    {
        string rest = string.Concat(Enumerable.Range(0, 200).Select(n => n + " "))[..FieldText.Window];
        Assert.Equal((0, 1, "x"), new FieldText("ναι", ("x" + rest)[..FieldText.Window]).PassedByFix("ναι", rest));
        Assert.Null(new FieldText("ναι", rest).PassedByFix("ναι", rest));
    }
}
