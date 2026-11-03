namespace DocsCheck;

/// <summary>Runs every document check over a repository.</summary>
internal static class Checker
{
    private static readonly string[] RootFiles = ["README.md", "AGENTS.md"];

    /// <param name="root">The repository root.</param>
    /// <param name="rules">The directory holding <c>vocabulary.json</c> and <c>schemas/</c>.</param>
    public static List<Finding> Check(string root, string rules)
    {
        var vocabulary = Vocabulary.Load(Path.Combine(rules, "vocabulary.json"));
        var frontmatter = new FrontmatterCheck(vocabulary, Path.Combine(rules, "schemas"));
        var findings = new List<Finding>();

        foreach (var file in Documents(root))
        {
            findings.AddRange(frontmatter.Check(root, file));
        }

        foreach (var file in LinkedFiles(root))
        {
            findings.AddRange(LinkCheck.Check(root, file));
        }

        return findings;
    }

    /// <summary>Every Markdown file in the docs bundle.</summary>
    public static IEnumerable<string> Documents(string root)
    {
        var docs = Path.Combine(root, "docs");
        return Directory.Exists(docs)
            ? Directory.EnumerateFiles(docs, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            : [];
    }

    /// <summary>Every Markdown file whose links are checked: the bundle, plus the root and .github files.</summary>
    public static IEnumerable<string> LinkedFiles(string root)
    {
        var extra = RootFiles
            .Select(name => Path.Combine(root, name))
            .Where(File.Exists);
        var github = Path.Combine(root, ".github");
        var githubFiles = Directory.Exists(github)
            ? Directory.EnumerateFiles(github, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            : Enumerable.Empty<string>();
        return extra.Concat(githubFiles).Concat(Documents(root));
    }

    public static string Relative(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');
}
