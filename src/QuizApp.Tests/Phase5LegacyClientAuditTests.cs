using System.Text.RegularExpressions;

namespace QuizApp.Tests;

/// <summary>
/// Audit otomatis untuk menjamin seluruh file klien game (/quiz/) 100% kompatibel
/// dengan Apple iPad 1 (Safari iOS 5.1.1): ES5 murni & CSS klasik responsive.
/// </summary>
public class Phase5LegacyClientAuditTests
{
    private static string QuizWebRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "QuizApp.Api", "wwwroot", "quiz"));

    [Fact]
    public void AllQuizJsFiles_ContainZeroEs6Syntax()
    {
        var jsDir = Path.Combine(QuizWebRoot, "js");
        var files = Directory.GetFiles(jsDir, "*.js");
        Assert.NotEmpty(files);

        var forbiddenPatterns = new (string Name, Regex Pattern)[]
        {
            ("const declaration", new Regex(@"\bconst\s+", RegexOptions.Compiled)),
            ("let declaration", new Regex(@"\blet\s+", RegexOptions.Compiled)),
            ("arrow function (=>)", new Regex(@"=>", RegexOptions.Compiled)),
            ("template literal (`)", new Regex(@"`", RegexOptions.Compiled)),
            ("fetch API", new Regex(@"\bfetch\s*\(", RegexOptions.Compiled)),
            ("Promise", new Regex(@"\bPromise\b", RegexOptions.Compiled)),
            ("async/await", new Regex(@"\b(async|await)\s+", RegexOptions.Compiled)),
            ("ES6 class", new Regex(@"\bclass\s+[A-Z]", RegexOptions.Compiled)),
            ("Array.includes", new Regex(@"\.includes\s*\(", RegexOptions.Compiled))
        };

        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            // Hilangkan komentar blok /* ... */ sebelum audit
            var stripped = Regex.Replace(code, @"/\*[\s\S]*?\*/", "");
            foreach (var (name, pattern) in forbiddenPatterns)
            {
                Assert.False(
                    pattern.IsMatch(stripped),
                    $"Ditemukan sintaks ES6 terlarang ({name}) pada file {Path.GetFileName(file)}!");
            }
        }
    }

    [Fact]
    public void QuizCss_UsesLegacySafeResponsiveRules_WithoutFlexGridOrVars()
    {
        var cssPath = Path.Combine(QuizWebRoot, "css", "style.css");
        var css = File.ReadAllText(cssPath);
        var stripped = Regex.Replace(css, @"/\*[\s\S]*?\*/", "");

        Assert.DoesNotMatch(@"display\s*:\s*flex", stripped);
        Assert.DoesNotMatch(@"display\s*:\s*grid", stripped);
        Assert.DoesNotMatch(@"var\s*\(--", stripped);
        Assert.DoesNotMatch(@"calc\s*\(", stripped);
        Assert.DoesNotMatch(@"\d+(vw|vh)\b", stripped);

        // Pastikan fitur wajib tersedia: @media responsive, tema SD/SMP/SMA, dan efek kedip hijau
        Assert.Contains("@media screen and (max-width: 768px)", stripped);
        Assert.Contains("body.theme-sd", stripped);
        Assert.Contains("body.theme-smp", stripped);
        Assert.Contains("body.theme-sma", stripped);
        Assert.Contains(".option-blink-green", stripped);
        Assert.Contains(".option-wrong", stripped);
    }

    [Fact]
    public void QuizMenu_ExportsAllRequiredMethods_ForSubjectSelectionAndSemester()
    {
        var menuJsPath = Path.Combine(QuizWebRoot, "js", "menu.js");
        var code = File.ReadAllText(menuJsPath);

        // Pastikan QuizMenu mengekspor fungsi yang dipanggil oleh onclick kartu pelajaran & tab semester
        Assert.Contains("selectSubjectAndSemester: selectSubjectAndSemester", code);
        Assert.Contains("setSemesterView: setSemesterView", code);
        Assert.Contains("selectSubject: selectSubject", code);
        Assert.Contains("selectSemester: selectSemester", code);
        Assert.Contains("loadSubjects: loadSubjects", code);
    }

    [Fact]
    public void QuizGame_ExportsStartNextSession_AndResultButtonExists()
    {
        var gameJsPath = Path.Combine(QuizWebRoot, "js", "game.js");
        var gameCode = File.ReadAllText(gameJsPath);
        Assert.Contains("startNextSession: startNextSession", gameCode);

        var htmlPath = Path.Combine(QuizWebRoot, "index.html");
        var html = File.ReadAllText(htmlPath);
        Assert.Contains("id=\"btn-next-session\"", html);
        Assert.Contains("onclick=\"QuizGame.startNextSession()\"", html);
    }
}
