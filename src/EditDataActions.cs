using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;

namespace Ziopuzzle.CustomButton;

// Shared action target syntax. Existing exact top-level names take precedence for compatibility.
internal sealed class DataTarget
{
    internal const string Help = "Use volume, settings.volume or playlist[idx].title. idx reads an integer from the same display data. [0] is first and [-1] is last. Use [\"a.b\"] for a literal name containing dots. Host variable bindings are supported.";
    private readonly record struct Part(string Name, int? BoundIndex = null);
    private readonly List<Part> parts;
    private DataTarget(List<Part> parts) => this.parts = parts;
    internal string RootKey => parts[0].Name;

    internal static DataTarget Parse(string text, IReadOnlyDictionary<string, JsonElement> values)
    {
        if (text.Length == 0 || text.Length > 1024) throw new FormatException("Enter a data target (up to 1024 characters).");
        if (values.ContainsKey(text)) return new([new(text)]);
        var parts = new List<Part>();
        var i = 0;
        void Name()
        {
            var start = i;
            while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '-')) i++;
            if (start == i) throw new FormatException("Expected a data name in the target.");
            parts.Add(new(text[start..i]));
        }
        void Bracket()
        {
            i++;
            if (i < text.Length && text[i] == '"')
            {
                var start = i++;
                while (i < text.Length && text[i] != '"')
                {
                    if (text[i] == '\\') i++;
                    i++;
                }
                if (i >= text.Length) throw new FormatException("Unclosed quoted name in target.");
                parts.Add(new(JsonSerializer.Deserialize<string>(text[start..++i])!));
            }
            else
            {
                var end = text.IndexOf(']', i);
                if (end < 0) throw new FormatException("Expected ] in target.");
                var token = text[i..end].Trim();
                i = end;
                if (int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    parts.Add(new(token));
                else if (parts.Count > 0 && IsIndexName(token))
                    parts.Add(new(token, ReadIndex(values, token)));
                else throw new FormatException("Use an integer or a display data name inside brackets, such as [0] or [idx].");
            }
            if (i >= text.Length || text[i++] != ']') throw new FormatException("Expected ] in target.");
        }
        if (text[0] == '[') Bracket(); else Name();
        while (i < text.Length)
        {
            if (text[i] == '.') { i++; Name(); }
            else if (text[i] == '[') Bracket();
            else throw new FormatException("Use dots for properties and brackets for array indices.");
        }
        DataHub.ValidateName(parts[0].Name);
        return new(parts);
    }
    // A reference can name a key or a dotted property. It cannot contain another
    // bracket, so reading it never evaluates another index or an expression.
    private static bool IsIndexName(string token) => token.Length > 0 && (char.IsAsciiLetter(token[0]) || token[0] == '_')
        && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.');

    private static int ReadIndex(IReadOnlyDictionary<string, JsonElement> values, string name)
    {
        if (!values.TryGetValue(name, out var value))
        {
            if (!name.Contains('.')) throw new FormatException($"Array index '{name}' is missing from the source data.");
            value = Read(values, name);
        }
        var number = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => value.GetString(),
            _ => null
        };
        if (!int.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var index))
            throw new FormatException($"Array index '{name}' must contain an integer.");
        return index;
    }

    private static int Index(Part part, int count)
    {
        int n;
        if (part.BoundIndex is int bound) n = bound;
        else if (!int.TryParse(part.Name, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n))
            throw new FormatException("An array requires an integer index.");
        var index = n < 0 ? (long)count + n : n;
        if (index < 0 || index >= count)
            throw new FormatException($"Array index [{part.Name}] resolved to {n}, outside an array of length {count}. [0] is first and [-1] is last.");
        return (int)index;
    }
    private static JsonNode? Child(JsonNode? node, Part part) => node switch
    {
        JsonArray array => array[Index(part, array.Count)],
        _ when part.BoundIndex != null => throw new FormatException($"[{part.Name}] requires an array."),
        JsonObject obj when obj.ContainsKey(part.Name) => obj[part.Name],
        _ => throw new FormatException($"Target property '{part.Name}' does not exist.")
    };
    internal static JsonElement Read(IReadOnlyDictionary<string, JsonElement> data, string target)
        => Parse(target, data).Read(data);
    internal JsonElement Read(IReadOnlyDictionary<string, JsonElement> data)
    {
        if (!data.TryGetValue(RootKey, out var value)) throw new FormatException($"No display data named '{RootKey}' in the source.");
        if (parts.Count == 1) return value;
        var node = JsonNode.Parse(value.GetRawText());
        foreach (var part in parts.Skip(1)) node = Child(node, part);
        return JsonSerializer.SerializeToElement(node);
    }
    internal bool StillTargets(string text, IReadOnlyDictionary<string, JsonElement> data)
    {
        try { return parts.SequenceEqual(Parse(text, data).parts); }
        catch (FormatException) { return false; } // An index may have disappeared during the variable write.
    }
    internal static void Apply(Dictionary<string, JsonElement> data, string target, string operation, JsonElement value, string insertIndex = "")
        => Parse(target, data).Apply(data, operation, value, insertIndex);
    internal void Apply(Dictionary<string, JsonElement> data, string operation, JsonElement value, string insertIndex = "")
    {
        var key = RootKey;
        if (parts.Count == 1 && operation == "set") { data[key] = value; return; }
        if (!data.TryGetValue(key, out var original)) throw new FormatException($"No live data named '{key}'. Use Set display data from JSON to initialize it.");
        if (parts.Count == 1 && operation == "remove") { data.Remove(key); return; }
        var root = JsonNode.Parse(original.GetRawText());
        var node = root;
        var parentCount = operation == "add" ? parts.Count : parts.Count - 1;
        for (var i = 1; i < parentCount; i++) node = Child(node, parts[i]);
        if (operation == "add")
        {
            if (node is not JsonArray array) throw new FormatException("The target must be an array.");
            var index = array.Count;
            if (insertIndex.Length != 0)
            {
                if (IsIndexName(insertIndex)) index = ReadIndex(data, insertIndex);
                else if (!int.TryParse(insertIndex, NumberStyles.None, CultureInfo.InvariantCulture, out index))
                    throw new FormatException("Enter an integer or a display data name for the insert position.");
                if (index < 0 || index > array.Count)
                    throw new FormatException("Insert position must be between 0 and the array length. Leave empty to append.");
            }
            array.Insert(index, JsonNode.Parse(value.GetRawText()));
        }
        else if (node is JsonObject obj && parts[^1].BoundIndex == null)
        {
            if (operation == "set") obj[parts[^1].Name] = JsonNode.Parse(value.GetRawText());
            else if (!obj.Remove(parts[^1].Name)) throw new FormatException("The property to remove does not exist.");
        }
        else if (node is JsonArray array)
        {
            var index = Index(parts[^1], array.Count);
            if (operation == "set") array[index] = JsonNode.Parse(value.GetRawText());
            else array.RemoveAt(index);
        }
        else if (parts[^1].BoundIndex != null) throw new FormatException($"[{parts[^1].Name}] requires an array.");
        else throw new FormatException("The target parent must be an object or array.");
        data[key] = JsonSerializer.SerializeToElement(root);
    }
    internal static ActionParameter ValueType() => ActionParameter.Choice("valueType",
        [new() { Value = "text", Label = "Text / variable value" }, new() { Value = "json", Label = "JSON (number, boolean, object or array)" }],
        label: "Input format", defaultValue: "text");
    internal static JsonElement Value(ActionExecutionContext context)
    {
        var raw = context.Parameters.GetValueOrDefault("value");
        var text = raw is JsonElement element
            ? element.ValueKind == JsonValueKind.String ? element.GetString() ?? "" : element.ToString()
            : Convert.ToString(raw, CultureInfo.InvariantCulture) ?? "";
        if (text.Length > 16000) throw new FormatException("Value must not exceed 16000 characters.");
        var kind = TransferData.Read(context, "valueType");
        if (kind is "" or "text") return JsonSerializer.SerializeToElement(text);
        if (kind != "json") throw new FormatException("Unknown input format.");
        using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 8 });
        return document.RootElement.Clone();
    }
}

