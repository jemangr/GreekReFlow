using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.SoftKeyboard;

namespace GreekFlow.Tests;

/// <summary>A text box typed into with GreekReFlow's own keyboard.</summary>
public sealed class OwnBox
{
    private readonly OwnKeyboard _keyboard;
    public string Text { get; set; }
    public int Caret { get; set; }
    public KeyboardLanguage? Switched { get; private set; }

    /// <summary>How the system reports the text before the caret.</summary>
    public Func<string, string> Report { get; set; } = text => text;
    public bool Fast { get; set; }

    public OwnBox(ITypingEngine engine, string text = "")
    {
        _keyboard = new OwnKeyboard(engine);
        Text = text;
        Caret = text.Length;
    }

    /// <summary>&lt; is Backspace, | a pause.</summary>
    public OwnBox Type(string keys)
    {
        foreach (char key in keys)
        {
            string before = Report(Text[..Caret]), after = Text[Caret..];
            KeyEdit edit = key switch
            {
                '<' => _keyboard.Backspace(before, after, Fast),
                '|' => _keyboard.Pause(before, after),
                _ => _keyboard.Type(key, before, after, Fast),
            };
            Text = Text[..(Caret - edit.Delete)] + edit.Insert + Text[Caret..];
            Caret += edit.Insert.Length - edit.Delete;
            Switched = edit.SwitchTo ?? Switched;
        }
        return this;
    }
}

public class OwnKeyboardTests : IClassFixture<ConverterFixture>
{
    private static readonly LayoutLexicon Lexicon = LayoutLexicon.LoadEmbedded();
    private static readonly AccentRestorer Accents = AccentRestorer.LoadEmbedded();
    private readonly GreeklishConverter _converter;

    public OwnKeyboardTests(ConverterFixture fixture) => _converter = fixture.Converter;

    private OwnBox Greeklish(string text = "") => new OwnBox(new GreeklishTyping(new KeystrokeProcessor(_converter), _converter), text);

    private static OwnBox KeyboardFix(string text = "") =>
        new OwnBox(new LayoutTyping(new LayoutFixer(Lexicon, LayoutTyping.Keyboard) { PasswordBoxesAreKnown = true }, Accents), text);

    [Theory]
    [InlineData("Kalimera, ti kaneis; ", "Καλημέρα, τι κάνεις; ")]
    [InlineData("kalimera\nhello ", "καλημέρα\nhello ")]
    [InlineData("kalimera|", "καλημέρα")]
    [InlineData("kalim|era ", "καλημέρα ")]
    [InlineData("kalimera <<", "kalimera")]
    [InlineData("kalimera << ", "kalimera ")]
    [InlineData("kalimara<<<era ", "καλημέρα ")]
    [InlineData("mail@site.gr kai ", "mail@site.gr και ")]
    public void Greeklish_becomes_Greek(string keys, string expected) => Assert.Equal(expected, Greeklish().Type(keys).Text);

    [Fact]
    public void Goes_on_from_text_that_was_there()
    {
        Assert.Equal("Γεια καλημέρα ", Greeklish("Γεια kalimera ").Type("<<a ").Text);
        Assert.Equal("Γεια καλημέρα ", Greeklish("Γεια kali").Type("mera ").Text);
    }

    [Fact]
    public void Starts_over_after_a_tap_elsewhere()
    {
        OwnBox box = Greeklish().Type("kalimera kali");
        box.Caret = 8;
        Assert.Equal("καλημέρα και ναι  kali", box.Type(" kai nai ").Text);
    }

    [Fact]
    public void Starts_over_after_a_message_is_sent()
    {
        OwnBox box = Greeklish().Type("kali");
        box.Text = "";
        box.Caret = 0;
        box.Fast = true;
        Assert.Equal("μέρα ", box.Type("mera ").Text);
    }

    [Fact]
    public void Splitting_a_word_changes_nothing()
    {
        OwnBox box = Greeklish("kalimera");
        box.Caret = 4;
        Assert.Equal("kali mera", box.Type(" ").Text);
    }

