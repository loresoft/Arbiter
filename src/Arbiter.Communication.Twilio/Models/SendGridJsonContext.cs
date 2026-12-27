using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// The source generated JSON serialization context of the SendGrid models.
/// </summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MailSendRequest))]
[JsonSerializable(typeof(ErrorResponse))]
public partial class SendGridJsonContext : JsonSerializerContext;
