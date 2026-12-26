using System.Text;
using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.SoftKeyboard;

// Makes the files the iPhone build needs from the engine's word lists:
//   words.bin        the big Greek word list as a ready-made index (PackedWords)
//   expected-*.tsv   what the engine makes of thousands of words here, for the test on the iPhone simulator, where text
//                    functions (capitals, accents) come from the system and could differ

if (args.Length < 1) { Console.Error.WriteLine("Usage: words <output folder>"); return 1; }
Directory.CreateDirectory(args[0]);
PackedWords.Write(Path.Combine(args[0], "words.bin"));

GreeklishConverter converter = GreeklishConverter.LoadPacked(Path.Combine(args[0], "words.bin"));
Expected("expected-greeklish.tsv", Greeklish(), () => new GreeklishTyping(new KeystrokeProcessor(converter), converter));

LayoutLexicon lexicon = LayoutLexicon.LoadEmbedded();
AccentRestorer accents = AccentRestorer.LoadEmbedded();
Expected("expected-keyboard.tsv", OtherKeyboard(), () => new LayoutTyping(new LayoutFixer(lexicon, LayoutTyping.Keyboard) { PasswordBoxesAreKnown = true }, accents));
return 0;

void Expected(string name, IEnumerable<string> lines, Func<ITypingEngine> engine)
{
    using StreamWriter writer = new StreamWriter(Path.Combine(args[0], name)) { NewLine = "\n" };
    foreach (string line in lines)
    {
        OwnKeyboard keyboard = new OwnKeyboard(engine());
        string text = "";
        foreach (char c in line)
        {
            KeyEdit edit = keyboard.Type(c, text, "", false);
            text = text[..^edit.Delete] + edit.Insert;
        }
        writer.WriteLine(line + "\t" + text);
    }
}

static IEnumerable<string> Greeklish() => Sentences(word => string.Concat(Bare(word).Select(c =>
    "αa βv γg δd εe ζz ηh θth ιi κk λl μm νn ξks οo πp ρr σs ςs τt υy φf χx ψps ωw".Split(' ').FirstOrDefault(pair => pair[0] == c)?[1..] ?? c.ToString())));

static IEnumerable<string> OtherKeyboard() => Sentences(word => LayoutTyping.Swap(Bare(word), null))
    .Concat(Words("GreekFlow.Core.en.txt", 1500).Chunk(5).Select(words => LayoutTyping.Swap(string.Join(' ', words), null) + " "));

// Lines of five common words each, some with capitals and marks.
static IEnumerable<string> Sentences(Func<string, string> typed)
{
    string[] greek = Words("GreekFlow.Core.el_freq.txt", 6000).Select(typed).ToArray(), english = Words("GreekFlow.Core.en.txt", 1500);
    for (int i = 0; i + 5 <= greek.Length; i += 5)
    {
        string[] words = greek[i..(i + 5)];
        int line = i / 5;
        if (line % 3 == 0) words[2] = english[line];
        if (line % 2 == 0) words[0] = char.ToUpperInvariant(words[0][0]) + words[0][1..];
        if (line % 7 == 0) words[4] = words[4].ToUpperInvariant();
        yield return string.Join(line % 4 == 0 ? ", " : " ", words) + ".!? "[line % 4];
    }
}

static string[] Words(string resource, int count)
{
    using StreamReader reader = new StreamReader(typeof(PackedWords).Assembly.GetManifestResourceStream(resource)!);
    List<string> words = new List<string>();
    while (words.Count < count && reader.ReadLine() is string line)
        if (line.Split(' ')[0] is { Length: > 1 } word && word.All(char.IsLetter)) words.Add(word);
    return words.ToArray();
}

static string Bare(string word) => string.Concat(word.Normalize(NormalizationForm.FormD).Where(char.IsLetter));
