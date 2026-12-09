namespace QuizApp.Api.Models;

public sealed record AdminLoginRequest(string? Username, string? Password);

public sealed record CategoryUpsertRequest(
    string Name,
    int? SortOrder);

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
    int? Points,
    string? FunFact = null);

public sealed record ImportCommitRequest(
    string PreviewId,
    string? ErrorPolicy,     // "all_or_nothing" | "skip_invalid"
    string? DuplicatePolicy  // "skip" | "upsert" | "insert_all"
);

public sealed record AdminUserCreateRequest(
    string FullName,
    string Email,
    string Phone,
    string Password,
    string EducationLevel,
    int? GradeLevel,
    string? SchoolName,
    string? HomeroomTeacher);

public sealed record AdminUserUpdateRequest(
    string FullName,
    string Email,
    string Phone,
    string EducationLevel,
    int? GradeLevel,
    string? SchoolName,
    string? HomeroomTeacher,
    bool? ProfileCompleted);

public sealed record AdminUserResetPasswordRequest(string NewPassword);

public sealed record AppSettingsUpdateRequest(Dictionary<string, string> Settings);

public sealed record AdminPasswordChangeRequest(string CurrentPassword, string NewPassword);

public sealed record AdminDuelHofSnapshotRequest(
    string? PeriodType = "monthly",
    string? SeasonKey = null);
