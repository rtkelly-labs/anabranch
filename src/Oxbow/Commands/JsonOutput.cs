using System.Text;
using System.Text.Json;
using Oxbow.Core.Stack;

namespace Oxbow.Commands;

/// <summary>Writes a command's <c>--json</c> result (decision 17), with Utf8JsonWriter so it stays AOT-safe.</summary>
internal static class JsonOutput
{
    public static void Write(TextWriter output, Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            write(json);
        }

        output.WriteLine(Encoding.UTF8.GetString(stream.ToArray()));
    }

    public static void WriteStringOrNull(this Utf8JsonWriter json, string name, string? value)
    {
        if (value is null)
        {
            json.WriteNull(name);
        }
        else
        {
            json.WriteString(name, value);
        }
    }

    public static void WriteStrings(this Utf8JsonWriter json, string name, IEnumerable<string> values)
    {
        json.WriteStartArray(name);
        foreach (var value in values)
        {
            json.WriteStringValue(value);
        }

        json.WriteEndArray();
    }

    /// <summary>The findings of a check, as <c>oxbow check</c> writes them.</summary>
    public static void WriteFindings(this Utf8JsonWriter json, IEnumerable<Finding> findings)
    {
        json.WriteStartArray("findings");
        foreach (var finding in findings)
        {
            json.WriteStartObject();
            json.WriteString("severity", finding.IsProblem ? "problem" : "notice");
            json.WriteString("code", finding.Code);
            json.WriteStringOrNull("slug", finding.Slug);
            json.WriteStringOrNull("commit", finding.Commit);
            json.WriteString("message", finding.Message);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The first ten characters of a hash, for messages.</summary>
    public static string Short(string sha) => sha.Length > 10 ? sha[..10] : sha;
}
