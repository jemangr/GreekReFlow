using GreekFlow.Core;

namespace GreekFlow.Tests;

/// <summary>Greeklish mode leaves passwords, e-mail and web addresses and codes as typed, as the README says.</summary>
public class ProtectionTests : IClassFixture<ConverterFixture>
{
    private readonly GreeklishConverter _converter;

    public ProtectionTests(ConverterFixture fixture) => _converter = fixture.Converter;

    /// <summary>What the box holds after these keys: \n Enter, \t Tab, \b Backspace.</summary>
    private string Type(string keys, bool maybePassword = false, bool questionMark = false)
    {
        KeystrokeProcessor processor = new KeystrokeProcessor(_converter) { MaybePasswordBox = maybePassword, GreekQuestionMark = questionMark };
        string screen = "";
        foreach (char c in keys)
        {
            KeyPress key = c switch
            {
                ' ' => new KeyPress(KeyType.Space, ' '),
                '\n' => new KeyPress(KeyType.Enter),
                '\b' => new KeyPress(KeyType.Backspace),
                '.' or ',' or ';' or ':' or '?' or '!' or '/' or '<' or '>' => new KeyPress(KeyType.Punctuation, c),
                _ when char.IsAsciiLetterOrDigit(c) => new KeyPress(KeyType.WordChar, c),
                _ => new KeyPress(KeyType.WordEnd, c),
            };
            KeyAction action = processor.Process(key);
            if (!action.Swallow)
            {
                screen = c == '\b' ? screen[..^1] : screen + c;
                continue;
            }
            Assert.True(action.Backspaces <= screen.Length, $"erases more than there is: {keys}");
            screen = screen[..^action.Backspaces] + action.Text;
            if (action.PressEnter) screen += '\n';
            if (action.ReplayKey) screen += c;
        }
        return screen;
    }

    [Theory]
    [InlineData("giannis@gmail.com ")]
    [InlineData("giorgos.papadopoulos@gmail.com ")]
    [InlineData("giorgos.papadopoulos@gmail.com\n")]
    [InlineData("maria_k ")]
    [InlineData("www.skroutz.gr ")]
    [InlineData("skroutz.gr ")]
    [InlineData("skroutz.gr\n")]
    [InlineData("skroutz.gr/kala/nai.html ")]
    [InlineData("https://www.kathimerini.gr/politiki ")]
    [InlineData(@"C:\Users\Giannis ")]
    [InlineData("cd /var/log ")]
    [InlineData("ergasia.pdf ")]
    [InlineData("@giorgos ")]
    public void AddressesStayAsTyped(string typed) => Assert.Equal(typed, Type(typed));

    [Theory]
    [InlineData("e.g. nai ", "e.g. ναι ")]
    [InlineData("i.e. nai ", "i.e. ναι ")]
    [InlineData("u.s.a. ", "u.s.a. ")]
    [InlineData("p.x. nai ", "π.χ. ναι ")]
    [InlineData("se 3h ", "σε 3h ")]
    [InlineData("8elw 10km ", "θέλω 10km ")]
    [InlineData("8a ", "θα ")]
    [InlineData("git commit -m ", "git commit -m ")]
    [InlineData("ls -la ", "ls -la ")]
    [InlineData("-nai ", "-ναι ")]
    [InlineData("- nai ", "- ναι ")]
    public void AbbreviationsMeasuresAndOptionsStayAsTyped(string typed, string expected) => Assert.Equal(expected, Type(typed));

    [Theory]
    [InlineData("tis polis ", "της πόλης ")]
    [InlineData("tis gynaikes ", "τις γυναίκες ")]
    [InlineData("ton paidion ", "των παιδιών ")]
    [InlineData("ton kairo ", "τον καιρό ")]
    [InlineData("i nixtes\n", "οι νύχτες\n")]
    [InlineData("tis polis \b\b", "της polis")] // undo puts back only the last word
    public void TheNextWordDecides(string typed, string expected) => Assert.Equal(expected, Type(typed));

    [Fact]
    public void KeptWordsWithDigitsAreNotWrittenDown()
    {
        Assert.True(UserListFile.MayStore("nai"));
        Assert.False(UserListFile.MayStore("8elw"));
    }

    [Theory]
    [InlineData("Kalimera123 ")]
    [InlineData("giannis85 ")]
    [InlineData("Xk9mPq2 ")]
    [InlineData("dragon88! ")]
    [InlineData("SUMMER20 ")]
    [InlineData("GR1601101250 ")]
    [InlineData("CrossFit ")]
    public void CodesAndUserNamesStayAsTyped(string typed) => Assert.Equal(typed, Type(typed));

    [Theory]
    [InlineData("8elw ka8e mera ", "θέλω κάθε μέρα ")]
    [InlineData("nai/oxi ", "ναι/όχι ")]
    [InlineData("kala.nai ", "καλά.ναι ")]
    [InlineData("kalimera. ti kaneis; ", "καλημέρα. τι κάνεις; ")]
    [InlineData("steile sto giannis@mail.gr simera ", "στείλε στο giannis@mail.gr σήμερα ")]
    [InlineData("nai\n", "ναι\n")]
    [InlineData("s'agapw poly ", "σ'αγαπώ πολύ ")]
    public void TextIsStillConverted(string typed, string expected) => Assert.Equal(expected, Type(typed));

    [Theory]
    [InlineData("giannis\t")]
    [InlineData("kalimera!\t")]
    public void ALoneWordBeforeTabStaysAsTyped(string typed) => Assert.Equal(typed, Type(typed));

    [Theory]
    [InlineData("kalimera\n")]
    [InlineData("kalimera!nai\n")]
    [InlineData("kalimera!nai")]
    [InlineData("s'agapw\n")]
    [InlineData("kala,\bnai\n")]
    public void InABoxThatMayBeForAPasswordNothingChangesBeforeASpace(string typed) =>
        Assert.Equal(typed.Replace(",\b", ""), Type(typed, maybePassword: true));

    [Theory]
    [InlineData("kalimera! ti kaneis\n", "καλημέρα! τι κάνεις\n")]
    [InlineData("kalimera ", "καλημέρα ")]
    [InlineData("nai?oxi? nai ", "ναι;όχι; ναι ")]
    [InlineData("s'agapw! ", "σ'αγαπώ! ")]
    [InlineData("giannis@mail.gr ", "giannis@mail.gr ")]
    public void ASpaceShowsItIsText(string typed, string expected) => Assert.Equal(expected, Type(typed, maybePassword: true, questionMark: true));

    [Fact]
    public void AfterEnterAPasswordPromptMayFollow() =>
        Assert.Equal("ένα δύο\nkalimera\n", Type("ena dyo\nkalimera\n", maybePassword: true));

    [Fact]
    public void WhatWasDeletedIsNotPutBack() => Assert.Equal("καλά@", Type("kala.\b@"));
}
