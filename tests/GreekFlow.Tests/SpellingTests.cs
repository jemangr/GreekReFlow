using System.Diagnostics;
using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.SoftKeyboard;
using GreekFlow.Core.Spelling;
using Xunit.Abstractions;

namespace GreekFlow.Tests;

public sealed class SpellingFixture
{
    public SpellingCorrector Corrector { get; } = SpellingCorrector.LoadEmbedded();
    public LayoutLexicon Lexicon { get; } = LayoutLexicon.LoadEmbedded();
    public AccentRestorer Accents { get; } = AccentRestorer.LoadEmbedded();
}

public class SpellingTests : IClassFixture<SpellingFixture>, IClassFixture<ConverterFixture>
{
    private readonly SpellingFixture _fixture;
    private readonly ConverterFixture _greeklish;
    private readonly ITestOutputHelper _output;
    private readonly List<string> _kept = new List<string>();

    public SpellingTests(SpellingFixture fixture, ConverterFixture greeklish, ITestOutputHelper output) =>
        (_fixture, _greeklish, _output) = (fixture, greeklish, output);

    // ---- One word ----

    [Theory]
    [InlineData("καλημερα", "καλημέρα")]  // no accent
    [InlineData("έιναι", "είναι")]  // on the wrong letter
    [InlineData("μαλλον", "μάλλον")]
    [InlineData("Εχω", "Έχω")]
    [InlineData("καληέμρα", "καλημέρα")]  // swapped
    [InlineData("καλημμέρα", "καλημέρα")] // doubled
    [InlineData("καλιμέρα", "καλημέρα")]  // sounds the same
    [InlineData("πιστεύο", "πιστεύω")]
    [InlineData("κυρα", "κυρά")]          // in the dictionary without its accent, for κυρα-Πόπη
    [InlineData("μικρο", "μικρό")]
    [InlineData("εισε", "είσαι")]
    [InlineData("Εισε", "Είσαι")]
    [InlineData("ερχομε", "έρχομαι")]     // not the rare ερχομέ
    [InlineData("τελια", "τέλεια")]
    [InlineData("ξερο", "ξέρω")]
    [InlineData("παιδεια", "παιδεία")]    // not παιδιά: rarer, but in use
    [InlineData("χαιρει", "χαίρει")]
    [InlineData("καλοσ", "καλός")]        // σ at the end
    [InlineData("συνέβει", "συνέβη")]
    public void Corrects(string typed, string expected) => Assert.Equal(expected, _fixture.Corrector.Correct(typed));

    [Theory]
    [InlineData("καλημέρα")]
    [InlineData("που")]
    [InlineData("μια")]
    [InlineData("δυο")]
    [InlineData("ποιος")]
    [InlineData("ποτε")]       // πότε or ποτέ?
    [InlineData("κτίριό")]     // το κτίριό μας
    [InlineData("διεύθυνσή")]
    [InlineData("ναιιιι")]
    [InlineData("χαχαχα")]
    [InlineData("νοιάζουν")]   // not in the dictionary, but in use
    [InlineData("δώστο")]
    [InlineData("κόφτο")]
    [InlineData("αχαχα")]
    [InlineData("ΚΑΛΗΜΕΡΑ")]
    [InlineData("κλπ")]
    [InlineData("ηελλο")]      // hello
    [InlineData("μεετινγ")]    // meeting
    [InlineData("ξκφγδσ")]
    [InlineData("hello")]
    [InlineData("α")]
    [InlineData("")]
    public void Leaves(string typed) => Assert.Null(_fixture.Corrector.Correct(typed));

    [Fact]
    public void AccentsOnly()
    {
        Assert.Equal("καλημέρα", _fixture.Corrector.Correct("καλημερα", accentsOnly: true));
        Assert.Null(_fixture.Corrector.Correct("καληέμρα", accentsOnly: true));
    }

    [Fact]
    public void IsFast()
    {
        string[] typos = ["καληέμρα", "πιστέβω", "ανακοινώθικαν", "συγκεντρομένος", "ξκφγδσηξκλ"];
        for (int i = 0; i < 300; i++) foreach (string word in typos) _fixture.Corrector.Correct(word);
        Stopwatch watch = Stopwatch.StartNew();
        for (int i = 0; i < 300; i++) foreach (string word in typos) _fixture.Corrector.Correct(word);
        double each = watch.Elapsed.TotalMilliseconds / (300 * typos.Length);
        _output.WriteLine($"{each * 1000:0} µs per misspelled word");
        Assert.True(each < 1, $"{each} ms per word");
    }