public sealed class EditDisplayDataAction : IActionDefinition
{
    private readonly DataHub hub;
    private readonly string operation;
    private readonly Func<IUserVariableApi?> variables;
    public EditDisplayDataAction(DataHub hub, string operation, Func<IUserVariableApi?>? variables = null)
    {
        this.hub = hub; this.operation = operation; this.variables = variables ?? (() => null);
        if (operation is not ("add" or "remove")) throw new ArgumentException("Unknown edit operation.");
        var parameters = new List<ActionParameter>
        {
            ActionParameter.Text("channel", label: "Channel", defaultValue: "demo", required: true),
            ActionParameter.Text("key", label: operation == "add" ? "Target array" : "Target", required: true, description: DataTarget.Help)
        };
        if (operation == "add")
        {
            parameters.Add(ActionParameter.Text("value", label: "Item to insert"));
            parameters.Add(DataTarget.ValueType());
            parameters.Add(ActionParameter.Text("index", label: "Insert before index (optional)",
                description: "Enter a position or a display data name such as idx. 0 inserts at the beginning. Leave empty to append."));
        }
        else
        {
            parameters.Add(ActionParameter.Autocomplete("variable", label: "Store removed value in variable (optional)",
                optionsSourceId: "macrodeck.user-variables",
                description: "Leave empty to discard. Select an existing writable variable name. Failed writes leave the data intact."));
            parameters.Add(VariableDestination.Scope());
        }
        Parameters = parameters;
    }
    public string Id => operation == "add" ? "add-array-item" : "remove-data-part";
    public LocalizedText Name => operation == "add" ? "Insert array item" : "Remove display value";
    public LocalizedText Description => operation == "add"
        ? "Insert a value into an existing Channel array. Leave the index empty to append."
        : "Remove a Channel value, object property or array item. Optionally save the removed value to a Macro Deck variable.";
    public IReadOnlyList<ActionParameter> Parameters { get; }
    public IActionExecutor CreateExecutor() => new TransferExecutor(async context =>
    {
        if (context.Parameters.ContainsKey("path") || context.Parameters.ContainsKey("selection") || context.Parameters.ContainsKey("sourceWidgetId"))
            throw new FormatException("This action uses the previous experimental settings. Remove and add the action again, then enter the complete target in the single Target field.");
        var channel = TransferData.Read(context, "channel");
        var target = TransferData.Read(context, "key");
        var value = operation == "add" ? DataTarget.Value(context) : JsonSerializer.SerializeToElement<object?>(null);
        var destination = TransferData.Read(context, "variable");
        string? expectedRoot = null;
        DataTarget? removal = null;
        if (operation == "remove" && destination.Length > 0)
        {
            var snapshot = hub.Read(channel);
            removal = DataTarget.Parse(target, snapshot);
            var removed = removal.Read(snapshot);
            expectedRoot = snapshot[removal.RootKey].GetRawText();
            var api = variables() ?? throw new FormatException("The variable service is unavailable.");
            var text = removed.ValueKind switch { JsonValueKind.String => removed.GetString(), JsonValueKind.Null => "", _ => removed.GetRawText() };
            var result = await VariableDestination.Set(api, context, destination, text);
            if (result.Status != UserVariableWriteStatus.Applied)
                throw new FormatException(result.Message ?? $"Variable write failed: {result.Status}. Data was not removed.");
        }
        context.CancellationToken.ThrowIfCancellationRequested();
        hub.Edit(channel, data =>
        {
            // The selected index can change independently of the array during the host write.
            if (removal != null && (!data.TryGetValue(removal.RootKey, out var current)
                || current.GetRawText() != expectedRoot || !removal.StillTargets(target, data)))
                throw new FormatException("Source data changed while writing the variable. The variable was written, but nothing was removed. Retry after other updates finish.");
            (removal ?? DataTarget.Parse(target, data)).Apply(data, operation, value, TransferData.Read(context, "index"));
        });
    });
}
