using System.Text.Json.Serialization;

namespace Arbiter.Server;

/// <summary>
/// Represents a named request value, such as a header or cookie.
/// </summary>
public sealed class RequestValue
{
    /// <summary>
    /// Gets or sets the name of the request value.
    /// </summary>
    [JsonPropertyName("key")]
    public string Key { get; set; } = null!;

    /// <summary>
    /// Gets or sets the request value.
    /// </summary>
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Value { get; set; }
}
