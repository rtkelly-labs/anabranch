namespace Oxbow.Core;

/// <summary>A problem the user can act on: reported as a message, without a stack trace.</summary>
public sealed class OxbowException(string message) : Exception(message);
