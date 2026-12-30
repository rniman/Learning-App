using System.IO;

namespace Learning;

public sealed record LessonRequest(string ButtonLabel, string Workspace, string Prompt)
{
    public string Link(bool prefill) =>
        $"codex://new?path={Uri.EscapeDataString(Workspace)}" +
        (prefill ? $"&prompt={Uri.EscapeDataString(Prompt)}" : "");

    public static LessonRequest Create(CourseFolder course, bool referenceMemo)
    {
        var setup = course.Info.Status == "준비 중";
        var topic = course.Title.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var relative = $"courses/{course.Name}";
        var root = Path.GetFullPath(Path.Combine(course.FullPath, "..", ".."));
        var workspace = setup ? root : course.FullPath;
        var study = File.Exists(Path.Combine(root, ".agents", "skills", "study", "SKILL.md"));
        var label = course.Info.Status switch
        {
            "준비 중" => "Codex에서 설계",
            "예정" => "Codex에서 시작",
            "진행 중" => "Codex에서 이어하기",
            "일시정지" => "Codex에서 재개",
            "완료" => "Codex에서 복습",
            _ => "Codex에서 확인"
        };
        var prompt = course.Info.Status switch
        {
            "준비 중" when !study => $"기존 폴더 \"{relative}/\"에 \"{topic}\" 과목을 설계해 주세요. 목표와 현재 수준, 가용 시간, 보유 자료부터 확인한 뒤 루트 AGENTS.md에 맞춰 README.md, plan.md, sources.md, log.md를 작성해 주세요.",
            "준비 중" => $"$study study init \"{topic}\"\n기존 폴더 \"{relative}/\"에 코스를 설계해 주세요. 목표와 현재 수준, 가용 시간, 보유 자료부터 확인해 주세요.",
            "완료" => "이 과목의 README.md와 학습 기록을 확인하고 복습할 문제를 하나씩 내 주세요.",
            "정보 확인 필요" => "이 과목의 README.md와 학습 기록을 확인하고 서재에서 읽지 못한 학습 정보를 점검해 주세요.",
            _ when study && File.Exists(Path.Combine(course.FullPath, ".study-config.json")) => "$study study start",
            _ => "이 과목의 README.md, plan.md와 log.md를 확인하고 다음 과제부터 수업을 시작해 주세요."
        };
        if (referenceMemo)
        {
            var memo = setup ? $"{relative}/memo.md" : "memo.md";
            prompt += $"\n\n시작 전에 \"{memo}\"를 확인해 이번 학습에 반영해 주세요.";
        }
        return new LessonRequest(label, workspace, prompt);
    }
}