    // ---- While typing: < is Backspace, | a pause ----

    private SoftBox Greeklish(string text = "", bool undo = false)
    {
        GreeklishConverter converter = _greeklish.Converter;
        KeystrokeProcessor processor = new KeystrokeProcessor(word => _kept.Contains(word) ? null : converter.Convert(word)) { UndoAndKeepWords = undo };
        SpellingTyping typing = new SpellingTyping(new GreeklishTyping(processor, converter), _fixture.Corrector);
        typing.WordKeptAsTyped += _kept.Add;
        return new SoftBox(typing, text);
    }

    private SoftBox Keyboard(string text = "", bool undo = false)
    {
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, LayoutTyping.Keyboard) { SwitchKeyboard = false, PasswordBoxesAreKnown = true, UndoAndKeepWords = undo };
        SpellingTyping typing = new SpellingTyping(new LayoutTyping(fixer, _fixture.Accents), _fixture.Corrector);
        typing.WordKeptAsTyped += word => { _kept.Add(word); fixer.KeepAsTyped(word); };
        return new SoftBox(typing, text);
    }

    private SoftBox Both(string text = "", bool undo = false)
    {
        GreeklishConverter converter = _greeklish.Converter;
        KeystrokeProcessor processor = new KeystrokeProcessor(word => _kept.Contains(word) ? null : converter.Convert(word)) { UndoAndKeepWords = undo };
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, LayoutTyping.Keyboard) { SwitchKeyboard = false, PasswordBoxesAreKnown = true, UndoAndKeepWords = undo };
        BothTyping both = new BothTyping(new GreeklishTyping(processor, converter), converter, new LayoutTyping(fixer, _fixture.Accents));
        SpellingTyping typing = new SpellingTyping(both, _fixture.Corrector);
        typing.WordKeptAsTyped += word => { _kept.Add(word); fixer.KeepAsTyped(word); };
        return new SoftBox(typing, text);
    }

    public static TheoryData<string, string> Lines => new TheoryData<string, string>
    {
        { "καλημερα, τι θελεισ; ", "καλημέρα, τι θέλεις; " },
        { "Καλημερα. Ειμαι εδω ", "Καλημέρα. Είμαι εδώ " },
        { "μιλησα με τον Παπαδοπουλο ", "μίλησα με τον Παπαδοπουλο " },   // a name
        { "καληέμρα <", "καληέμρα" },                         // one Backspace: as typed
        { "καλημερα,<", "καλημερα" },
        { "καληέμρα < και ", "καληέμρα και " },               // and it stays
        { "καληέμρα < καληέμρα ", "καληέμρα καληέμρα " },     // from then on
        { "καληέμρα <, ", "καλημέρα, " },                     // the Backspace was for the comma
        { "καληέμρα <<<<<μέρα ", "καλημέρα " },
        { "καλημέρα <", "καλημέρα" },                         // nothing to undo: only the space goes
        { "καληέμρα και <", "καλημέρα και" },
        { "καληέμρα <<", "καληέμρ" },
        { "καλημερα\n", "καλημέρα\n" },                       // Enter: only accents
        { "καληέμρα\n", "καληέμρα\n" },
        { "καλημερα|", "καλημέρα" },                          // a pause: only accents
        { "καλημερα|<", "καλημερα" },
        { "καληέμρα|", "καληέμρα" },
        { "καληέμρα| ", "καλημέρα " },                        // but the space finishes the word
        { "καληέμρα| <", "καληέμρα" },
        { "καλημερα| <", "καλημερα" },
        { "καληέμρα <|", "καληέμρα" },                        // put back, then a pause: it stays
        { "καληέμρα <| και ", "καληέμρα και " },
        { "καληέμρα <|, ", "καλημέρα, " },
        { "καληέμρα <|<", "καληέμρ" },
        { "καληέμρα <|<<<<μέρα ", "καλημέρα " },
        { "εχ|ω ", "έχω " },
        { "info@καλημερα.gr ", "info@καλημερα.gr " },
        { "καλημερα.gr ", "καλημέρα.gr " },
        { "#καλημερα ", "#καλημερα " },
        { "Καλησπαιρα κυρα Πόπη εισε εδω? Καλιμερα ", "Καλησπέρα κυρά Πόπη είσαι εδώ? Καλημέρα " },
        { "κυρα-Πόπη ", "κυρα-Πόπη " },
        { "απ' ολα ", "απ' όλα " },
        { "καλημερα😀 ", "καλημέρα😀 " },
    };

    [Theory, MemberData(nameof(Lines))]
    public void InGreeklishMode(string typed, string expected) => Assert.Equal(expected, Greeklish().Type(typed).Text);

    [Theory, MemberData(nameof(Lines))]
    public void InKeyboardMode(string typed, string expected) => Assert.Equal(expected, Keyboard().Type(typed).Text);

    [Theory, MemberData(nameof(Lines))]
    public void WithBoth(string typed, string expected)
    {
        Assert.Equal(expected, Both().Type(typed).Text);
        _kept.Clear();
        Assert.Equal(expected, Both(undo: true).Type(typed).Text);
    }

    [Theory, MemberData(nameof(Lines))]
    public void OnItsOwn(string typed, string expected) =>
        Assert.Equal(expected, new SoftBox(new SpellingTyping(new NoTyping(), _fixture.Corrector)).Type(typed).Text);

    [Theory, MemberData(nameof(Lines))]
    public void WithTheOtherUndoOnToo(string typed, string expected)
    {
        Assert.Equal(expected, Greeklish(undo: true).Type(typed).Text);
        _kept.Clear();
        Assert.Equal(expected, Keyboard(undo: true).Type(typed).Text);
    }

    [Theory]
    [InlineData("kalimera, ti kaneis ", "καλημέρα, τι κάνεις ")]
    [InlineData("hello email@site.com ", "hello email@site.com ")]
    [InlineData("kalhemra ", "καλημέρα ")]          // Greeklish with a mistake
    [InlineData("kalhemra <", "kalhemra")]
    [InlineData("kalhemra <|", "kalhemra")]
    [InlineData("kalhemra <| ti ", "kalhemra τι ")]
    [InlineData("kalhemra <|, ", "καλημέρα, ")]
    [InlineData("kalhemra |<|", "kalhemra")]
    [InlineData("kalhemra| ", "καλημέρα ")]
    [InlineData("kalhemra| <", "kalhemra")]
    [InlineData("kalhemra| < ti ", "kalhemra τι ")]
    [InlineData("kalhemra < ti ", "kalhemra τι ")]
    [InlineData("Euxarsitw ", "Ευχαριστώ ")]
    [InlineData("Kalhemra ", "Καλημέρα ")]
    [InlineData("Kalhemra <", "Kalhemra")]
    [InlineData("kalhemra <, ", "καλημέρα, ")]
    [InlineData("kalimera| mou ", "καλημέρα μου ")]
    public void GreeklishStillWorks(string typed, string expected)
    {
        Assert.Equal(expected, Greeklish().Type(typed).Text);
        _kept.Clear();
        Assert.Equal(expected, Both().Type(typed).Text);
    }

    [Theory]
    [InlineData("kalhmera ti kaneiw ", "καλημέρα τι κάνεις ")]
    [InlineData("kalhm;era sto sp;iti ", "καλημέρα στο σπίτι ")]
    [InlineData("καλημερα ηελλο ", "καλημέρα hello ")]
    [InlineData("καληέμρα kalhmera ", "καλημέρα καλημέρα ")]
    public void KeyboardFixStillWorks(string typed, string expected)
    {
        Assert.Equal(expected, Keyboard().Type(typed).Text);
        Assert.Equal(expected, Both().Type(typed).Text);
    }

    [Theory]
    [InlineData("καλημερα", "καλημερα ", "καλημέρα ")] // the accent was put right for the pause
    [InlineData("καλημερα", "καλημερα", "καλημέρα")]
    [InlineData("kalhemra", "kalhemra ", "καλημέρα ")] // the engine changed it for the pause, the corrector at the space
    [InlineData("kalhemra", "kalhemra, ", "καλημέρα, ")]
    public void AWordTheKeyboardWritesAgainIsNotDoubled(string typed, string again, string expected) =>
        Assert.Equal(expected, Greeklish().Type(typed + "|").Replace(0, again).Text);

    [Fact]
    public void AWordPutBackIsRemembered()
    {
        Greeklish().Type("καληέμρα < και ");
        Assert.Equal(["καληέμρα"], _kept);
        _kept.Clear();
        Greeklish().Type("καληέμρα <<<<<μέρα και "); // corrected by hand instead
        Assert.Empty(_kept);
    }

    [Fact]
    public void ACapitalAfterOlderTextIsAName()
    {
        Assert.Equal("ο κύριος Καληέμρα ", Keyboard("ο κύριος ").Type("Καληέμρα ").Text);
        Assert.Equal("Γεια. Καλημέρα ", Keyboard("Γεια. ").Type("Καληέμρα ").Text);
    }
}
