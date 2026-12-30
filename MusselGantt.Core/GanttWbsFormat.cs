namespace MusselGantt;

public enum GanttWbsCharacters
{
    Numbers,
    UppercaseLetters,
    LowercaseLetters
}

public sealed record GanttWbsLevel(GanttWbsCharacters Characters = GanttWbsCharacters.Numbers)
{
    public int Length { get; init; }

    public string Separator { get; init; } = ".";
}

public sealed record GanttWbsFormat
{
    public string Prefix { get; init; } = string.Empty;

    public IReadOnlyList<GanttWbsLevel> Levels { get; init; } = [];

    public bool Equals(GanttWbsFormat? other) => ReferenceEquals(this, other) || ((other is not null) && String.Equals(Prefix, other.Prefix, StringComparison.Ordinal) && Levels.SequenceEqual(other.Levels));

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Prefix, StringComparer.Ordinal);
        foreach (var level in Levels)
        {
            hash.Add(level);
        }

        return hash.ToHashCode();
    }
}
