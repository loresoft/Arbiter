using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents an email address with an optional display name for the SendGrid mail send API.
/// </summary>
public class EmailAddress
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EmailAddress"/> class.
    /// </summary>
    public EmailAddress()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EmailAddress"/> class.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <param name="name">The optional display name.</param>
    [SetsRequiredMembers]
    public EmailAddress(string email, string? name = null)
    {
        Email = email;
        Name = name;
    }

    /// <summary>
    /// Gets or sets the email address.
    /// </summary>
    [JsonPropertyName("email")]
    public required string Email { get; set; }

    /// <summary>
    /// Gets or sets the optional display name.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}
