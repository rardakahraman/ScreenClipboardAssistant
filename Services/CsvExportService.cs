using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

public static partial class CsvExportService
{
    private static readonly JsonDocumentOptions LenientJsonDocOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    public static bool TryParseTableJson(string? rawJson, out TableData? table, out string? error)
    {
        table = null;
        error = null;

        if (string.IsNullOrWhiteSpace(rawJson))
        {
            error = "Boş JSON yanıtı.";
            return false;
        }

        var cleaned = ExtractJsonPayload(rawJson);

        try
        {
            using var doc = JsonDocument.Parse(cleaned, LenientJsonDocOptions);
            return TryParseElement(doc.RootElement, out table, out error);
        }
        catch (JsonException ex)
        {
            error = $"JSON ayrıştırma hatası: {ex.Message}";
            return false;
        }
    }

    private static bool TryParseElement(JsonElement root, out TableData? table, out string? error)
    {
        table = null;
        error = null;

        // Format A: Root JSON Array -> either [{ "Col1": "V1" }, ...] or [["H1", "H2"], ["V1", "V2"]]
        if (root.ValueKind == JsonValueKind.Array)
            return TryParseArrayRoot(root, out table, out error);

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "JSON kökü nesne (object) veya dizi (array) değil.";
            return false;
        }

        // Unwrap common single-table wrapper keys like { "table": { ... } } or { "tables": [ { ... } ] }
        if (!TryGetPropertyIgnoreCase(root, ["headers", "columns", "header", "cols"], out var headersElem) &&
            !TryGetPropertyIgnoreCase(root, ["rows", "data", "records", "items", "values"], out _))
        {
            if (TryGetPropertyIgnoreCase(root, ["table", "result", "sheet", "output"], out var wrappedObj) &&
                wrappedObj.ValueKind == JsonValueKind.Object)
            {
                return TryParseElement(wrappedObj, out table, out error);
            }

            if (TryGetPropertyIgnoreCase(root, ["tables", "sheets"], out var wrappedArr) &&
                wrappedArr.ValueKind == JsonValueKind.Array &&
                wrappedArr.GetArrayLength() > 0)
            {
                return TryParseElement(wrappedArr[0], out table, out error);
            }
        }

