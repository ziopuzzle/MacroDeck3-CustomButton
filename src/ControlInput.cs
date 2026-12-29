using System.Globalization;
using System.Text.Json;

namespace Ziopuzzle.CustomButton;

/// <summary>An interaction with an explicitly enabled XML element, not its containing tile.</summary>
public sealed record ControlInput(string ElementId, string EventName, double? Value = null, double? Level = null, string? DataKey = null, bool? BooleanValue = null, TrackpadValue? Position = null, double? PreviousValue = null, string? TextValue = null, string? PreviousTextValue = null, RepeatedItemInput? RepeatedItem = null)
{
    internal SegmentChoices? Segments { get; init; }
    public string? SegmentId => Segments?.IdAt(Value);
    public string? PreviousSegmentId => Segments?.IdAt(PreviousValue);
}

// The SDK always uses indices. Keep the choice IDs in slot order so a channel update
// arriving between render and input can also be mapped back to the previous choice.
internal sealed class SegmentChoices(string[] ids, bool byId)
{
    public bool ById => byId;

    public int? IndexOf(JsonElement value) => ById && value.ValueKind != JsonValueKind.String
        ? -1 : IndexOf(value.ToString());

    public int? IndexOf(string value)
    {
        if (ById) return Array.IndexOf(ids, value);
        if (value is "" or "—") return -1;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) ? index : null;
    }

    public string IdAt(double? index) =>
        index is { } i && i >= 0 && i < ids.Length && i == Math.Truncate(i) ? ids[(int)i] : "";
}

public sealed record RepeatedItemInput(string RepeatId, string ItemKey, int Index, string Json);

public sealed record TrackpadValue(double X, double Y, double LevelX, double LevelY, string KeyX, string KeyY, double StartX, double StartY, double PreviousX, double PreviousY);
