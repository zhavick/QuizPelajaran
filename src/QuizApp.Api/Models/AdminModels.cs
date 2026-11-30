namespace QuizApp.Api.Models;

public sealed record AdminLoginRequest(string Password);

public sealed record SubjectUpsertRequest(
    long CategoryId,
    string Name,
    string? EssayMode,
    int? PgCount,
    int? EssayCount,
    bool? IsActive);

public sealed record ChapterUpsertRequest(
    long SubjectId,
    int Semester,
    string SemesterPeriod,
    int ChapterNumber,
    string Title,
    bool? IsActive);

public sealed record QuestionUpsertRequest(
    long SubjectId,
    long ChapterId,
    string Type,
    string QuestionText,
    string? ImageUrl,
    string[]? Options,
    string AnswerKey,
    string? SampleAnswer,
    int? Points);

public sealed record ImportCommitRequest(
    string PreviewId,
    string? ErrorPolicy,     // "all_or_nothing" | "skip_invalid"
    string? DuplicatePolicy  // "skip" | "upsert" | "insert_all"
);
