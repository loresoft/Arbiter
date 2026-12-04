using System.Text.Json.Serialization;

namespace Arbiter.Server;

/// <summary>
/// Represents a configuration entry with its resolved value and the provider that supplied it.
/// </summary>
public sealed class ConfigurationEntry
{
    /// <summary>
    /// Gets or sets the configuration key path.
    /// </summary>
    [JsonPropertyName("key")]
    public string Key { get; set; } = null!;

    /// <summary>
    /// Gets or sets the resolved configuration value.
    /// </summary>
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Value { get; set; }

    /// <summary>
    /// Gets or sets the configuration provider that supplied the value.
    /// </summary>
    [JsonPropertyName("provider")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Provider { get; set; }
}
