using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Configuration;

namespace Arbiter.Messaging.ServiceBus.Tests;

/// <summary>
/// Skips tests that require user-secrets when they are not configured.
/// </summary>
internal static class UserSecrets
{
    /// <summary>
    /// The user-secrets id shared by the messaging test projects.
    /// </summary>
    public const string Id = "a6c8f6a5-2d49-4b1b-a7df-0243c7ed11b7";

    /// <summary>
    /// The placeholder value in appsettings.json for settings that must be set with user-secrets.
    /// </summary>
    public const string Placeholder = "<user-secrets>";

    private static readonly Lazy<IConfiguration> _configuration = new(BuildConfiguration);

    /// <summary>
    /// Gets the configuration built from appsettings.json, user-secrets and environment variables.
    /// </summary>
    public static IConfiguration Configuration => _configuration.Value;

    public static bool IsMissing([NotNullWhen(false)] string? value)
        => string.IsNullOrWhiteSpace(value)
        || string.Equals(value.Trim(), Placeholder, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the connection string for <paramref name="name"/>, or skips the test when it is not configured.
    /// </summary>
    public static string GetConnectionStringOrSkip(this IConfiguration configuration, string name)
    {
        var value = configuration.GetConnectionString(name);
        if (IsMissing(value))
            value = configuration[name];

        Skip.When(IsMissing(value), $"User secret '{name}' is not configured");

        return value;
    }

    private static IConfiguration BuildConfiguration()
    {
        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddUserSecrets(Id)
            .AddEnvironmentVariables()
            .Build();
    }
}
