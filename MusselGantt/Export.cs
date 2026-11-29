namespace MusselGantt;

public enum GanttExportBackground
{
    Transparent,
    Theme
}

public enum GanttExportRange
{
    Tasks,
    Visible
}

public enum GanttImageFormat
{
    Png,
    Jpeg
}

public sealed record GanttSvgExportOptions
{
    public bool IncludeTable { get; init; } = true;

    public GanttExportRange Range { get; init; }

    public GanttExportBackground Background { get; init; } = GanttExportBackground.Theme;

    public bool EmbedFonts { get; init; }
}

public sealed record GanttImageExportOptions
{
    public bool IncludeTable { get; init; } = true;

    public GanttExportRange Range { get; init; }

    public GanttExportBackground Background { get; init; } = GanttExportBackground.Theme;

    public GanttImageFormat Format { get; init; }

    public double Scale { get; init; } = 1;

    public double Quality { get; init; } = 0.92;
}

public sealed class GanttExportResult
{
    internal GanttExportResult(Stream? content, GanttReason? error)
    {
        Content = content;
        Error = error;
    }

    public Stream? Content { get; }

    public GanttReason? Error { get; }
}
