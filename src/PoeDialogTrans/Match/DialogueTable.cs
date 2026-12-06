using System.Text;
using System.Text.Json;
using PoeDialogTrans.Config;

namespace PoeDialogTrans.Match;

/// <summary>The result of a search in the dialogue table.</summary>
/// <param name="Id">The ID of the row in the game data.</param>
/// <param name="Translation">The official text of the page in the target language, in the form for a male character.</param>
/// <param name="FemaleTranslation">The same text in the form for a female character. It equals <paramref name="Translation"/> when the language has one form only.</param>
/// <param name="Score">The similarity from 0 to 1. An exact match has 1.</param>
public sealed record DialogueMatch(string Id, string Translation, string FemaleTranslation, double Score)
{
    /// <summary>Returns the translation in the form for a female or a male character.</summary>
    public string For(bool female)
    {
        return female ? FemaleTranslation : Translation;
    }
}

/// <summary>The dialogue table of one target language, which maps each English dialog page to its official translation.</summary>
/// <remarks>The translation is a search in the data of the game, not machine translation.</remarks>
public sealed class DialogueTable
{
    // The lowest similarity that is a match. The similarity is 1 minus the edit distance divided by the longer key length.
    private const double MinScore = 0.8;
    // Find calculates the edit distance only for this many pages: those that share the most words with the text.
    private const int CandidateCount = 12;
    // A key with fewer characters gets no page in the table and no match.
    private const int MinKeyLength = 3;

    /// <summary>The newest version of the table file. <c>build.mjs</c> writes it. A file with no version has version 1.</summary>
    public const int CurrentFormat = 2;

    // Key is the normalized English text of the page. WordCount is the number of different words in Key.
    private readonly record struct Page(string Id, string Key, string Translation, string FemaleTranslation, int WordCount);

    private readonly List<Page> pages = [];
    // exact maps a key to the index of its page.
    // byWord maps a word to the indexes of all pages that contain the word.
    private readonly Dictionary<string, int> exact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<int>> byWord = new(StringComparer.Ordinal);

    private DialogueTable(int format, string patch, string target)
    {
        Format = format;
        Patch = patch;
        Target = target;
    }

    /// <summary>The version of the table file. A version below <see cref="CurrentFormat"/> shows a line with two forms as one text with both forms, one after the other.</summary>
    public int Format { get; }

    /// <summary>The game patch version of the data in the table.</summary>
    public string Patch { get; }

    /// <summary>The language code of the translation, for example <c>de</c>.</summary>
    public string Target { get; }

    /// <summary>The number of different English pages in the table.</summary>
    public int PageCount => pages.Count;

    public static string FileNameFor(string language)
    {
        return $"dialogue.en-{language}.json";
    }

    /// <summary>Finds the table file for a language.</summary>
    /// <param name="explicitPath">A path from the command line, or null. When it is not null, the method looks at this path only.</param>
    /// <param name="language">The language code of the translation.</param>
    /// <returns>The path of the file, or null when no file exists.</returns>
    /// <remarks>
    /// The method looks in the config folder first, then in the folder of the exe.
    /// Then it looks for a <c>data</c> folder in the current folder, in the folder of the exe, and in each parent of those two.
    /// </remarks>
    public static string? Locate(string? explicitPath, string language)
    {
        if (explicitPath is not null)
        {
            return File.Exists(explicitPath) ? Path.GetFullPath(explicitPath) : null;
        }

        string fileName = FileNameFor(language);
        foreach (string folder in new[] { AppConfig.Folder, AppContext.BaseDirectory })
        {
            string direct = Path.Combine(folder, fileName);
            if (File.Exists(direct))
            {
                return direct;
            }
        }

        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "data", fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>Loads a table file that <c>build.mjs</c> wrote.</summary>
    /// <param name="path">The path of the table file.</param>
    /// <returns>The table with all pages of the file.</returns>
    public static DialogueTable Load(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(path));
        JsonElement root = document.RootElement;
        string target = root.GetProperty("target").GetString() ?? "de";
        int format = root.TryGetProperty("format", out JsonElement version) && version.TryGetInt32(out int number) ? number : 1;
        var table = new DialogueTable(format, root.GetProperty("patch").GetString() ?? "unknown", target);

        foreach (JsonElement entry in root.GetProperty("entries").EnumerateArray())
        {
            string id = entry.GetProperty("id").GetString() ?? "";
            string[] source = Strings(entry.GetProperty("en"));
            string[] translated = Strings(entry.GetProperty(target));
            // The key "female" is present only when the female form differs from the male form.
            string[] female = entry.TryGetProperty("female", out JsonElement femaleElement) ? Strings(femaleElement) : translated;
            if (translated.Length == 0)
            {
                continue;
            }

            if (female.Length == 0)
            {
                female = translated;
            }

            for (int i = 0; i < source.Length; i++)
            {
                table.Add(id, source[i], PageOf(translated, i, source.Length), PageOf(female, i, source.Length));
            }
        }

        return table;
    }

