namespace Jellyfin.Plugin.SuggestArrHome.Integration;

/// <summary>Payload Home Screen Sections passes to our results handler.</summary>
public class HssPayload
{
    public Guid UserId { get; set; }

    public string? AdditionalData { get; set; }
}
