using System.ComponentModel.DataAnnotations;

namespace Arbiter.Communication.Sms;

/// <summary>
/// Represents configuration options for SMS delivery, including sender information.
/// </summary>
public class SmsConfiguration
{
    /// <summary>
    /// Represents the configuration name used for SMS-related settings.
    /// </summary>
    public const string ConfigurationName = "Sms";

    /// <summary>
    /// Gets or sets the sender's phone number in E.164 format (e.g., +15554441234).
    /// </summary>
    [Required]
    public string SenderNumber { get; set; } = null!;

    /// <summary>
    /// Gets or sets the user name for authenticating with the SMS delivery service.
    /// </summary>
    /// <remarks>
    /// For Twilio, this is the Account SID when using an Auth Token, or the API Key SID when using an API Key.
    /// </remarks>
    public string? UserName { get; set; }

    /// <summary>
    /// Gets or sets the password for authenticating with the SMS delivery service.
    /// </summary>
    /// <remarks>
    /// For Twilio, this is the Auth Token or API Key Secret.
    /// </remarks>
    public string? Password { get; set; }

    /// <summary>
    /// Gets or sets the service key used to authenticate or identify the service.
    /// </summary>
    /// <remarks>
    /// For Twilio API Key authentication, this is the Account SID. Leave it empty when using an Auth Token.
    /// </remarks>
    public string? ServiceKey { get; set; }
}
