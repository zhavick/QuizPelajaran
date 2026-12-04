using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class PlayEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/play", StartQuiz);
        app.MapPost("/quiz/api/play/answer", SubmitAnswer);
        app.MapPost("/quiz/api/play/finish", FinishQuiz);
    }

    private static IResult StartQuiz(
        HttpRequest httpReq,
        long subjectId,
        long chapterId,
        int? questionCount,
        string? mode,
        Db db,
        TokenService tokens,
        QuizSessionStore sessions,
        IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens, requireCompletedProfile: true);
        if (err != null) return err;

        var userId = user!.L("id");
        var userLevel = user!.S("education_level");
        var now = clock.UtcNow;

        using var conn = db.Open();

        // Cek kuota 5 nyawa global (pada mode Ilmu Umum, bisa dinonaktifkan Admin via umum_deduct_life_on_wrong = false)
        var lifeStatus = LifeService.Get(conn, userId, now);
        var requireLives = !LevelRules.IsGeneralLevel(userLevel) || AppSettingsService.GetBool(db, "umum_deduct_life_on_wrong", true);
        if (requireLives && lifeStatus.CurrentLives <= 0)
        {
            return Results.Json(new
            {
                error = "Nyawa kamu habis (0/5). Silakan tunggu pemulihan waktu atau klik Top-Up Nyawa jika sudah tersedia.",
                code = "NO_LIVES",
                lives = lifeStatus
            }, statusCode: 403);
        }

        // Validasi mata pelajaran + isolasi ketat jenjang
        var subject = conn.QueryOne(
            """
            SELECT s.id, s.name, s.essay_mode, s.pg_count, s.essay_count, c.name AS level_name
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE s.id = @subjectId AND s.is_active = 1
            """,
            new { subjectId });

        if (subject == null)
            return Results.NotFound(new { error = "Mata pelajaran tidak ditemukan." });

        if (!string.Equals(subject.S("level_name"), userLevel, StringComparison.OrdinalIgnoreCase))
            return Results.Json(new
            {
                error = $"Mata pelajaran {subject.S("name")} tidak tersedia untuk jenjang {userLevel}.",
                code = "LEVEL_MISMATCH"
            }, statusCode: 403);

        var isGeneral = LevelRules.IsGeneralLevel(subject.S("level_name"));
        var isFinalExam = !isGeneral && string.Equals(mode, "final_exam", StringComparison.OrdinalIgnoreCase);
        var umumShowTopics = isGeneral && AppSettingsService.GetBool(db, "umum_show_topics", false);

        // Validasi bab:
        // - Jika UMUM & umum_show_topics == false (1 topik umum): abaikan chapter spesifik dan acak seluruh soal kategori tsb.
        // - Jika mode == final_exam (Ujian Akhir siswa): ambil bab jangkar terakhir mapel tsb & rangkum acak soal Semester 1 + Semester 2.
        // - Selain itu: spesifik pada chapterId yang dipilih user.
        Dictionary<string, object?>? chapter;
        if (isFinalExam)
        {
            chapter = conn.QueryOne(
                """
                SELECT id, subject_id, semester, semester_period, chapter_number, title
                FROM chapters
                WHERE subject_id = @subjectId AND is_active = 1
                ORDER BY semester DESC, chapter_number DESC, id DESC
                LIMIT 1
                """,
                new { subjectId });
            if (chapter != null) chapterId = chapter.L("id");
        }
        else if (isGeneral && (!umumShowTopics || chapterId <= 0))
        {
            chapter = conn.QueryOne(
                """
                SELECT ch.id, ch.subject_id, ch.semester, ch.semester_period, ch.chapter_number, ch.title
                FROM chapters ch
                LEFT JOIN user_progress up ON up.chapter_id = ch.id AND up.user_id = @userId
                WHERE ch.subject_id = @subjectId AND ch.is_active = 1
                ORDER BY COALESCE(up.is_completed, 0) ASC, ch.semester ASC, ch.chapter_number ASC, ch.id ASC
                LIMIT 1
                """,
                new { subjectId, userId });
            if (chapter != null) chapterId = chapter.L("id");
        }
        else
        {
            chapter = conn.QueryOne(
                """
                SELECT id, subject_id, semester, semester_period, chapter_number, title
                FROM chapters
                WHERE id = @chapterId AND subject_id = @subjectId AND is_active = 1
                """,
                new { chapterId, subjectId });
        }

        if (chapter == null)
            return Results.NotFound(new { error = "Bab tidak ditemukan pada mata pelajaran ini." });

        var rng = Random.Shared;
        int timeLimitSeconds = 0;
        string activeDifficulty = "menengah";
        bool deductLifeOnWrong = true;
        int passingScorePercent = 50;
        int? pointsOverride = null;
        int requestedCount = 0;
        int starMultiplier = 1;
        var ordered = new List<(Dictionary<string, object?> Row, int Stage)>();

        if (isGeneral)
        {
            // Baca kebijakan Ilmu Umum dari Konfigurasi Admin (app_settings)
            var defaultUmumCount = Math.Clamp(AppSettingsService.GetInt(db, "umum_question_count", 30), 5, 100);
            var umumCount = ProTierService.NormalizeQuestionCount(questionCount, defaultUmumCount);
            requestedCount = umumCount;
            starMultiplier = ProTierService.GetStarMultiplier(umumCount);

            timeLimitSeconds = Math.Clamp(AppSettingsService.GetInt(db, "umum_time_limit_seconds", 300), 0, 7200);
            activeDifficulty = AppSettingsService.GetString(db, "umum_difficulty", "professional").Trim().ToLowerInvariant();
            var allowEssay = AppSettingsService.GetBool(db, "umum_allow_essay", false);
            pointsOverride = Math.Clamp(AppSettingsService.GetInt(db, "umum_points_per_question", 100), 10, 1000);
            var shuffleQuestions = AppSettingsService.GetBool(db, "umum_shuffle_questions", true);
            deductLifeOnWrong = AppSettingsService.GetBool(db, "umum_deduct_life_on_wrong", true);
            passingScorePercent = Math.Clamp(AppSettingsService.GetInt(db, "umum_passing_score_percent", 60), 10, 95);

            var typeFilter = allowEssay ? "1=1" : "type IN ('multiple_choice','true_false')";

            List<Dictionary<string, object?>> PrioritizeByDifficulty(List<Dictionary<string, object?>> src)
            {
                if (activeDifficulty == "semua" || string.IsNullOrWhiteSpace(activeDifficulty))
                    return shuffleQuestions ? src.OrderBy(_ => rng.Next()).ToList() : src.OrderBy(r => r.L("id")).ToList();

                var matched = src.Where(r => string.Equals(r.S("difficulty"), activeDifficulty, StringComparison.OrdinalIgnoreCase)).ToList();
                var others = src.Where(r => !string.Equals(r.S("difficulty"), activeDifficulty, StringComparison.OrdinalIgnoreCase)).ToList();
                if (shuffleQuestions)
                {
                    matched = matched.OrderBy(_ => rng.Next()).ToList();
                    others = others.OrderBy(_ => rng.Next()).ToList();
                }
                return matched.Concat(others).ToList();
            }

            List<Dictionary<string, object?>> pool;
            if (umumShowTopics)
            {
                // Mode Topik Ditampilkan (true): bahasan kuis SPESIFIK hanya pada topik (chapterId) tersebut!
                pool = conn.Query(
                    $"""
                    SELECT id, type, question_text, image_url, options_json, answer_key, points, COALESCE(difficulty, 'professional') AS difficulty
                    FROM questions
                    WHERE subject_id = @subjectId AND chapter_id = @chapterId AND {typeFilter}
                    """,
                    new { subjectId, chapterId });
            }
            else
            {
                // Mode 1 Topik Umum (false): mengacu kepada SEMUA topik di dalam kategori & diacak penuh secara random!
                pool = conn.Query(
                    $"""
                    SELECT id, type, question_text, image_url, options_json, answer_key, points, COALESCE(difficulty, 'professional') AS difficulty
                    FROM questions
                    WHERE subject_id = @subjectId AND {typeFilter}
                    """,
                    new { subjectId });
            }

            if (pool.Count == 0)
                return Results.NotFound(new { error = "Belum ada soal pada kategori/topik Ilmu Umum ini." });

            var picked = PrioritizeByDifficulty(pool).Take(umumCount).ToList();
            if (shuffleQuestions)
                picked = picked.OrderBy(_ => rng.Next()).ToList();

            var half = (int)Math.Ceiling(picked.Count / 2.0);
            for (var i = 0; i < picked.Count; i++)
            {
                var stg = picked[i].S("type") == "essay" ? 3 : (i < half ? 1 : 2);
                ordered.Add((picked[i], stg));
            }
        }
        else if (isFinalExam)
        {
            // Ujian Akhir: rangkuman acak dari Semester 1 (Ganjil) DAN Semester 2 (Genap) pada mata pelajaran yang sama
            var allRows = conn.Query(
                """
                SELECT q.id, q.type, q.question_text, q.image_url, q.options_json, q.answer_key, q.points, ch.semester
                FROM questions q
                JOIN chapters ch ON ch.id = q.chapter_id
                WHERE q.subject_id = @subjectId AND ch.is_active = 1
                """,
                new { subjectId });

            if (allRows.Count == 0)
                return Results.NotFound(new { error = "Belum ada soal pada mata pelajaran ini untuk Ujian Akhir." });

            var pgLimit = Math.Max(1, subject.I("pg_count"));
            var essayLimit = Math.Max(0, subject.I("essay_count"));

            List<Dictionary<string, object?>> PickBalancedAcrossSemesters(List<Dictionary<string, object?>> src, int target)
            {
                if (target <= 0 || src.Count == 0) return new List<Dictionary<string, object?>>();
                var s1 = src.Where(r => r.I("semester") == 1).OrderBy(_ => rng.Next()).ToList();
                var s2 = src.Where(r => r.I("semester") == 2).OrderBy(_ => rng.Next()).ToList();
                var halfTarget = target / 2;
                var picked1 = s1.Take(halfTarget).ToList();
                var picked2 = s2.Take(target - picked1.Count).ToList();
                var combined = picked1.Concat(picked2).ToList();
                if (combined.Count < target)
                {
                    var used = new HashSet<long>(combined.Select(x => x.L("id")));
                    foreach (var extra in src.OrderBy(_ => rng.Next()))
                    {
                        if (combined.Count >= target) break;
                        if (used.Add(extra.L("id"))) combined.Add(extra);
                    }
                }
                return combined.OrderBy(_ => rng.Next()).ToList();
            }

            var pgPool = allRows.Where(r => r.S("type") is "multiple_choice" or "true_false").ToList();
            var esPool = allRows.Where(r => r.S("type") == "essay").ToList();

            var pgSelected = PickBalancedAcrossSemesters(pgPool, pgLimit);
            var esSelected = PickBalancedAcrossSemesters(esPool, essayLimit);

            var stage1Count = (int)Math.Ceiling(pgSelected.Count / 2.0);
            for (var i = 0; i < pgSelected.Count; i++)
                ordered.Add((pgSelected[i], i < stage1Count ? 1 : 2));
            foreach (var r in esSelected)
                ordered.Add((r, 3));
        }
        else
        {
            // Ambil soal khusus dari chapterId ini (tidak pernah tercampur periode semester lain)
            var qRows = conn.Query(
                """
                SELECT id, type, question_text, image_url, options_json, answer_key, points
                FROM questions
                WHERE subject_id = @subjectId AND chapter_id = @chapterId
                """,
                new { subjectId, chapterId });

            if (qRows.Count == 0)
                return Results.NotFound(new { error = "Belum ada soal pada bab ini." });

            var pgLimit = Math.Max(1, subject.I("pg_count"));
            var essayLimit = Math.Max(1, subject.I("essay_count"));

            var mcRows = qRows.Where(r => r.S("type") == "multiple_choice").OrderBy(_ => rng.Next()).ToList();
            var tfRows = qRows.Where(r => r.S("type") == "true_false").OrderBy(_ => rng.Next()).ToList();
            var esRows = qRows.Where(r => r.S("type") == "essay").OrderBy(_ => rng.Next()).Take(essayLimit).ToList();

            // Gabungkan MC & TF sesuai kuota pg_count, lalu bagi ke Babak 1 (PG) & Babak 2 (PG/BS), Babak 3 (Esai)
            var pgSelected = mcRows.Concat(tfRows).Take(pgLimit).ToList();
            var mcSelected = pgSelected.Where(r => r.S("type") == "multiple_choice").ToList();
            var tfSelected = pgSelected.Where(r => r.S("type") == "true_false").ToList();

            var stage1Count = tfSelected.Count > 0 ? mcSelected.Count : (int)Math.Ceiling(mcSelected.Count / 2.0);

            for (var i = 0; i < mcSelected.Count; i++)
                ordered.Add((mcSelected[i], i < stage1Count ? 1 : 2));
            foreach (var r in tfSelected)
                ordered.Add((r, 2));
            foreach (var r in esRows)
                ordered.Add((r, 3));
        }

        var sessionId = Guid.NewGuid().ToString("N");
        var activeQuestions = new Dictionary<long, ActiveQuizQuestion>();
        var clientQuestions = new List<PlayQuestionDto>();
        var maxPossible = 0;

        foreach (var (r, stage) in ordered)
        {
            var qId = r.L("id");
            var type = r.S("type");
            var points = pointsOverride ?? Math.Max(10, r.I("points"));
            var rawKey = r.S("answer_key");
            maxPossible += points;

            string[]? clientOptions = null;
            var shuffledCorrectIdx = 0;

            if (type == "multiple_choice")
            {
                var origOptions = ParseOptions(r.SN("options_json"));
                var origCorrect = int.TryParse(rawKey, out var parsedIdx) ? parsedIdx : 0;
                if (origCorrect < 0 || origCorrect >= origOptions.Length) origCorrect = 0;

                // Acak posisi jawaban Pilihan Ganda menggunakan Fisher-Yates
                var (shuffled, newIdx) = QuizEvaluatorService.ShuffleMultipleChoice(origOptions, origCorrect, rng);
                clientOptions = shuffled;
                shuffledCorrectIdx = newIdx;
            }
            else if (type == "true_false")
            {
                var origOptions = ParseOptions(r.SN("options_json"));
                clientOptions = origOptions.Length >= 2 ? origOptions : new[] { "Benar", "Salah" };
                shuffledCorrectIdx = int.TryParse(rawKey, out var parsedIdx) ? parsedIdx : 0;
            }

            activeQuestions[qId] = new ActiveQuizQuestion
            {
                QuestionId = qId,
                Stage = stage,
                Type = type,
                ShuffledCorrectIndex = shuffledCorrectIdx,
                AnswerKey = rawKey,
                Points = points
            };

            // PENTING: answer_key / correctIndex TIDAK dikirim ke klien (anti-bocoran)
            clientQuestions.Add(new PlayQuestionDto(
                Id: qId,
                Stage: stage,
                Type: type,
                QuestionText: r.S("question_text"),
                ImageUrl: r.SN("image_url"),
                Options: clientOptions,
                Points: points));
        }

        var sessionChapterTitle = isFinalExam
            ? "Ujian Akhir (Rangkuman Semester 1 & 2)"
            : ((isGeneral && !umumShowTopics) ? "Semua Topik (Acak Profesional)" : chapter.S("title"));

        var session = new ActiveQuizSession
        {
            SessionId = sessionId,
            UserId = userId,
            PlayerName = user!.S("full_name"),
            SubjectId = subjectId,
            SubjectName = subject.S("name"),
            EssayMode = subject.S("essay_mode"),
            ChapterId = chapterId,
            ChapterTitle = sessionChapterTitle,
            LevelName = subject.S("level_name"),
            TimeLimitSeconds = timeLimitSeconds,
            ExpiresAtUtc = timeLimitSeconds > 0 ? now.AddSeconds(timeLimitSeconds) : null,
            Difficulty = activeDifficulty,
            RequestedQuestionCount = requestedCount,
            StarMultiplier = starMultiplier,
            ShowTopicsMode = umumShowTopics,
            IsFinalExam = isFinalExam,
            DeductLifeOnWrong = deductLifeOnWrong,
            PassingScorePercent = passingScorePercent,
            CreatedAtUtc = now,
            MaxPossibleScore = maxPossible,
            Questions = activeQuestions
        };
        sessions.Add(session);

        var semestersIncluded = isFinalExam
            ? ordered.Select(x => x.Row.I("semester")).Where(s => s > 0).Distinct().OrderBy(s => s).ToArray()
            : new[] { chapter.I("semester") };

        return Results.Ok(new
        {
            sessionId,
            subject = new
            {
                id = subject.L("id"),
                name = subject.S("name"),
                level = subject.S("level_name"),
                essayMode = subject.S("essay_mode")
            },
            chapter = new
            {
                id = chapter.L("id"),
                semester = isFinalExam ? 0 : chapter.I("semester"),
                semesterPeriod = isFinalExam ? "final_exam" : chapter.S("semester_period"),
                chapterNumber = chapter.I("chapter_number"),
                title = sessionChapterTitle
            },
            isFinalExam,
            semestersIncluded,
            timeLimitSeconds,
            difficulty = activeDifficulty,
            showTopics = umumShowTopics,
            requestedQuestionCount = requestedCount,
            starMultiplier,
            maxStars = 3 * starMultiplier,
            deductLifeOnWrong,
            questionCount = clientQuestions.Count,
            lives = lifeStatus,
            questions = clientQuestions
        });
    }

    private static IResult SubmitAnswer(
        HttpRequest httpReq,
        SubmitAnswerRequest req,
        Db db,
        TokenService tokens,
        QuizSessionStore sessions,
        IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens, requireCompletedProfile: true);
        if (err != null) return err;

        var userId = user!.L("id");
        var now = clock.UtcNow;
        var session = sessions.Get(req.SessionId ?? "", userId, now);
        if (session == null)
            return Results.NotFound(new { error = "Sesi kuis tidak ditemukan atau sudah berakhir." });

        using var conn = db.Open();
        lock (session.SyncLock)
        {
            if (!session.Questions.TryGetValue(req.QuestionId, out var q))
                return Results.NotFound(new { error = "Soal tidak ditemukan dalam sesi ini." });

            if (q.Answered)
                return Results.BadRequest(new { error = "Soal ini sudah dijawab." });

            var currentLives = LifeService.Get(conn, userId, now);
            if (session.ExpiresAtUtc.HasValue && now > session.ExpiresAtUtc.Value.AddSeconds(2))
            {
                return Results.Ok(new
                {
                    questionId = q.QuestionId,
                    timeExpired = true,
                    isCorrect = false,
                    matchType = "timeout",
                    feedback = "Waktu pengerjaan habis! Sesi otomatis diselesaikan.",
                    pointsEarned = 0,
                    streak = 0,
                    totalScore = session.TotalScore,
                    lives = currentLives,
                    outOfLives = false
                });
            }

            if (session.DeductLifeOnWrong && currentLives.CurrentLives <= 0)
            {
                return Results.Json(new
                {
                    error = "Nyawa kamu habis.",
                    code = "NO_LIVES",
                    lives = currentLives
                }, statusCode: 403);
            }

            bool isCorrect;
            int earned = 0;
            string matchType;
            string feedback;

            if (q.Type is "multiple_choice" or "true_false")
            {
                if (!req.SelectedIndex.HasValue)
                    return Results.BadRequest(new { error = "Pilihan jawaban wajib dikirim." });

                isCorrect = req.SelectedIndex.Value == q.ShuffledCorrectIndex;
                if (isCorrect)
                {
                    session.Streak++;
                    var mult = session.Streak >= 5 ? 3 : (session.Streak >= 3 ? 2 : 1);
                    earned = q.Points * mult;
                    matchType = "exact";
                    feedback = mult > 1 ? $"Benar! Streak x{mult}!" : "Benar!";
                }
                else
                {
                    session.Streak = 0;
                    matchType = "wrong";
                    // Anti-bocoran: tidak menampilkan kunci jawaban benar
                    feedback = "Belum tepat, yuk lanjut ke soal berikutnya!";
                }
            }
            else
            {
                var eval = QuizEvaluatorService.EvaluateEssay(req.EssayAnswer, q.AnswerKey, session.EssayMode);
                isCorrect = eval.IsCorrect;
                matchType = eval.MatchType;
                feedback = eval.Feedback;
                if (isCorrect)
                {
                    session.Streak++;
                    earned = (int)Math.Round(q.Points * eval.ScoreRatio);
                }
                else
                {
                    session.Streak = 0;
                }
            }

            q.Answered = true;
            q.IsCorrect = isCorrect;
            q.PointsEarned = earned;
            session.TotalScore += earned;

            LifeStatus updatedLives = (isCorrect || !session.DeductLifeOnWrong)
                ? currentLives
                : LifeService.LoseOne(conn, userId, now);

            return Results.Ok(new
            {
                questionId = q.QuestionId,
                timeExpired = false,
                isCorrect,
                matchType,
                feedback,
                pointsEarned = earned,
                streak = session.Streak,
                totalScore = session.TotalScore,
                lives = updatedLives,
                outOfLives = session.DeductLifeOnWrong && updatedLives.CurrentLives <= 0
            });
        }
    }

    private static IResult FinishQuiz(
        HttpRequest httpReq,
        FinishQuizRequest req,
        Db db,
        TokenService tokens,
        QuizSessionStore sessions,
        IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens, requireCompletedProfile: true);
        if (err != null) return err;

        var userId = user!.L("id");
        var now = clock.UtcNow;
        var session = sessions.Get(req.SessionId ?? "", userId, now);
        if (session == null)
            return Results.NotFound(new { error = "Sesi kuis tidak ditemukan atau sudah selesai." });

        int totalQuestions, correctPg, correctEssay, correctTotal, totalScore, starsEarned, baseStars, maxStars;
        double accuracyPercent;

        lock (session.SyncLock)
        {
            totalQuestions = session.Questions.Count;
            correctPg = session.Questions.Values.Count(q => q.Type != "essay" && q.IsCorrect);
            correctEssay = session.Questions.Values.Count(q => q.Type == "essay" && q.IsCorrect);
            correctTotal = correctPg + correctEssay;
            totalScore = session.TotalScore;

            var ratio = totalQuestions > 0 ? (double)correctTotal / totalQuestions : 0.0;
            accuracyPercent = Math.Round(ratio * 100.0, 1);
            if (LevelRules.IsGeneralLevel(session.LevelName))
            {
                baseStars = accuracyPercent >= 85.0 ? 3
                    : (accuracyPercent >= 75.0 ? 2
                    : (accuracyPercent >= session.PassingScorePercent ? 1 : 0));
                starsEarned = baseStars * Math.Max(1, session.StarMultiplier);
                maxStars = 3 * Math.Max(1, session.StarMultiplier);
            }
            else
            {
                baseStars = QuizEvaluatorService.CalculateStars(correctTotal, totalQuestions, ratio);
                starsEarned = baseStars;
                maxStars = 3;
            }
        }

        var elapsedSeconds = (int)Math.Max(0, Math.Round((now - session.CreatedAtUtc).TotalSeconds));
        var timedOut = session.TimeLimitSeconds > 0 && elapsedSeconds >= session.TimeLimitSeconds;

        var nowStr = LifeService.Format(now);
        bool isNewBest;
        LifeStatus lives;
        object? nextChapter = null;
        bool tierPromoted = false;
        string? previousTier = null;
        string? currentTier = null;
        string? tierMessage = null;
        ProTierProgress? proTierProgress = null;

        using (var conn = db.Open())
        using (var tx = conn.BeginTransaction())
        {
            conn.Exec(
                """
                INSERT INTO scores (user_id, subject_id, chapter_id, player_name, total_score, stars_earned, correct_pg, correct_essay, played_at)
                VALUES (@userId, @subjectId, @chapterId, @playerName, @totalScore, @starsEarned, @correctPg, @correctEssay, @nowStr)
                """,
                new
                {
                    userId,
                    subjectId = session.SubjectId,
                    chapterId = session.ChapterId,
                    playerName = session.PlayerName,
                    totalScore,
                    starsEarned,
                    correctPg,
                    correctEssay,
                    nowStr
                }, tx);

            if (!session.IsFinalExam)
            {
                var prev = conn.QueryOne(
                    "SELECT best_stars, best_score FROM user_progress WHERE user_id=@userId AND chapter_id=@chapterId",
                    new { userId, chapterId = session.ChapterId }, tx);

                var prevStars = prev?.I("best_stars") ?? -1;
                var prevScore = prev?.I("best_score") ?? -1;
                isNewBest = starsEarned > prevStars || totalScore > prevScore;

                conn.Exec(
                    """
                    INSERT INTO user_progress (user_id, subject_id, chapter_id, best_stars, best_score, is_completed, completed_at)
                    VALUES (@userId, @subjectId, @chapterId, @starsEarned, @totalScore, 1, @nowStr)
                    ON CONFLICT(user_id, chapter_id) DO UPDATE SET
                        best_stars = CASE WHEN excluded.best_stars > user_progress.best_stars THEN excluded.best_stars ELSE user_progress.best_stars END,
                        best_score = CASE WHEN excluded.best_score > user_progress.best_score THEN excluded.best_score ELSE user_progress.best_score END,
                        is_completed = 1,
                        completed_at = @nowStr
                    """,
                    new
                    {
                        userId,
                        subjectId = session.SubjectId,
                        chapterId = session.ChapterId,
                        starsEarned,
                        totalScore,
                        nowStr
                    }, tx);
            }
            else
            {
                isNewBest = starsEarned >= 2;
            }

            if (LevelRules.IsGeneralLevel(session.LevelName))
            {
                var promo = ProTierService.EvaluateAndPromote(db, conn, tx, userId, now);
                tierPromoted = promo.Promoted;
                previousTier = promo.PreviousTier;
                currentTier = promo.CurrentTier;
                tierMessage = promo.Message;
                proTierProgress = promo.Progress;
            }

            tx.Commit();
            if (tierPromoted && currentTier != null)
            {
                AuditService.Log(db, httpReq, $"student:{user!.S("email")}", "USERS", "PRO_PROMOTE", "user", userId.ToString(),
                    $"Naik kelas otomatis Ilmu Umum {session.PlayerName}: {previousTier} -> {currentTier} ({proTierProgress?.EarnedStars} bintang)", null, now);
            }
            lives = LifeService.Get(conn, userId, now);

            // Jika mode Ilmu Umum tanpa topik atau Ujian Akhir, tidak perlu saran bab berikutnya
            if (!session.IsFinalExam && (!LevelRules.IsGeneralLevel(session.LevelName) || session.ShowTopicsMode))
            {
                // Cari sesi/bab berikutnya pada mata pelajaran yang sama yang belum selesai / belum ditempuh
                var subjectChapters = conn.Query(
                    """
                    SELECT
                        ch.id,
                        ch.semester,
                        ch.semester_period,
                        ch.chapter_number,
                        ch.title,
                        COALESCE(up.is_completed, 0) AS is_completed
                    FROM chapters ch
                    LEFT JOIN user_progress up ON up.chapter_id = ch.id AND up.user_id = @userId
                    WHERE ch.subject_id = @subjectId
                      AND ch.is_active = 1
                      AND EXISTS (SELECT 1 FROM questions q WHERE q.chapter_id = ch.id)
                    ORDER BY ch.semester ASC, ch.chapter_number ASC, ch.id ASC
                    """,
                    new { userId, subjectId = session.SubjectId });

                var currIdx = subjectChapters.FindIndex(r => r.L("id") == session.ChapterId);
                Dictionary<string, object?>? nextRow = null;

                if (currIdx >= 0)
                {
                    for (var i = currIdx + 1; i < subjectChapters.Count; i++)
                    {
                        if (subjectChapters[i].I("is_completed") == 0)
                        {
                            nextRow = subjectChapters[i];
                            break;
                        }
                    }
                }

                if (nextRow == null)
                {
                    for (var i = 0; i < subjectChapters.Count; i++)
                    {
                        if (subjectChapters[i].L("id") != session.ChapterId && subjectChapters[i].I("is_completed") == 0)
                        {
                            nextRow = subjectChapters[i];
                            break;
                        }
                    }
                }

                if (nextRow != null)
                {
                    nextChapter = new
                    {
                        subjectId = session.SubjectId,
                        chapterId = nextRow.L("id"),
                        semester = nextRow.I("semester"),
                        semesterPeriod = nextRow.S("semester_period"),
                        chapterNumber = nextRow.I("chapter_number"),
                        title = nextRow.S("title")
                    };
                }
            }
        }

        sessions.Remove(session.SessionId);

        return Results.Ok(new
        {
            subjectId = session.SubjectId,
            chapterId = session.ChapterId,
            subjectName = session.SubjectName,
            chapterTitle = session.ChapterTitle,
            isFinalExam = session.IsFinalExam,
            totalScore,
            starsEarned,
            baseStars,
            starMultiplier = session.StarMultiplier,
            maxStars,
            accuracyPercent,
            correctPg,
            correctEssay,
            correctTotal,
            totalQuestions,
            elapsedSeconds,
            timeLimitSeconds = session.TimeLimitSeconds,
            timedOut,
            difficulty = session.Difficulty,
            tierPromoted,
            previousTier,
            currentTier,
            tierMessage,
            proTier = proTierProgress,
            isNewBest,
            lives,
            nextChapter
        });
    }

    private static string[] ParseOptions(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson)) return Array.Empty<string>();
        try
        {
            return JsonSerializer.Deserialize<string[]>(optionsJson) ?? Array.Empty<string>();
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }
}
