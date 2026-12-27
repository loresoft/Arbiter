using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the Advanced Suppression Manager (ASM) unsubscribe group settings of a SendGrid email.
/// </summary>
public class Asm
{
    /// <summary>
    /// Gets or sets the ID of the unsubscribe group associated with the email.
    /// </summary>
    [JsonPropertyName("group_id")]
    public int GroupId { get; set; }

    /// <summary>
    /// Gets or sets the IDs of the unsubscribe groups displayed on the unsubscribe preferences page, up to 25.
    /// </summary>
    [JsonPropertyName("groups_to_display")]
    public IList<int>? GroupsToDisplay { get; set; }
}
