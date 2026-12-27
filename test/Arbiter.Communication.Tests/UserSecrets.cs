using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Configuration;

namespace Arbiter.Communication.Tests;

/// <summary>
/// Skips tests that require user-secrets when they are not configured.
/// </summary>
internal static class UserSecrets
{
    /// <summary>
    /// The placeholder value in appsettings.json for settings that must be set with user-secrets.
    /// </summary>
    public const string Placeholder = "<user-secrets>";

    /// <summary>
    /// The user-secrets id for the SendGrid and Twilio tests.
    /// </summary>
    public const string TwilioId = "5b92be6b-0be6-43cb-a944-709792dbba38";

    private static readonly Lazy<IConfiguration> _twilioConfiguration = new(() => CreateConfiguration(TwilioId));

    /// <summary>
    /// Gets the configuration for the SendGrid and Twilio tests.
    /// </summary>
    public static IConfiguration TwilioConfiguration => _twilioConfiguration.Value;

    public static bool IsMissing([NotNullWhen(false)] string? value)
        => string.IsNullOrWhiteSpace(value)
        || string.Equals(value.Trim(), Placeholder, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Creates a configuration from appsettings.json, environment variables and the user-secrets <paramref name="userSecretsId"/>.
    /// </summary>
    public static IConfiguration CreateConfiguration(string userSecretsId)
    {
        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .AddUserSecrets(userSecretsId)
            .Build();
    }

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
