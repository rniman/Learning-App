using System.Globalization;
using System.IO;
using System.Text;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Learning;

internal static class CourseReadme
{
    private static readonly IDeserializer Yaml = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .WithDuplicateKeyChecking()
        .WithMaximumRecursion(16)
        .IgnoreUnmatchedProperties()
        .Build();

    public static CourseInfo Read(DirectoryInfo folder, DateOnly today)
    {
        var path = Path.Combine(folder.FullName, "README.md");
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                return CourseInfo.Invalid(null, "링크로 연결된 README.md는 읽지 않습니다.");

            using var reader = new StreamReader(path, new UTF8Encoding(false, true));
            var first = reader.ReadLine();
            if (first?.Trim() != "---")
                return CourseInfo.Invalid(Heading(reader, first), "README.md에 학습 정보가 없습니다.");

            var header = new StringBuilder();
            while (reader.ReadLine() is { } line)
            {
                if (line.TrimEnd() == "---")
                {
                    var heading = Heading(reader, reader.ReadLine());
                    try
                    {
                        var document = Yaml.Deserialize<Document>(header.ToString());
                        return Convert(document ?? new Document(), heading, today);
                    }
                    catch (YamlException)
                    {
                        return CourseInfo.Invalid(heading, "README.md 상단의 YAML 형식을 확인하세요.");
                    }
                }
                if (header.Length + line.Length > 65536) break;
                header.AppendLine(line);
            }
            return CourseInfo.Invalid(null, "README.md 상단의 종료 구분선(---)을 확인하세요.");
        }
        catch (FileNotFoundException)
        {
            return new CourseInfo(null, "준비 중");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            return CourseInfo.Invalid(null, $"README.md를 읽을 수 없습니다. {error.Message}");
        }
    }

    private static string? Heading(TextReader reader, string? line)
    {
        // Keep the first Markdown H1 for older courses without guessing at prose or tables.
        for (var i = 0; i < 40 && line != null; i++, line = reader.ReadLine())
            if (line.StartsWith("# ", StringComparison.Ordinal))
                return Text(line[2..]);
        return null;
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CourseInfo Convert(Document document, string? heading, DateOnly today)
    {
        var title = Text(document.Title) ?? heading;
        var status = document.Status switch
        {
            "planned" => "예정",
            "active" => "진행 중",
            "paused" => "일시정지",
            "completed" => "완료",
            _ => null
        };
        var (progress, percent) = ReadProgress(document.Progress);
        var schedule = ReadSchedule(document.Schedule, today);
        var invalid = new List<string>();
        if (title == null) invalid.Add("title");
        if (status == null) invalid.Add("status");
        if (progress == null && percent == null) invalid.Add("progress");
        if (schedule == null) invalid.Add("schedule");

        return new CourseInfo(title, invalid.Count == 0 ? status! : "정보 확인 필요")
        {
            Goal = Text(document.Goal),
            Last = Text(document.Last),
            Next = Text(document.Next),
            Duration = Text(document.Duration),
            Schedule = schedule,
            ProgressLabel = progress,
            Percent = percent,
            Issue = invalid.Count == 0 ? null : $"README.md에서 확인할 항목 · {string.Join(", ", invalid)}"
        };
    }

    private static (string? Text, decimal? Percent) ReadProgress(ProgressFields? progress)
    {
        switch (progress?.Type)
        {
            case "count" when int.TryParse(progress.Completed, NumberStyles.None, CultureInfo.InvariantCulture, out var done)
                              && int.TryParse(progress.Total, NumberStyles.None, CultureInfo.InvariantCulture, out var total)
                              && total > 0 && done <= total:
                var ratio = 100m * done / total;
                return ($"{done}/{total}회", ratio);
            case "percent" when decimal.TryParse(progress.Value, NumberStyles.AllowDecimalPoint,
                                     CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= 100:
                return (Text(progress.Label), value);
            case "unknown":
                return (Text(progress.Label) ?? "진도 미정", null);
            default:
                return (null, null);
        }
    }

    private static string? ReadSchedule(ScheduleFields? schedule, DateOnly today)
    {
        if (schedule?.Type == "ongoing") return "상시";
        if (schedule?.Type == "unspecified") return "기간 미정";
        if (schedule?.Type != "deadline" || !DateOnly.TryParseExact(schedule.Deadline, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var deadline))
            return null;

        var days = deadline.DayNumber - today.DayNumber;
        return days switch { 0 => "D-Day", > 0 => $"D-{days}", _ => $"D+{-days}" };
    }

    private sealed class Document
    {
        public string? Title { get; set; }
        public string? Status { get; set; }
        public ProgressFields? Progress { get; set; }
        public ScheduleFields? Schedule { get; set; }
        public string? Goal { get; set; }
        public string? Last { get; set; }
        public string? Next { get; set; }
        public string? Duration { get; set; }
    }

    private sealed class ProgressFields
    {
        public string? Type { get; set; }
        public string? Completed { get; set; }
        public string? Total { get; set; }
        public string? Value { get; set; }
        public string? Label { get; set; }
    }

    private sealed class ScheduleFields
    {
        public string? Type { get; set; }
        public string? Deadline { get; set; }
    }
}
