using System.Text;
using System.Text.RegularExpressions;

static class Chunker
{
    public static IEnumerable<string> Split(string text)
    {
        const int limit = 1500;
        var headings = new SortedDictionary<int, string>();
        var body = new StringBuilder();
        string prefix = "";

        foreach (var block in Regex.Split(text.ReplaceLineEndings("\n"), @"\n[ \t]*\n+|(?m)(?=^#{1,6} )"))
        {
            var paragraph = block.Trim();
            if (paragraph.Length == 0) continue;

            var heading = Regex.Match(paragraph, @"^(#{1,6}) +([^\n]{1,120})(?:\n|$)");
            if (heading.Success)
            {
                if (body.Length > 0) yield return prefix + body;
                body.Clear();
                int level = heading.Groups[1].Length;
                for (int i = level; i <= 6; i++) headings.Remove(i);
                headings[level] = heading.Groups[2].Value;
                prefix = string.Join(" / ", headings.Values) + "\n\n";
                paragraph = paragraph[heading.Length..].Trim();
                if (paragraph.Length == 0) continue;
            }

            if (body.Length > 0 && body.Length + paragraph.Length + 2 > limit)
            {
                yield return prefix + body;
                body.Clear();
            }

            int start = 0;
            while (paragraph.Length - start > limit)
            {
                int end = paragraph.LastIndexOf(' ', start + limit, limit);
                if (end <= start) end = start + limit;
                if (char.IsLowSurrogate(paragraph[end])) end--;
                yield return prefix + paragraph[start..end];
                start = end;
            }
            if (body.Length > 0) body.AppendLine().AppendLine();
            body.Append(paragraph.AsSpan(start).TrimStart());
        }

        if (body.Length > 0) yield return prefix + body;
    }
}
