using System.Text.RegularExpressions;

namespace Ziopuzzle.CustomButton;

public sealed record ExpressionChoice(string Group, string Label, string Description, string First, string Tail = "", string? Function = null,
    bool Condition = false, bool Calculation = true, string? OperatorPrefix = null)
{
    public override string ToString() => Group + " · " + Label;
    public bool IsTemplate => Function != null || OperatorPrefix != null;
    public string BeforeOperand => Function != null ? Function + "(" : OperatorPrefix ?? "";
    public string AfterOperand => Function != null ? Tail + ")" : Tail;
    public string Example => BeforeOperand + First + AfterOperand;
}

public static class ExpressionInsertion
{
    public sealed record Result(string Text, int Start, int End);
    public static readonly ExpressionChoice[] Functions =
    [
        new("Numbers", "floor(x)", "Round down to an integer.", "0", Function: "floor"),
        new("Numbers", "ceil(x)", "Round up to an integer.", "0", Function: "ceil"),
        new("Numbers", "trunc(x)", "Discard the fractional part toward zero.", "0", Function: "trunc"),
        new("Numbers", "round(x, digits)", "Round to 0–6 decimal places. The digits argument can be omitted.", "0", ", 0", "round"),
        new("Numbers", "abs(x)", "Absolute value.", "0", Function: "abs"),
        new("Numbers", "min(a, b)", "The smaller of two numbers.", "0", ", 1", "min"),
        new("Numbers", "max(a, b)", "The larger of two numbers.", "0", ", 1", "max"),
        new("Numbers", "clamp(x, low, high)", "Limit a number to the given range.", "0", ", 0, 1", "clamp"),
        new("Numbers", "lerp(a, b, t)", "a + (b-a)*t. Ratio t is not clamped.", "0", ", 1, 0.5", "lerp"),
        new("Numbers", "sqrt(x)", "Square root of a nonnegative number.", "0", Function: "sqrt"),
        new("Numbers", "pow(x, y)", "Raise x to the power y.", "1", ", 2", "pow"),
        new("Numbers", "sin(x)", "Sine; angle is in radians.", "0", Function: "sin"),
        new("Numbers", "cos(x)", "Cosine; angle is in radians.", "0", Function: "cos"),
        new("Strings / arrays", "length(value)", "Number of array items or Unicode text elements (Japanese and emoji supported).", "title", Function: "length", Condition: true),
        new("Strings", "contains(text, search)", "Case-sensitive literal substring match; returns true/false.", "title", ", 'song'", "contains", true),
        new("Strings", "startsWith(text, prefix)", "Case-sensitive prefix match; returns true/false.", "title", ", 'Song'", "startsWith", true),
        new("Strings", "endsWith(text, suffix)", "Case-sensitive suffix match; returns true/false.", "title", ", '.mp3'", "endsWith", true),
        new("Strings", "replace(text, search, replacement)", "Replace all literal matches. Search must not be empty; no regular expressions.", "title", ", 'old', 'new'", "replace", true),
        new("Strings", "substring(text, start, count)", "Cut text using a zero-based Unicode text-element index. Count is optional; oversized ranges are clamped.", "title", ", 0, 20", "substring", true),
        new("Strings", "lower(text)", "Convert to lowercase using invariant rules.", "title", Function: "lower", Condition: true),
        new("Strings", "upper(text)", "Convert to uppercase using invariant rules.", "title", Function: "upper", Condition: true),
        new("Strings", "trim(text)", "Remove surrounding whitespace.", "title", Function: "trim", Condition: true),
        new("Arrays", "split(text, separator)", "Split by a nonempty literal separator; preserve empty items. Returns an array (up to 256 items), usable as Repeat source.", "text", ", ','", "split", true),
        new("Arrays", "join(array, separator)", "Join primitive array values. Null items become empty text.", "rows", ", ', '", "join", true),
        new("Arrays", "at(array, index)", "Get a zero-based item, preserving its type. Out-of-range indices return null.", "rows", ", 0", "at", true),
        new("Arrays", "slice(array, start, count)", "Get a portion of an array. Count is optional; oversized ranges are clamped.", "rows", ", 0, 10", "slice", true),
        new("Data", "number(key, fallback)", "Read a finite number or numeric string; otherwise use fallback. First argument must be a data name.", "value", ", 0", "number", true),
        new("Data", "isNumber(key)", "Test the JSON number type. Returns 1/0 in calculations and true/false in conditions.", "value", Function: "isNumber", Condition: true),
        new("Data", "isNumeric(key)", "Test whether data can be converted to a finite number.", "value", Function: "isNumeric", Condition: true),
        new("Conditions", "type(key)", "Return number, string, boolean, null or missing. Conditions only; compare with a quoted type name.", "value", Function: "type", Condition: true, Calculation: false),
        new("Colors", "mixColor(a, b, t, space)", "Mix colors with t from 0 to 1. Spaces: 'linear-rgb' (default), 'srgb', 'hsv' (shortest), 'hsv+' (increasing hue), 'hsv-' (decreasing hue). Alpha-aware.", "'#ffffff'", ", '#000000', 0.5, 'linear-rgb'", "mixColor"),
        new("Colors", "shiftHue(color, degrees)", "Rotate HSV hue in degrees; wraps at 360.", "'#ffffff'", ", 30", "shiftHue"),
        new("Colors", "setSaturation(color, value)", "Set HSV saturation from 0 to 1; preserve alpha.", "'#ffffff'", ", 0.5", "setSaturation"),
        new("Colors", "scaleSaturation(color, factor)", "Multiply HSV saturation, clamping the result to 0–1.", "'#ffffff'", ", 0.5", "scaleSaturation"),
        new("Colors", "setBrightness(color, value)", "Set HSV value from 0 to 1, not perceived luminance.", "'#ffffff'", ", 0.5", "setBrightness"),
        new("Colors", "scaleBrightness(color, factor)", "Multiply HSV value, clamping the result to 0–1.", "'#ffffff'", ", 0.5", "scaleBrightness"),
        new("Colors", "setAlpha(color, alpha)", "Replace alpha: 0 transparent, 1 opaque. Alpha is the last hex pair.", "'#ffffff'", ", 0.5", "setAlpha")
    ];
    public static readonly ExpressionChoice[] Operators =
    [
        Binary("+", "Add two numbers."),
        Binary("-", "Subtract the right number from the left."),
        Binary("*", "Multiply two numbers."),
        Binary("/", "Divide the left number by the right."),
        Binary("%", "Remainder after division."),
        new("Operators", "+expr", "Convert to a number.", "1", OperatorPrefix: "+"),
        new("Operators", "-expr", "Negate a number.", "1", OperatorPrefix: "-"),
        new("Operators", "(expr)", "Group an expression.", "1", ")", Condition: true, OperatorPrefix: "("),
        Comparison("==", "Equal."), Comparison("!=", "Not equal."),
        Comparison("<", "Less than."), Comparison("<=", "Less than or equal."),
        Comparison(">", "Greater than."), Comparison(">=", "Greater than or equal."),
        Binary("&&", "Logical AND (also written and).", "true", "false", condition: true),
        Binary("||", "Logical OR (also written or).", "true", "false", condition: true),
        new("Operators", "!expr", "Logical NOT (also written not).", "true", Condition: true, Calculation: false, OperatorPrefix: "!")
    ];
    private static ExpressionChoice Comparison(string op, string description) => Binary(op, description, condition: true);
    private static ExpressionChoice Binary(string op, string description, string left = "0", string right = "1", bool condition = false)
        => new("Operators", $"expr {op} expr", description, left, $" {op} {right}", Condition: condition, Calculation: !condition, OperatorPrefix: "");