    /// <summary>Finds the page that matches a text from the text recognition.</summary>
    /// <param name="text">The English text of one dialog page.</param>
    /// <returns>The best page, or null when no page has a similarity of MinScore or more.</returns>
    /// <remarks>
    /// An exact match of the normalized text has the score 1.
    /// If there is no exact match, the method compares the text with the pages that share the most words with it.
    /// </remarks>
    public DialogueMatch? Find(string text)
    {
        string key = Normalize(text);
        if (key.Length < MinKeyLength)
        {
            return null;
        }

        if (exact.TryGetValue(key, out int index))
        {
            return new DialogueMatch(pages[index].Id, pages[index].Translation, pages[index].FemaleTranslation, 1.0);
        }

        string[] words = [.. key.Split(' ').Distinct()];
        var shared = new Dictionary<int, int>();
        foreach (string word in words)
        {
            if (!byWord.TryGetValue(word, out List<int>? postings))
            {
                continue;
            }

            foreach (int page in postings)
            {
                shared[page] = shared.GetValueOrDefault(page) + 1;
            }
        }

        DialogueMatch? best = null;
        // The order is by the share of common words, which costs less than the edit distance.
        IEnumerable<int> candidates = shared
            .OrderByDescending(pair => (double)pair.Value / Math.Max(words.Length, pages[pair.Key].WordCount))
            .Take(CandidateCount)
            .Select(pair => pair.Key);

        foreach (int candidate in candidates)
        {
            Page page = pages[candidate];
            double score = 1.0 - (double)Distance(key, page.Key) / Math.Max(key.Length, page.Key.Length);
            if (score >= MinScore && (best is null || score > best.Score))
            {
                best = new DialogueMatch(page.Id, page.Translation, page.FemaleTranslation, score);
            }
        }

        return best;
    }

    /// <summary>Returns the strings of a JSON array.</summary>
    private static string[] Strings(JsonElement array)
    {
        return [.. array.EnumerateArray().Select(element => element.GetString() ?? "")];
    }

    /// <summary>Returns the translated page for English page <paramref name="index"/>.</summary>
    /// <remarks>
    /// Page N of the English text maps to page N of the translation.
    /// When the page counts differ, each English page maps to the full translation.
    /// </remarks>
    private static string PageOf(string[] translated, int index, int sourceCount)
    {
        return translated.Length == sourceCount ? translated[index] : string.Join(' ', translated);
    }

    private void Add(string id, string source, string translation, string femaleTranslation)
    {
        string key = Normalize(source);
        // Some English pages have more than one translation. The first one in the file wins.
        if (key.Length < MinKeyLength || exact.ContainsKey(key))
        {
            return;
        }

        string[] words = [.. key.Split(' ').Distinct()];
        int index = pages.Count;
        pages.Add(new Page(id, key, translation, femaleTranslation, words.Length));
        exact[key] = index;

        foreach (string word in words)
        {
            if (!byWord.TryGetValue(word, out List<int>? postings))
            {
                postings = [];
                byWord[word] = postings;
            }

            postings.Add(index);
        }
    }

    /// <summary>Returns the letters and digits of a text in lowercase, with one space for each run of other characters.</summary>
    /// <remarks>As a result, case, punctuation, and line breaks do not change a key.</remarks>
    private static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        bool gap = false;

        foreach (char c in text)
        {
            if (!char.IsLetterOrDigit(c))
            {
                gap = true;
                continue;
            }

            if (gap && result.Length > 0)
            {
                result.Append(' ');
            }

            result.Append(char.ToLowerInvariant(c));
            gap = false;
        }

        return result.ToString();
    }

    /// <summary>Returns the Levenshtein distance between two strings.</summary>
    private static int Distance(string a, string b)
    {
        int[] previous = new int[b.Length + 1];
        int[] current = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int substitution = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j], current[j - 1]) + 1);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
