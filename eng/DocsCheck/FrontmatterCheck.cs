using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace DocsCheck;

/// <summary>
/// Checks a document's YAML frontmatter against the schema for its <c>type</c>, and its type and tags against the
/// vocabulary. Every YAML scalar is read as a string, so a date or <c>okf_version: 0.2</c> stays as written.
/// </summary>
internal sealed class FrontmatterCheck
{
    private readonly Vocabulary _vocabulary;
    private readonly Dictionary<string, JsonSchema> _schemas = new(StringComparer.Ordinal);

    public FrontmatterCheck(Vocabulary vocabulary, string schemas)
    {
        _vocabulary = vocabulary;
        var options = new BuildOptions { SchemaRegistry = new SchemaRegistry() };
        var common = Path.Combine(schemas, "common.schema.json");
        _ = JsonSchema.FromFile(common, options);

        foreach (var type in vocabulary.Types)
        {
            var file = Path.Combine(schemas, $"{type}.schema.json");
            if (!File.Exists(file))
            {
                throw new InvalidOperationException($"The vocabulary lists type '{type}' but {file} does not exist.");
            }

            _schemas[type] = JsonSchema.FromFile(file, options);
        }
    }

    public IEnumerable<Finding> Check(string root, string file)
    {
        var path = Checker.Relative(root, file);
        var lines = File.ReadAllLines(file);
        if (lines.Length == 0 || lines[0] != "---")
        {
            return [new Finding(path, 1, "The document has no YAML frontmatter.")];
        }

        var end = Array.IndexOf(lines, "---", 1);
        if (end < 0)
        {
            return [new Finding(path, 1, "The frontmatter has no closing '---'.")];
        }

        var stream = new YamlStream();
        try
        {
            stream.Load(new StringReader(string.Join('\n', lines[1..end])));
        }
        catch (YamlException e)
        {
            return [new Finding(path, (int)e.Start.Line + 1, $"The frontmatter is not valid YAML: {e.Message}")];
        }

        if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode mapping)
        {
            return [new Finding(path, 1, "The frontmatter is not a YAML mapping.")];
        }

        // Frontmatter starts on line 2 of the file; YamlDotNet counts from 1.
        var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
        var node = ToJson(mapping, "", lineOf, offset: 1);
        return Validate(path, node, lineOf);
    }

    private List<Finding> Validate(string path, JsonObject node, Dictionary<string, int> lineOf)
    {
        int Line(string pointer)
        {
            while (true)
            {
                if (lineOf.TryGetValue(pointer, out var line))
                {
                    return line;
                }

                if (pointer.Length == 0)
                {
                    return 1;
                }

                pointer = pointer[..pointer.LastIndexOf('/')];
            }
        }

        var findings = new List<Finding>();
        var type = node["type"]?.GetValue<string>();
        if (type is null)
        {
            findings.Add(new Finding(path, 1, "The frontmatter has no 'type'."));
            return findings;
        }

        if (!_schemas.TryGetValue(type, out var schema))
        {
            var known = string.Join(", ", _vocabulary.Types.Order(StringComparer.Ordinal));
            findings.Add(new Finding(path, Line("/type"), $"Unknown type '{type}'. Known types: {known}."));
            return findings;
        }

        if (node["tags"] is JsonArray tags)
        {
            for (var i = 0; i < tags.Count; i++)
            {
                if (tags[i] is JsonValue value && value.TryGetValue<string>(out var tag) && !_vocabulary.Tags.Contains(tag))
                {
                    findings.Add(new Finding(path, Line($"/tags/{i}"), $"Unknown tag '{tag}'. Add it to eng/DocsCheck/vocabulary.json first."));
                }
            }
        }

        using var document = JsonDocument.Parse(node.ToJsonString());
        var results = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (results.IsValid)
        {
            return findings;
        }

        var errors = (results.Details ?? [])
            .SelectMany(detail => (detail.Errors ?? new Dictionary<string, string>())
                .Select(error => (
                    Pointer: detail.InstanceLocation.ToString(),
                    Keyword: error.Key,
                    error.Value,
                    Additional: detail.EvaluationPath.ToString().EndsWith("/additionalProperties", StringComparison.Ordinal))))
            .ToList();

        // A failure deep in the frontmatter is reported again by each keyword that wraps it, and when the common
        // schema fails, every property it allowed is reported again as unevaluated. Those echoes hide the cause, so
        // they are shown only when nothing else is wrong. A field that "additionalProperties": false rejects fails
        // against the false schema with no keyword; it is a cause, not an echo.
        static bool Echo((string Pointer, string Keyword, string Value, bool Additional) error) =>
            !error.Additional && (error.Keyword is "" or "unevaluatedProperties" or "properties" or "items" or "$ref" or "allOf");
        if (errors.Any(error => !Echo(error)))
        {
            errors.RemoveAll(Echo);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (pointer, keyword, message, _) in errors)
        {
            var text = keyword switch
            {
                "" => $"'{pointer.TrimStart('/')}' is not a field a {type} document has.",
                "unevaluatedProperties" => null,
                _ => $"{(pointer.Length == 0 ? "frontmatter" : pointer)}: {message}",
            };
            if (text is not null && seen.Add(text))
            {
                findings.Add(new Finding(path, Line(pointer), text));
            }
        }

        if (findings.Count == 0)
        {
            findings.Add(new Finding(path, 1, $"The frontmatter does not match the '{type}' schema."));
        }

        return findings;
    }

    private static JsonNode ToJson(YamlNode node, string pointer, Dictionary<string, int> lineOf, int offset)
    {
        lineOf[pointer] = (int)node.Start.Line + offset;
        switch (node)
        {
            case YamlMappingNode mapping:
                var obj = new JsonObject();
                foreach (var (key, value) in mapping.Children)
                {
                    var name = ((YamlScalarNode)key).Value ?? "";
                    var child = $"{pointer}/{name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal)}";
                    obj[name] = ToJson(value, child, lineOf, offset);
                    lineOf[child] = (int)key.Start.Line + offset;
                }

                return obj;
            case YamlSequenceNode sequence:
                var array = new JsonArray();
                for (var i = 0; i < sequence.Children.Count; i++)
                {
                    array.Add(ToJson(sequence.Children[i], $"{pointer}/{i}", lineOf, offset));
                }

                return array;
            case YamlScalarNode scalar:
                return JsonValue.Create(scalar.Value ?? "");
            default:
                throw new InvalidOperationException($"Unsupported YAML node {node.NodeType}.");
        }
    }

    // Overload kept separate so the top-level result is typed as an object.
    private static JsonObject ToJson(YamlMappingNode mapping, string pointer, Dictionary<string, int> lineOf, int offset) =>
        (JsonObject)ToJson((YamlNode)mapping, pointer, lineOf, offset);
}
