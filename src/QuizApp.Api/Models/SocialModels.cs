namespace QuizApp.Api.Models;

public sealed record AvatarConfig(
    string Skin = "warm_light",
    string Hair = "short",
    string HairColor = "#1E293B",
    string Eyes = "normal",
    string Mouth = "smile",
    string Accessory = "none",
    string Outfit = "casual_blue",
    string BgColor = "#DBEAFE",
    string Frame = "silver");

public sealed record AvatarUpdateRequest(
    string? PresetId = null,
    AvatarConfig? Config = null);

public sealed record FriendRequestCreate(
    long? TargetUserId = null,
    string? FriendCode = null);
