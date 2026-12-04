using QuizApp.Api.Services;

namespace QuizApp.Api.Models;

public sealed record RegisterRequest(
    string FullName,
    string Phone,
    string Email,
    string Password,
    string EducationLevel,
    int? GradeLevel = null,
    string? ConfirmPassword = null);

public sealed record LoginRequest(
    string Identifier,
    string Password);

public sealed record SchoolProfileRequest(
    string SchoolName,
    int GradeLevel,
    string HomeroomTeacher);

public sealed record GraduationReportRequest(
    string? AcademicYear = null,
    string? Note = null,
    string? NewSchoolName = null,
    string? NewHomeroomTeacher = null);

public sealed record StudentProfileDto(
    long Id,
    string FullName,
    string Phone,
    string Email,
    string EducationLevel,
    string? SchoolName,
    int? GradeLevel,
    string? HomeroomTeacher,
    bool ProfileCompleted,
    LifeStatus Lives,
    string ProTier = "Beginner Pro");
