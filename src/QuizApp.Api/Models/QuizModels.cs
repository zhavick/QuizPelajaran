namespace QuizApp.Api.Models;

public sealed record PlayQuestionDto(
    long Id,
    int Stage,
    string Type,
    string QuestionText,
    string? ImageUrl,
    string[]? Options,
    int Points);

public sealed record SubmitAnswerRequest(
    string SessionId,
    long QuestionId,
    int? SelectedIndex,
    string? EssayAnswer,
    int? ElapsedSeconds);

public sealed record FinishQuizRequest(string SessionId);

public sealed record EssayEvaluationResult(
    bool IsCorrect,
    string MatchType, // "exact", "keyword", "near_match", "partial", "wrong"
    double ScoreRatio,
    string Feedback);
