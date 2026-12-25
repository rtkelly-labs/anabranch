namespace Oxbow.Core.Records;

/// <summary>
/// A change's only identity: three lower-case words joined by underscores, such as <c>bss_int16_columns</c>
/// (decision 2). It names the change's commit subject, its record and every <c>depends_on</c> that needs it.
/// </summary>
public static class Slug
{
    /// <summary>True for <c>^[a-z0-9]+(_[a-z0-9]+){2}$</c>.</summary>
    public static bool IsValid(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = text.Split('_');
        return words.Length == 3 && words.All(word => word.Length > 0 && word.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9')));
    }
}