        var headers = new List<string>();
        if (TryGetPropertyIgnoreCase(root, ["headers", "columns", "header", "cols"], out headersElem) &&
            headersElem.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in headersElem.EnumerateArray())
                headers.Add(ElementToString(item));
        }

        var rows = new List<IReadOnlyList<string>>();
        var maxCols = headers.Count;

        if (TryGetPropertyIgnoreCase(root, ["rows", "data", "records", "items", "values"], out var rowsElem) &&
            rowsElem.ValueKind == JsonValueKind.Array)
        {
            ParseRowElements(rowsElem, headers, rows, ref maxCols);
        }

        if (headers.Count == 0 && rows.Count == 0)
        {
            error = "JSON içinde tablo verisi (headers/rows) bulunamadı.";
            return false;
        }

        table = NormalizeTable(headers, rows, maxCols);
        return true;
    }

    private static bool TryParseArrayRoot(JsonElement arr, out TableData? table, out string? error)
    {
        table = null;
        error = null;

        if (arr.GetArrayLength() == 0)
        {
            error = "JSON dizisi boş.";
            return false;
        }

        var firstKind = arr[0].ValueKind;
        if (firstKind == JsonValueKind.Object)
        {
            var headers = new List<string>();
            var rows = new List<IReadOnlyList<string>>();
            var maxCols = 0;
            ParseRowElements(arr, headers, rows, ref maxCols);
            if (headers.Count == 0 && rows.Count == 0)
            {
                error = "Nesne dizisinde tablo verisi bulunamadı.";
                return false;
            }
            table = NormalizeTable(headers, rows, maxCols);
            return true;
        }

        if (firstKind == JsonValueKind.Array)
        {
            var headers = new List<string>();
            var rows = new List<IReadOnlyList<string>>();
            var idx = 0;
            var maxCols = 0;
            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Array) continue;
                var cells = item.EnumerateArray().Select(ElementToString).ToList();
                if (cells.Count > maxCols) maxCols = cells.Count;
                if (idx == 0)
                    headers.AddRange(cells);
                else
                    rows.Add(cells);
                idx++;
            }

            if (headers.Count == 0 && rows.Count == 0)
            {
                error = "2B dizide tablo verisi bulunamadı.";
                return false;
            }

            table = NormalizeTable(headers, rows, maxCols);
            return true;
        }

        error = "Desteklenmeyen JSON dizi biçimi.";
        return false;
    }

    private static void ParseRowElements(JsonElement rowsElem, List<string> headers, List<IReadOnlyList<string>> rows, ref int maxCols)
    {
        // Support both string[][] rows and object[] rows (e.g. [{ "Ad": "Ali", "Not": 95 }])
        var hasObjectRows = false;
        foreach (var rowElem in rowsElem.EnumerateArray())
        {
            if (rowElem.ValueKind == JsonValueKind.Object)
            {
                hasObjectRows = true;
                foreach (var prop in rowElem.EnumerateObject())
                {
                    if (!headers.Any(h => h.Equals(prop.Name, StringComparison.OrdinalIgnoreCase)))
                        headers.Add(prop.Name);
                }
            }
        }

        if (headers.Count > maxCols)
            maxCols = headers.Count;

        foreach (var rowElem in rowsElem.EnumerateArray())
        {
            if (rowElem.ValueKind == JsonValueKind.Array)
            {
                var rowCells = new List<string>();
                foreach (var cell in rowElem.EnumerateArray())
                    rowCells.Add(ElementToString(cell));

                if (rowCells.Count > maxCols)
                    maxCols = rowCells.Count;
                rows.Add(rowCells);
            }
            else if (rowElem.ValueKind == JsonValueKind.Object && hasObjectRows)
            {
                var rowCells = new List<string>(headers.Count);
                foreach (var header in headers)
                {
                    if (TryGetPropertyIgnoreCase(rowElem, [header], out var cellElem))
                        rowCells.Add(ElementToString(cellElem));
                    else
                        rowCells.Add(string.Empty);
                }
                if (rowCells.Count > maxCols)
                    maxCols = rowCells.Count;
                rows.Add(rowCells);
            }
        }
    }

    private static TableData NormalizeTable(List<string> headers, List<IReadOnlyList<string>> rows, int maxCols)
    {
        var cols = Math.Max(maxCols, headers.Count);
        while (headers.Count < cols)
            headers.Add($"Sütun {headers.Count + 1}");

        var normalizedRows = new List<IReadOnlyList<string>>(rows.Count);
        foreach (var row in rows)
        {
            if (row.Count == cols)
            {
                normalizedRows.Add(row);
            }
            else
            {
                var padded = new List<string>(cols);
                padded.AddRange(row);
                while (padded.Count < cols)
                    padded.Add(string.Empty);
                normalizedRows.Add(padded);
            }
        }

        return new TableData(headers, normalizedRows);
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string[] candidateNames, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in obj.EnumerateObject())
            {
                foreach (var name in candidateNames)
                {
                    if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = prop.Value;
                        return true;
                    }
                }
            }
        }

        value = default;
        return false;
    }

    public static string ToCsvString(TableData table, string delimiter = ";")
    {
        var sep = string.IsNullOrEmpty(delimiter) ? ";" : delimiter;
        var sb = new StringBuilder();

        if (table.Headers.Count > 0)
            sb.AppendLine(FormatRow(table.Headers, sep));

        foreach (var row in table.Rows)
            sb.AppendLine(FormatRow(row, sep));

        return sb.ToString();
    }

    /// <summary>
    /// Microsoft Excel / Google Sheets hücrelerine doğrudan yapıştırılabilir sekme ayrımlı (TSV) biçim üretir.
    /// </summary>
    public static string ToTsvString(TableData table)
    {
        var sb = new StringBuilder();

        if (table.Headers.Count > 0)
            sb.AppendLine(FormatRow(table.Headers, "\t"));

        foreach (var row in table.Rows)
            sb.AppendLine(FormatRow(row, "\t"));

        return sb.ToString();
    }

    public static void SaveToUtf8BomCsv(TableData table, string filePath, string delimiter = ";")
    {
        var csv = ToCsvString(table, delimiter);
        var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        File.WriteAllText(filePath, csv, utf8WithBom);
    }

    public static string? ExtractFirstCodeBlock(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return null;

        var match = CodeBlockRegex().Match(markdown);
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static string FormatRow(IReadOnlyList<string> cells, string delimiter)
    {
        var escaped = new string[cells.Count];
        for (var i = 0; i < cells.Count; i++)
            escaped[i] = EscapeCsvCell(cells[i], delimiter);

        return string.Join(delimiter, escaped);
    }

    private static string EscapeCsvCell(string? value, string delimiter)
    {
        var text = value ?? string.Empty;
        var mustQuote = text.Contains(delimiter, StringComparison.Ordinal) ||
                        text.Contains('"') ||
                        text.Contains('\n') ||
                        text.Contains('\r');

        if (!mustQuote)
            return text;

        return $"\"{text.Replace("\"", "\"\"")}\"";
    }

    private static string ElementToString(JsonElement elem) => elem.ValueKind switch
    {
        JsonValueKind.String => elem.GetString() ?? string.Empty,
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        _ => elem.GetRawText()
    };

    internal static string ExtractJsonPayload(string rawText)
    {
        var trimmed = rawText.Trim();

        // 1. Prefer content inside a fenced ```json ... ``` or ``` ... ``` block anywhere in the output
        var fenceMatch = CodeBlockRegex().Match(trimmed);
        if (fenceMatch.Success)
        {
            var inner = fenceMatch.Groups[1].Value.Trim();
            if (inner.StartsWith('{') || inner.StartsWith('['))
                return inner;
        }

        // 2. Strip simple leading/trailing fences if partial or missing newline
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var nl = trimmed.IndexOf('\n');
            if (nl >= 0)
            {
                var inner = trimmed[(nl + 1)..];
                var close = inner.LastIndexOf("```", StringComparison.Ordinal);
                trimmed = (close >= 0 ? inner[..close] : inner).Trim();
            }
        }

        // 3. If preamble/epilogue prose surrounds the JSON object/array, isolate outer { ... } or [ ... ]
        if (!trimmed.StartsWith('{') && !trimmed.StartsWith('['))
        {
            var objStart = trimmed.IndexOf('{');
            var arrStart = trimmed.IndexOf('[');
            var start = (objStart, arrStart) switch
            {
                ( >= 0, >= 0) => Math.Min(objStart, arrStart),
                ( >= 0, < 0) => objStart,
                ( < 0, >= 0) => arrStart,
                _ => -1
            };

            if (start >= 0)
            {
                var openChar = trimmed[start];
                var closeChar = openChar == '{' ? '}' : ']';
                var end = trimmed.LastIndexOf(closeChar);
                if (end > start)
                    return trimmed[start..(end + 1)];
            }
        }

        return trimmed;
    }

    [GeneratedRegex(@"```[a-zA-Z0-9_+#.-]*\s*\r?\n([\s\S]*?)```", RegexOptions.Compiled)]
    private static partial Regex CodeBlockRegex();
}
