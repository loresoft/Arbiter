using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// The source generated JSON serialization context of the Twilio models.
/// </summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MessageResource))]
[JsonSerializable(typeof(TwilioErrorResponse))]
public partial class TwilioJsonContext : JsonSerializerContext;
