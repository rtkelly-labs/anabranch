using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace DocsCheck;

/// <summary>
/// Checks every relative link in a Markdown file: the target exists inside the repository, and an anchor names a
/// heading in the target. External links are not fetched. Links inside code are not links, so are not checked.
/// </summary>
internal static partial class LinkCheck
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .Build();

    public static IEnumerable<Finding> Check(string root, string file)
    {
        var path = Checker.Relative(root, file);
        var document = Markdown.Parse(File.ReadAllText(file), Pipeline);

        foreach (var link in document.Descendants<LinkInline>())
        {
            var url = link.Url;
            if (string.IsNullOrEmpty(url) || Scheme().IsMatch(url) || url.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            var problem = Problem(root, file, url);
            if (problem is not null)
            {
                yield return new Finding(path, link.Line + 1, problem);
            }
        }
    }

    private static string? Problem(string root, string file, string url)
    {
        var hash = url.IndexOf('#', StringComparison.Ordinal);
        var target = Uri.UnescapeDataString(hash < 0 ? url : url[..hash]);
        var anchor = hash < 0 ? null : url[(hash + 1)..];
        var query = target.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
        {
            target = target[..query];
        }

        var full = target.Length == 0
            ? file
            : Path.GetFullPath(target.StartsWith('/') ? Path.Combine(root, target.TrimStart('/')) : Path.Combine(Path.GetDirectoryName(file)!, target));

        var inside = Path.GetRelativePath(root, full);
        if (inside.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(inside))
        {
            return $"Link '{url}' points outside the repository.";
        }

        if (!File.Exists(full) && !Directory.Exists(full))
        {
            return $"Link '{url}' points to {inside.Replace('\\', '/')}, which does not exist.";
        }

        if (string.IsNullOrEmpty(anchor) || !full.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
        {
            return null;
        }

        return Anchors(full).Contains(Uri.UnescapeDataString(anchor))
            ? null
            : $"Link '{url}' names #{anchor}, which is not a heading in {Checker.Relative(root, full)}.";
    }

    /// <summary>The anchors GitHub gives the headings of a Markdown file.</summary>
    public static HashSet<string> Anchors(string file)
    {
        var document = Markdown.Parse(File.ReadAllText(file), Pipeline);
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            var slug = Slug(PlainText(heading));
            var count = counts.GetValueOrDefault(slug);
            counts[slug] = count + 1;
            anchors.Add(count == 0 ? slug : $"{slug}-{count}");
        }

        return anchors;
    }

    /// <summary>GitHub's heading slug: lower case; letters, digits, '-' and '_' kept; spaces become '-'.</summary>
    public static string Slug(string heading)
    {
        var slug = new StringBuilder(heading.Length);
#pragma warning disable CA1308 // GitHub's anchors are lower case; this is matching, not normalising for comparison.
        foreach (var c in heading.Trim().ToLowerInvariant())
#pragma warning restore CA1308
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_')
            {
                slug.Append(c);
            }
            else if (c == ' ')
            {
                slug.Append('-');
            }
        }

        return slug.ToString();
    }

    private static string PlainText(HeadingBlock heading)
    {
        var text = new StringBuilder();
        foreach (var inline in heading.Inline?.Descendants<Inline>() ?? [])
        {
            switch (inline)
            {
                case LiteralInline literal:
                    text.Append(literal.Content.ToString());
                    break;
                case CodeInline code:
                    text.Append(code.Content);
                    break;
            }
        }

        return text.ToString();
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.-]*:")]
    private static partial Regex Scheme();
}
