namespace Learning;

public sealed record CourseInfo(string? Title, string Status)
{
    public string? Goal { get; init; }
    public string? Last { get; init; }
    public string? Next { get; init; }
    public string? Duration { get; init; }
    public string? Schedule { get; init; }
    public string? ProgressLabel { get; init; }
    public decimal? Percent { get; init; }
    public string? Issue { get; init; }

    public bool HasPercent => Percent.HasValue;
    public string? PercentageText => Percent.HasValue ? $"{Percent:0.##}%" : null;
    public string? ProgressText => !HasPercent ? ProgressLabel :
        ProgressLabel == null ? PercentageText : $"{ProgressLabel} · {PercentageText}";
    public bool HasProgress => ProgressText != null;
    public bool NeedsReview => Issue != null;
    public string StatusLine => Schedule is null or "기간 미정" ? Status : $"{Status} · {Schedule}";

    public static CourseInfo Invalid(string? title, string issue) =>
        new(title, "정보 확인 필요") { Issue = issue };
}
