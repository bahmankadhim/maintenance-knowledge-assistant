using System.Text.RegularExpressions;

namespace Mka.Rag;

public static partial class CitationParser
{
    [GeneratedRegex(@"\[(\d+)\]")]
    private static partial Regex CitationRegex();

    // "Leak [3]. Seal [1][3]." with 5 sources -> [1, 3].
    // Numbers outside 1..sourceCount are ignored: the model must not cite a source it was not given.
    public static List<int> Extract(string answer, int sourceCount) =>
        CitationRegex().Matches(answer)
            .Select(m => int.Parse(m.Groups[1].Value))
            .Where(n => n >= 1 && n <= sourceCount)
            .Distinct()
            .Order()
            .ToList();
}