    [Fact]
    public void Works_with_the_little_text_the_system_tells()
    {
        OwnBox sentence = Greeklish();
        sentence.Report = text => text[(text.LastIndexOf('.') + 1)..];
        Assert.Equal("Καλημέρα. Τι κάνεις ", sentence.Type("Kalimera. Ti kaneis ").Text);

        OwnBox line = Greeklish();
        line.Report = text => text[(text.LastIndexOf('\n') + 1)..];
        Assert.Equal("Καλημέρα\nτι κάνεις ", line.Type("Kalimera\nti kaneis ").Text);
    }

    [Fact]
    public void Trusts_the_keys_when_the_system_lags_behind()
    {
        OwnBox box = Greeklish("Γεια ");
        box.Type("k");
        box.Fast = true;
        box.Report = text => text[..Math.Max(1, text.Length - 2)];
        Assert.Equal("Γεια καλημέρα τι κάνεις ", box.Type("alimera ti kaneis ").Text);
    }

    [Fact]
    public void Long_texts_keep_working()
    {
        string typed = string.Concat(Enumerable.Repeat("kalimera ti kaneis ", 100));
        Assert.Equal(string.Concat(Enumerable.Repeat("καλημέρα τι κάνεις ", 100)), Greeklish().Type(typed).Text);
    }

    [Fact]
    public void Backspace_deletes_an_emoji_whole()
    {
        OwnBox box = Greeklish("nai 👍🏽");
        box.Type("<");
        // One Backspace, which the system applies to the whole emoji: the box of this test deletes one char instead.
        box.Text = "nai ";
        box.Caret = 4;
        Assert.Equal("nai και ", box.Type("kai ").Text);
    }

    [Theory]
    [InlineData("kalhmera ti kaneiw ", "καλημέρα τι κάνεις ", KeyboardLanguage.Greek)]
    [InlineData("ηελλο ", "hello ", KeyboardLanguage.English)]
    public void Wrong_keyboard_is_fixed_and_changed(string keys, string expected, KeyboardLanguage language)
    {
        OwnBox box = KeyboardFix().Type(keys);
        Assert.Equal(expected, box.Text);
        Assert.Equal(language, box.Switched);
    }

    [Fact]
    public void Keyboard_changes_only_once_the_word_is_over()
    {
        OwnBox box = KeyboardFix().Type("kalhmera|");
        Assert.Equal("καλημέρα", box.Text);
        Assert.Null(box.Switched);
        box.Type(" ");
        Assert.Equal(KeyboardLanguage.Greek, box.Switched);
        Assert.Equal("καλημέρα ", box.Text);
    }

    [Fact]
    public void Slow_typing_keeps_the_keyboard_until_the_word_is_over()
    {
        OwnBox box = KeyboardFix();
        foreach (char key in "kalhmera")
        {
            box.Type(key + "|");
            Assert.Null(box.Switched);
        }
        box.Type(" ");
        Assert.Equal("καλημέρα ", box.Text);
        Assert.Equal(KeyboardLanguage.Greek, box.Switched);
    }

    [Fact]
    public void Packed_words_convert_the_same()
    {
        string path = Path.GetTempFileName();
        try
        {
            PackedWords.Write(path);
            GreeklishConverter packed = GreeklishConverter.LoadPacked(path);
            Assert.Equal(_converter.GreekWordCount, packed.GreekWordCount);
            using StreamReader words = new StreamReader(typeof(PackedWords).Assembly.GetManifestResourceStream("GreekFlow.Core.en.txt")!);
            for (int i = 0; words.ReadLine() is string word; i++)
                if (i % 5 == 0) Assert.Equal(_converter.Convert(word), packed.Convert(word));
            foreach (string word in "kalimera Maria xari savvato thalassa loipon tyxh ftwxos anthrwpwn EYXARISTW 8elw zzzq Athina".Split(' '))
                Assert.Equal(_converter.Convert(word), packed.Convert(word));
        }
        finally { File.Delete(path); }
    }
}
