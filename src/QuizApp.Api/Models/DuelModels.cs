namespace QuizApp.Api.Models;

public sealed record DuelChallengeRequest(
    string? OpponentType = "bot",    // "friend" | "bot" | "random"
    long? TargetUserId = null,
    string? FriendCode = null,
    string? Mode = "classic");       // "classic" | "tactical"

public sealed record DuelChooseCategoryRequest(
    int RoundNumber,
    long SubjectId);

public sealed record DuelAnswerRequest(
    int RoundNumber,
    long QuestionId,
    int SelectedOptionIndex);

public sealed record DuelPowerupRequest(
    int RoundNumber,
    long QuestionId,
    string PowerupType);             // "fifty_fifty" | "double_points" | "extra_time" | "crowd_stats" | "shield"

public sealed record BotProfile(
    string Name,
    string AvatarId,
    AvatarConfig AvatarConfig,
    int Rating,
    double Accuracy);

public sealed class PowerupInventory
{
    public int FiftyFifty { get; set; }
    public int DoublePoints { get; set; }
    public int ExtraTime { get; set; }
    public int CrowdStats { get; set; }
    public int Shield { get; set; }

    public static PowerupInventory CreateTacticalDefault() => new()
    {
        FiftyFifty = 2,
        DoublePoints = 1,
        ExtraTime = 1,
        CrowdStats = 1,
        Shield = 1
    };

    public static PowerupInventory CreateEmpty() => new();
}
