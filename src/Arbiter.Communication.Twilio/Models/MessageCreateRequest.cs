using System.Globalization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the parameters of a Twilio create message request for sending an SMS.
/// </summary>
/// <remarks>
/// The request is sent as <c>application/x-www-form-urlencoded</c> to the
/// <c>/2010-04-01/Accounts/{AccountSid}/Messages.json</c> endpoint. Either <see cref="From"/> or
/// <see cref="MessagingServiceSid"/> is required.
/// </remarks>
public class MessageCreateRequest
{
    /// <summary>
    /// Gets or sets the recipient's phone number in E.164 format.
    /// </summary>
    public required string To { get; set; }

    /// <summary>
    /// Gets or sets the sender's Twilio phone number in E.164 format, alphanumeric sender ID or short code.
    /// </summary>
    public string? From { get; set; }

    /// <summary>
    /// Gets or sets the SID of the Messaging Service used to send the message.
    /// </summary>
    public string? MessagingServiceSid { get; set; }

    /// <summary>
    /// Gets or sets the text content of the message, up to 1,600 characters.
    /// </summary>
    public required string Body { get; set; }

    /// <summary>
    /// Gets or sets the URL Twilio sends message status callback requests to.
    /// </summary>
    public Uri? StatusCallback { get; set; }

    /// <summary>
    /// Gets or sets the number of seconds, from 1 to 36,000, the message can remain in the outbound queue before it is discarded.
    /// </summary>
    public int? ValidityPeriod { get; set; }

    /// <summary>
    /// Creates the form fields of the request.
    /// </summary>
    /// <returns>The form fields with a value.</returns>
    internal List<KeyValuePair<string, string>> ToFormFields()
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("To", To),
        };

        if (!string.IsNullOrEmpty(From))
            fields.Add(new("From", From));

        if (!string.IsNullOrEmpty(MessagingServiceSid))
            fields.Add(new("MessagingServiceSid", MessagingServiceSid));

        fields.Add(new("Body", Body));

        if (StatusCallback is not null)
            fields.Add(new("StatusCallback", StatusCallback.AbsoluteUri));

        if (ValidityPeriod.HasValue)
            fields.Add(new("ValidityPeriod", ValidityPeriod.Value.ToString(CultureInfo.InvariantCulture)));

        return fields;
    }
}
