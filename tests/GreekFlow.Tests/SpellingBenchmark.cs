using System.Globalization;
using System.Text;
using GreekFlow.Core.Spelling;
using Xunit.Abstractions;

namespace GreekFlow.Tests;

/// <summary>
/// Spelling correction on real sentences: how many right words it changes, and how many made-up mistakes it corrects.
/// Needs the Greek treebank (el_gdt-ud-*.conllu) in the folder GREEKFLOW_CORPUS; without it, nothing runs.
/// </summary>
public class SpellingBenchmark : IClassFixture<SpellingFixture>
{
    private readonly SpellingCorrector _corrector;
    private readonly ITestOutputHelper _output;

    public SpellingBenchmark(SpellingFixture fixture, ITestOutputHelper output) => (_corrector, _output) = (fixture.Corrector, output);

    [Fact]
    public void RealSentences()
    {
        string? folder = Environment.GetEnvironmentVariable("GREEKFLOW_CORPUS");
        if (folder == null) return;
        List<string> words = new List<string>();
        foreach (string file in Directory.GetFiles(folder, "el_gdt*.conllu"))
        {
            bool first = true;
            foreach (string line in File.ReadLines(file))
            {
                if (line.Length == 0) { first = true; continue; }
                string[] parts = line.Split('\t');
                if (parts.Length < 5 || parts[0].Contains('-') || parts[3] is "PUNCT" or "_") continue;
                // Names are left alone while typing: a capital in the middle of a sentence.
                if (parts[1].Length > 1 && parts[1].All(c => c is >= '\u0370' and <= '\u03FF') && (first || !char.IsUpper(parts[1][0]))) words.Add(parts[1]);
                first = false;
            }
        }
        if (words.Count == 0) return;

        List<string> changed = words.Select(word => (word, now: _corrector.Correct(word))).Where(x => x.now != null).Select(x => $"{x.word}→{x.now}").ToList();
        _output.WriteLine($"{changed.Count} of {words.Count} words changed: {string.Join(", ", changed)}");
        Assert.True(changed.Count < words.Count / 500);

        Random random = new Random(1);
        string[] sample = words.Where(word => word.Length >= 4 && word.All(char.IsLower) && _corrector.Correct(word) == null).OrderBy(_ => random.Next()).Take(4000).ToArray();
        const string rows = "ςερτυθιοπασδφγηξκλζχψωβνμ";
        (string From, string To)[] sounds = [("η", "ι"), ("ι", "η"), ("υ", "ι"), ("ω", "ο"), ("ο", "ω"), ("ει", "ι"), ("αι", "ε"), ("ή", "ί"), ("ί", "ή"), ("ώ", "ό")];
        Measure("no accent", 0.85, 0.01, Bare);
        Measure("swapped", 0.6, 0.025, word => { int i = random.Next(word.Length - 1); return word[..i] + word[i + 1] + word[i] + word[(i + 2)..]; });
        Measure("doubled", 0.6, 0.025, word => { int i = random.Next(word.Length); return word[..i] + word[i] + word[i..]; });
        Measure("next key", 0.55, 0.04, word =>
        {
            int i = random.Next(word.Length), at = rows.IndexOf(word[i]);
            return at < 0 ? word : word[..i] + rows[at + 1 < rows.Length ? at + 1 : at - 1] + word[(i + 1)..];
        });
        Measure("missing letter", 0.2, 0.05, word => word.Remove(random.Next(word.Length), 1));
        Measure("same sound", 0.45, 0.05, word =>
        {
            (string From, string To)[] fits = sounds.Where(s => word.Contains(s.From)).ToArray();
            if (fits.Length == 0) return word;
            (string from, string to) = fits[random.Next(fits.Length)];
            int i = word.IndexOf(from, StringComparison.Ordinal);
            return word[..i] + to + word[(i + from.Length)..];
        });

        void Measure(string mistake, double atLeast, double wrongAtMost, Func<string, string> make)
        {
            int right = 0, wrong = 0, all = 0;
            List<string> examples = new List<string>();
            foreach (string word in sample)
            {
                string typed = make(word);
                if (typed == word) continue;
                all++;
                string? now = _corrector.Correct(typed);
                if (now == word) right++;
                else if (now != null && wrong++ % 12 == 0) examples.Add($"{word}: {typed}→{now}");
            }
            _output.WriteLine($"{mistake}: {100.0 * right / all:0.0}% corrected, {100.0 * wrong / all:0.0}% corrected wrong, such as {string.Join(", ", examples)}");
            Assert.True(right >= all * atLeast && wrong <= all * wrongAtMost, mistake);
        }
    }

    private static string Bare(string word) =>
        string.Concat(word.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

    /// <summary>The words of film subtitles that aren't in the dictionary: what is changed, to look over. For FrequencyWords' el_50k.txt.</summary>
    [Fact]
    public void Subtitles()
    {
        string? folder = Environment.GetEnvironmentVariable("GREEKFLOW_CORPUS");
        if (folder == null || !File.Exists(Path.Combine(folder, "raw50k.txt"))) return;
        foreach (string line in File.ReadLines(Path.Combine(folder, "raw50k.txt")))
        {
            string[] parts = line.Split(' ');
            if (parts[0].Any(c => "άέήίόύώΐΰ".Contains(c)) && _corrector.Correct(parts[0]) is string now) _output.WriteLine($"{parts[1]} {parts[0]}→{now}");
        }
    }
}
