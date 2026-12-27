using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Configuration;

namespace Arbiter.OpenTelemetry.Monitor.Tests;

/// <summary>
/// Skips tests that require user-secrets when they are not configured.
/// </summary>
internal static class UserSecrets
{
    /// <summary>
    /// The user-secrets id for this test project.
    /// </summary>
    public const string Id = "ec6100ae-a782-41b2-a6bf-1001173548df";

    /// <summary>
    /// The placeholder value in appsettings.json for settings that must be set with user-secrets.
    /// </summary>
    public const string Placeholder = "<user-secrets>";

    public static bool IsMissing([NotNullWhen(false)] string? value)
        => string.IsNullOrWhiteSpace(value)
        || string.Equals(value.Trim(), Placeholder, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the configuration value for <paramref name="key"/>, or skips the test when it is not configured.
    /// </summary>
    public static string GetSecretOrSkip(this IConfiguration configuration, string key)
    {
        var value = configuration[key];
        Skip.When(IsMissing(value), $"User secret '{key}' is not configured");

        return value;
    }
}
