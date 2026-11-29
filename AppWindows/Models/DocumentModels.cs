using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;

namespace Kho_Học_Liệu.Models;

public sealed class Document
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("is_dir")]
    public bool IsDir { get; set; }

    [JsonPropertyName("mtime")]
    public double Mtime { get; set; }

    [JsonPropertyName("ctime")]
    public double Ctime { get; set; }

    [JsonPropertyName("size")]
    public long? Size { get; set; }

    [JsonIgnore]
    public string Extension => IsDir ? string.Empty : System.IO.Path.GetExtension(Name).ToLowerInvariant();

    [JsonIgnore]
    public string FormattedDate
    {
        get
        {
            var ts = Mtime > 0 ? Mtime : Ctime;
            if (ts <= 0)
            {
                return string.Empty;
            }

            var dt = DateTimeOffset.FromUnixTimeSeconds((long)ts).ToLocalTime();
            return dt.ToString("dd/MM/yyyy HH:mm");
        }
    }

    [JsonIgnore]
    public string FormattedSize
    {
        get
        {
            if (IsDir || !Size.HasValue)
            {
                return string.Empty;
            }

            double bytes = Size.Value;
            if (bytes < 1024)
            {
                return $"{bytes:0} B";
            }
            if (bytes < 1024 * 1024)
            {
                return $"{bytes / 1024.0:0.#} KB";
            }

            return $"{bytes / (1024.0 * 1024.0):0.##} MB";
        }
    }

    [JsonIgnore]
    public string IconGlyph => Extension switch
    {
        "" when IsDir => "\uE8B7",
        ".pdf" => "\uEA90",
        ".doc" or ".docx" => "\uE8A5",
        ".ppt" or ".pptx" => "\uE8A1",
        _ => "\uE7C3"
    };

    [JsonIgnore]
    public string IconColorHex => Extension switch
    {
        "" when IsDir => "#F3C14B",
        ".pdf" => "#DC2626",
        ".doc" or ".docx" => "#185ABD",
        _ => "#94A3B8"
    };
}

public sealed class FileListResponse
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("entries")]
    public List<Document> Entries { get; set; } = new();
}

public sealed class HighlightEntry
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("subject")]
    public string Subject { get; set; } = string.Empty;

    [JsonPropertyName("mtime")]
    public double Mtime { get; set; }

    [JsonIgnore]
    public string FormattedDate =>
        Mtime > 0
            ? DateTimeOffset.FromUnixTimeSeconds((long)Mtime).ToLocalTime().ToString("dd/MM/yyyy HH:mm")
            : string.Empty;
}

public sealed class HighlightsResponse
{
    [JsonPropertyName("entries")]
    public List<HighlightEntry> Entries { get; set; } = new();
}

public sealed class DocxBlock
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("rows")]
    public List<List<string>>? Rows { get; set; }
}

public sealed class DocxPreviewResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("blocks")]
    public List<DocxBlock> Blocks { get; set; } = new();

    [JsonPropertyName("note")]
    public string? Note { get; set; }
}

public sealed class SavedDocument
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("savedAt")]
    public long SavedAt { get; set; }
}

public sealed class PrintCartFileItem
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public int Qty { get; set; } = 1;

    [JsonPropertyName("sides")]
    public string Sides { get; set; } = "2";

    [JsonPropertyName("finish")]
    public string Finish { get; set; } = "Bấm ghim";

    [JsonPropertyName("type")]
    public string Type { get; set; } = "NB";
}

public sealed class DownloadLogRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;
}

public sealed class FeedbackRequest
{
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("contact")]
    public string Contact { get; set; } = string.Empty;

    [JsonPropertyName("page")]
    public string Page { get; set; } = string.Empty;
}