    public static bool Supports(string attribute, ExpressionChoice choice) => !choice.IsTemplate ||
        !KeyOnly(attribute) && (IsCondition(attribute) ? choice.Condition : choice.Calculation);
    public static bool KeyOnly(string attribute) => attribute is "key" or "keyX" or "keyY" or "followKey" or "averageColorKey";
    public static bool IsCondition(string attribute) => attribute is "when" or "visibleWhen";
    public static bool Available(string attribute) => attribute is not ("id" or "segmentId" or "itemKey" or "itemAlias" or "indexAlias" or "keyAlias" or "averageColorKey" or "averageColorFallback");

    public static Result Insert(string text, int start, int end, string attribute, ExpressionChoice choice)
    {
        (start, end) = (Math.Min(start, end), Math.Max(start, end));
        if (start < 0 || end > text.Length) throw new FormatException("The insertion position is no longer valid.");
        var condition = IsCondition(attribute);
        if (!Supports(attribute, choice)) throw new FormatException("This expression is not supported in this field.");
        var prefix = ""; var suffix = ""; var inCalculation = false;
        var nested = false;
        var first = choice.First;
        if (!condition && !KeyOnly(attribute))
        {
            // Treat a selected complete binding as its contents; never nest template delimiters.
            var selected = text[start..end];
            var wholeBinding = selected.StartsWith("{{") && selected.EndsWith("}}") && selected.IndexOf("}}", StringComparison.Ordinal) == selected.Length - 2;
            if (wholeBinding)
            { start += 2; end -= 2; }
            if (start > 0 && start < text.Length && text[start - 1] == '{' && text[start] == '{')
                throw new FormatException("Place the cursor inside or outside the binding, not between its braces.");
            var open = text.Length == 0 ? -1 : text.LastIndexOf("{{", Math.Max(0, start - 1), StringComparison.Ordinal);
            var lastClose = text.Length == 0 ? -1 : text.LastIndexOf("}}", Math.Max(0, start - 1), StringComparison.Ordinal);
            if (open >= 0 && open > lastClose && start >= open + 2)
            {
                var close = text.IndexOf("}}", open + 2, StringComparison.Ordinal);
                if (close < 0 || end > close) throw new FormatException("Complete the {{...}} binding and select within one binding before inserting.");
                var bodyStart = open + 2;
                while (bodyStart < close && char.IsWhiteSpace(text[bodyStart])) bodyStart++;
                var expression = bodyStart < close && text[bodyStart] == '=';
                inCalculation = expression;
                var contentStart = expression ? bodyStart + 1 : bodyStart;
                var colon = -1; char quote = '\0';
                for (var i = contentStart; i < close; i++)
                {
                    if (i == start && quote != '\0') throw new FormatException("Select the complete quoted argument, or place the cursor outside the quoted string.");
                    var c = text[i];
                    if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; }
                    else if (c is '\'' or '"') quote = c;
                    else if (c == ':') { colon = i; break; }
                }
                if (wholeBinding && colon >= 0) end = colon;
                if (colon >= 0 && (start > colon || end > colon)) throw new FormatException("Insert before the format suffix, not inside it.");
                if (!expression)
                {
                    // A direct binding has one data name. Replace it, or wrap it in a function.
                    start = bodyStart; end = colon >= 0 ? colon : close;
                    if (choice.IsTemplate)
                    {
                        first = text[start..end].Trim(); if (first.Length == 0) first = choice.First;
                        if (first.Contains('-')) throw new FormatException("A hyphenated data name cannot be wrapped in a calculation. Rename the key first.");
                        prefix = "= ";
                    }
                }
                else
                {
                    start = Math.Max(start, contentStart);
                    end = Math.Max(end, start);
                    if (choice.IsTemplate && end > start) first = text[start..end].Trim();
                    nested = !string.IsNullOrWhiteSpace(text[contentStart..start]) || !string.IsNullOrWhiteSpace(text[end..(colon >= 0 ? colon : close)]);
                }
            }
            else
            {
                if (text[start..end].Contains("{{") || text[start..end].Contains("}}"))
                    throw new FormatException("Select one complete binding or text outside bindings.");
                prefix = choice.IsTemplate ? "{{= " : "{{"; suffix = "}}";
                if (choice.IsTemplate && end > start) first = text[start..end].Trim();
            }
        }
        else if (choice.IsTemplate)
        {
            if (end > start) first = text[start..end].Trim();
            nested = !string.IsNullOrWhiteSpace(text[..start]) || !string.IsNullOrWhiteSpace(text[end..]);
        }
        if (!choice.IsTemplate)
        {
            // Hyphens are valid direct keys but mean subtraction inside calculations.
            if (inCalculation && !Regex.IsMatch(first, @"^[A-Za-z_][A-Za-z0-9_.]*$"))
                throw new FormatException("This data name cannot be used in a calculation. Use a direct binding or rename the key.");
        }
        if (choice.OperatorPrefix != null && nested && choice.OperatorPrefix != "(")
        { prefix += "("; suffix = ")" + suffix; }
        prefix += choice.BeforeOperand;
        var tail = choice.AfterOperand;
        if (choice.OperatorPrefix != null && choice.OperatorPrefix != "(" && HasOuterOperator(first, condition))
        { prefix += "("; tail = ")" + tail; }
        var inserted = prefix + first + tail + suffix;
        var result = text[..start] + inserted + text[end..];
        var cursor = start + prefix.Length;
        return choice.IsTemplate ? new(result, cursor, cursor + first.Length) : new(result, cursor + first.Length, cursor + first.Length);
    }

    // Parenthesize compound operands without turning scalar condition operands into truth values.
    private static bool HasOuterOperator(string operand, bool condition)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = 0; i < operand.Length; i++)
        {
            char c = operand[i];
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                else if (!condition && c == '\\') i++;
            }
            else if (c is '\'' or '"') quote = c;
            else if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (depth == 0 && (condition ? "<>=!&|".Contains(c) : "+-*/%".Contains(c))) return true;
            else if (condition && depth == 0 && (char.IsAsciiLetter(c) || c == '_'))
            {
                var start = i;
                while (i + 1 < operand.Length && (char.IsAsciiLetterOrDigit(operand[i + 1]) || operand[i + 1] is '_' or '.' or '-')) i++;
                if (operand[start..(i + 1)] is "not" or "and" or "or") return true;
            }
        }
        return false;
    }
}
