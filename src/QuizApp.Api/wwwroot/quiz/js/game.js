/* Pure ES5 Quiz Arena — Pengacakan Opsi, Kedip Hijau Tanpa Bocoran & Esai Matematika */
var QuizGame = (function () {
  var _sessionId = '';
  var _subject = null;
  var _chapter = null;
  var _questions = [];
  var _index = 0;
  var _locked = false;
  var _blinkTimer = null;
  var _autoNextTimer = null;
  var _outOfLives = false;
  var _nextChapter = null;
  var _countdownTimer = null;
  var _remainingSeconds = 0;
  var _timeLimitSeconds = 0;
  var _requestedQuestionCount = 0;
  var _finishing = false;

  function formatCountdown(sec) {
    var s = sec < 0 ? 0 : sec;
    var m = Math.floor(s / 60);
    var r = s % 60;
    return (m < 10 ? '0' : '') + m + ':' + (r < 10 ? '0' : '') + r;
  }

  function stopCountdown() {
    if (_countdownTimer) {
      clearInterval(_countdownTimer);
      _countdownTimer = null;
    }
  }

  function updateTimerHud() {
    var el = QuizApi.byId('hud-timer');
    if (!el) return;
    if (_timeLimitSeconds <= 0) {
      el.className = 'hud-pill hud-timer hidden';
      return;
    }
    el.innerHTML = '&#9201; ' + formatCountdown(_remainingSeconds);
    el.className = (_remainingSeconds <= 60) ? 'hud-pill hud-timer-warn' : 'hud-pill hud-timer';
  }

  function startCountdown(limitSec) {
    stopCountdown();
    _timeLimitSeconds = limitSec || 0;
    _remainingSeconds = _timeLimitSeconds;
    updateTimerHud();
    if (_timeLimitSeconds <= 0) return;

    _countdownTimer = setInterval(function () {
      _remainingSeconds--;
      updateTimerHud();
      if (_remainingSeconds <= 0) {
        stopCountdown();
        if (!_finishing) {
          _locked = true;
          disableOptionButtons();
          var fb = QuizApi.byId('answer-feedback');
          if (fb) {
            fb.className = 'feedback-bar fb-wrong';
            fb.innerHTML = '&#9201; Waktu habis! Menyelesaikan sesi dan menghitung hasil...';
          }
          finishSession();
        }
      }
    }, 1000);
  }

  function start(subjectId, chapterId, questionCount, mode) {
    QuizApp.hideAlert();
    stopCountdown();
    stopAutoNext();
    _nextChapter = null;
    _outOfLives = false;
    _finishing = false;
    _requestedQuestionCount = questionCount || 0;
    var url = '/quiz/api/play?subjectId=' + subjectId + '&chapterId=' + chapterId;
    if (_requestedQuestionCount > 0) {
      url += '&questionCount=' + _requestedQuestionCount;
    }
    if (mode) {
      url += '&mode=' + encodeURIComponent(mode);
    }
    QuizApi.request('GET', url, null, function (err, data) {
      if (err) {
        if (err.data && err.data.lives) QuizMenu.renderLives(err.data.lives);
        QuizApp.showAlert(err.message, 'error');
        return;
      }

      _sessionId = data.sessionId;
      _subject = data.subject;
      _chapter = data.chapter;
      _questions = data.questions || [];
      _index = 0;
      _locked = false;

      if (_questions.length === 0) {
        QuizApp.showAlert('Belum ada soal di bab ini.', 'info');
        return;
      }

      QuizMenu.renderLives(data.lives);
      QuizApp.showView('view-play');
      QuizApi.byId('hud-score').innerHTML = 'Skor: 0';
      QuizApi.byId('hud-streak').className = 'hud-pill hud-green hidden';
      startCountdown(data.timeLimitSeconds || 0);
      renderQuestion();
    });
  }

  function renderQuestion() {
    stopBlink();
    stopAutoNext();
    _locked = false;
    _outOfLives = false;

    var q = _questions[_index];
    var stageName = q.stage === 1 ? 'Babak 1: Pemanasan' : (q.stage === 2 ? 'Babak 2: Ketelitian' : 'Babak 3: Esai');

    QuizApi.byId('hud-subject').innerHTML = QuizApi.escapeHtml(_subject.name + ' - ' + _chapter.title);
    QuizApi.byId('hud-stage').innerHTML = stageName;
    QuizApi.byId('hud-progress').innerHTML = 'Soal ' + (_index + 1) + ' / ' + _questions.length;

    // Reset umpan balik & tombol next
    QuizApi.byId('answer-feedback').className = 'feedback-bar hidden';
    var nextBtn = QuizApi.byId('btn-next-question');
    nextBtn.className = 'btn btn-green hidden';
    nextBtn.innerHTML = 'Soal Berikutnya &raquo;';

    // Mode Teks vs Mode Tebak Gambar
    var imgWrap = QuizApi.byId('question-image-wrap');
    var txtWrap = QuizApi.byId('question-text-wrap');
    if (q.imageUrl) {
      QuizApi.byId('question-image').src = q.imageUrl;
      imgWrap.className = 'question-image-wrap';
      txtWrap.className = 'question-text-wrap with-image';
    } else {
      imgWrap.className = 'question-image-wrap hidden';
      txtWrap.className = 'question-text-wrap';
    }
    QuizApi.byId('question-text').innerHTML = QuizApi.escapeHtml(q.questionText);

    // Tampilkan opsi PG/BS atau panel input Esai (di atas agar aman dari virtual keyboard iPad)
    var essayPanel = QuizApi.byId('essay-panel');
    var optionsGrid = QuizApi.byId('options-grid');

    if (q.type === 'essay') {
      essayPanel.className = 'essay-panel';
      optionsGrid.className = 'options-grid clearfix hidden';
      optionsGrid.innerHTML = '';

      var mathHint = QuizApi.byId('math-hint');
      if (_subject && _subject.essayMode === 'math_plain') {
        mathHint.className = 'math-hint';
      } else {
        mathHint.className = 'math-hint hidden';
      }

      var input = QuizApi.byId('essay-input');
      input.value = '';
      input.disabled = false;
      QuizApi.byId('btn-submit-essay').disabled = false;
    } else {
      essayPanel.className = 'essay-panel hidden';
      optionsGrid.className = 'options-grid clearfix';
      renderOptions(q.options || []);
    }
  }

  function renderOptions(options) {
    var letters = ['A', 'B', 'C', 'D'];
    var html = '';
    for (var i = 0; i < options.length; i++) {
      var leftClass = (i % 2 === 0) ? ' opt-left' : '';
      var colorClass = ' opt-color-' + (i % 4);
      html += '<button type="button" id="opt-btn-' + i + '" class="option-btn' + leftClass + colorClass + '" onclick="QuizGame.pickOption(' + i + ')">';
      html += '<span class="opt-letter">' + (letters[i] || String(i + 1)) + '</span>';
      html += QuizApi.escapeHtml(options[i]);
      html += '</button>';
    }
    QuizApi.byId('options-grid').innerHTML = html;
  }

  function pickOption(selectedIndex) {
    if (_locked) return;
    _locked = true;
    disableOptionButtons();

    var q = _questions[_index];
    var payload = {
      sessionId: _sessionId,
      questionId: q.id,
      selectedIndex: selectedIndex
    };

    QuizApi.request('POST', '/quiz/api/play/answer', payload, function (err, data) {
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }

      handleAnswerResponse(data, selectedIndex);
    });
  }

  function submitEssay() {
    if (_locked) return;
    var input = QuizApi.byId('essay-input');
    var answer = input.value;
    if (!answer || answer.replace(/\s+/g, '') === '') {
      QuizApp.showAlert('Tulis jawabanmu dulu ya sebelum mengirim.', 'info');
      return;
    }

    _locked = true;
    input.disabled = true;
    QuizApi.byId('btn-submit-essay').disabled = true;
    QuizApp.hideAlert();

    var q = _questions[_index];
    var payload = {
      sessionId: _sessionId,
      questionId: q.id,
      essayAnswer: answer
    };

    QuizApi.request('POST', '/quiz/api/play/answer', payload, function (err, data) {
      if (err) {
        _locked = false;
        input.disabled = false;
        QuizApi.byId('btn-submit-essay').disabled = false;
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      handleAnswerResponse(data, -1);
    });
  }

  function handleAnswerResponse(data, selectedIndex) {
    if (data && data.timeExpired) {
      stopAutoNext();
      stopCountdown();
      var fbExp = QuizApi.byId('answer-feedback');
      if (fbExp) {
        fbExp.className = 'feedback-bar fb-wrong';
        fbExp.innerHTML = '&#9201; Waktu pengerjaan telah habis! Menghitung hasil akhir...';
      }
      finishSession();
      return;
    }

    QuizApi.byId('hud-score').innerHTML = 'Skor: ' + data.totalScore;
    if (data.streak >= 2) {
      var streakEl = QuizApi.byId('hud-streak');
      streakEl.innerHTML = 'Streak x' + (data.streak >= 5 ? 3 : (data.streak >= 3 ? 2 : 1)) + ' (' + data.streak + ')';
      streakEl.className = 'hud-pill hud-green';
    } else {
      QuizApi.byId('hud-streak').className = 'hud-pill hud-green hidden';
    }

    if (data.lives) {
      QuizMenu.renderLives(data.lives);
    }

    var fb = QuizApi.byId('answer-feedback');
    var nextBtn = QuizApi.byId('btn-next-question');
    _outOfLives = !!data.outOfLives;

    if (data.isCorrect) {
      fb.className = 'feedback-bar fb-correct';
      fb.innerHTML = '&#10004; ' + QuizApi.escapeHtml(data.feedback) + ' (+' + data.pointsEarned + ' poin)';

      // Jika Pilihan Ganda benar -> berkedip berwarna hijau!
      if (selectedIndex >= 0) {
        blinkGreen(selectedIndex);
      }

      // Jawaban benar langsung lanjut ke soal berikutnya tanpa tombol next
      nextBtn.className = 'btn btn-green hidden';
      stopAutoNext();
      _autoNextTimer = setTimeout(function () {
        _autoNextTimer = null;
        nextQuestion();
      }, 750);
    } else {
      // Jika salah -> tandai tombol yang dipilih saja, TIDAK menampilkan jawaban yang benar!
      fb.className = 'feedback-bar fb-wrong';
      fb.innerHTML = '&#10006; ' + QuizApi.escapeHtml(data.feedback);

      if (selectedIndex >= 0) {
        var wrongBtn = QuizApi.byId('opt-btn-' + selectedIndex);
        if (wrongBtn) {
          wrongBtn.className = wrongBtn.className + ' option-wrong';
        }
      }

      // Khusus jawaban salah, tampilkan tombol berikutnya
      if (data.outOfLives) {
        nextBtn.innerHTML = 'Nyawa Habis — Lihat Hasil &raquo;';
        nextBtn.className = 'btn btn-orange';
      } else if (_index >= _questions.length - 1) {
        nextBtn.innerHTML = 'Selesaikan &amp; Lihat Bintang &#9733; &raquo;';
        nextBtn.className = 'btn btn-gold';
      } else {
        nextBtn.innerHTML = 'Soal Berikutnya &raquo;';
        nextBtn.className = 'btn btn-green';
      }
    }
  }

  function blinkGreen(optionIndex) {
    var btn = QuizApi.byId('opt-btn-' + optionIndex);
    if (!btn) return;
    var baseClass = btn.className;
    var step = 0;
    btn.className = baseClass + ' option-blink-green';

    _blinkTimer = setInterval(function () {
      step++;
      if (step >= 6) {
        stopBlink();
        btn.className = baseClass + ' option-blink-green';
        return;
      }
      if (step % 2 === 1) {
        btn.className = baseClass + ' option-blink-flash';
      } else {
        btn.className = baseClass + ' option-blink-green';
      }
    }, 120);
  }

  function stopBlink() {
    if (_blinkTimer) {
      clearInterval(_blinkTimer);
      _blinkTimer = null;
    }
  }

  function stopAutoNext() {
    if (_autoNextTimer) {
      clearTimeout(_autoNextTimer);
      _autoNextTimer = null;
    }
  }

  function disableOptionButtons() {
    var q = _questions[_index];
    var count = (q && q.options) ? q.options.length : 0;
    for (var i = 0; i < count; i++) {
      var b = QuizApi.byId('opt-btn-' + i);
      if (b) b.disabled = true;
    }
  }

  function nextQuestion() {
    stopBlink();
    stopAutoNext();

    if (_outOfLives || _index >= _questions.length - 1) {
      finishSession();
      return;
    }
    _index++;
    renderQuestion();
  }

  function finishSession() {
    if (_finishing) return;
    _finishing = true;
    stopBlink();
    stopAutoNext();
    stopCountdown();
    QuizApi.request('POST', '/quiz/api/play/finish', { sessionId: _sessionId }, function (err, data) {
      _finishing = false;
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        QuizApp.showMenu();
        return;
      }

      if (data.lives) QuizMenu.renderLives(data.lives);

      QuizApi.byId('result-title').innerHTML = QuizApi.escapeHtml(data.subjectName + ' — ' + data.chapterTitle);
      var starMult = data.starMultiplier || 1;
      if (starMult > 1) {
        QuizApi.byId('result-stars').innerHTML = '&#9733; ' + data.starsEarned + ' / ' + data.maxStars + ' <span class="pill pill-yellow" style="font-size:14px;vertical-align:middle;">' + starMult + '&times; Bonus Bintang!</span>';
      } else {
        QuizApi.byId('result-stars').innerHTML = QuizApi.renderStarsHtml(data.starsEarned, data.maxStars);
      }
      QuizApi.byId('res-score').innerHTML = String(data.totalScore);
      QuizApi.byId('res-accuracy').innerHTML = data.accuracyPercent + '%';
      QuizApi.byId('res-correct').innerHTML = data.correctTotal + ' / ' + data.totalQuestions;

      var baseSt = (typeof data.baseStars !== 'undefined' && data.baseStars !== null) ? data.baseStars : data.starsEarned;
      var sub = baseSt >= 3
        ? 'Luar biasa! Kamu meraih 3 Bintang Penuh' + (starMult > 1 ? (' (' + data.starsEarned + ' Bintang total dengan ' + starMult + 'x bonus)!') : '!')
        : (baseSt === 2
          ? 'Hebat! Kamu meraih ' + data.starsEarned + ' Bintang, sedikit lagi sempurna!'
          : (baseSt === 1
            ? 'Bagus! Sesi selesai dengan ' + data.starsEarned + ' Bintang. Yuk tingkatkan lagi!'
            : 'Tetap semangat! Coba ulangi lagi untuk meraih Bintang pertamamu!'));
      var timeNote = '';
      if (data.timeLimitSeconds && data.timeLimitSeconds > 0) {
        var elap = data.elapsedSeconds || 0;
        timeNote = ' | &#9201; Waktu: ' + formatCountdown(elap) + ' / ' + formatCountdown(data.timeLimitSeconds) + (data.timedOut ? ' (Waktu Habis)' : '');
      }
      QuizApi.byId('result-subtitle').innerHTML = sub + (data.isNewBest ? ' &#127775; (Rekor Baru!)' : '') + timeNote;

      var promoEl = QuizApi.byId('result-tier-promo');
      if (promoEl) {
        if (data.tierPromoted && data.tierMessage) {
          promoEl.innerHTML = '&#127881; ' + QuizApi.escapeHtml(data.tierMessage);
          promoEl.className = 'info-banner';
        } else if (data.proTier) {
          promoEl.innerHTML = 'Tingkat Saat Ini: <strong>' + QuizApi.escapeHtml(data.proTier.currentTier) + '</strong> &bull; Akumulasi: <strong>' + data.proTier.earnedStars + '/' + data.proTier.expertStarsRequired + ' &#9733;</strong> (' + data.proTier.progressPercent + '%)';
          promoEl.className = 'info-banner';
        } else {
          promoEl.className = 'info-banner hidden';
        }
      }
      if (data.proTier && data.proTier.currentTier) {
        var storedU = QuizApi.getStoredUser();
        if (storedU) {
          storedU.proTier = data.proTier.currentTier;
          QuizApi.updateStoredUser(storedU);
          QuizApp.updateTopBar(storedU);
        }
      }

      var nextWrap = QuizApi.byId('result-next-wrap');
      var nextBtn = QuizApi.byId('btn-next-session');
      if (data.nextChapter && data.nextChapter.subjectId && data.nextChapter.chapterId) {
        _nextChapter = data.nextChapter;
        if (nextBtn) {
          var semLabel = data.nextChapter.semester ? (' (Sem ' + data.nextChapter.semester + ')') : '';
          nextBtn.innerHTML = '&#9654; Lanjut Sesi Berikutnya: ' + QuizApi.escapeHtml(data.nextChapter.title) + semLabel;
        }
        if (nextWrap) {
          nextWrap.className = 'result-next-wrap';
        }
      } else {
        _nextChapter = null;
        if (nextWrap) {
          nextWrap.className = 'result-next-wrap hidden';
        }
      }

      var curUser = QuizApi.getStoredUser();
      var isUmumUser = curUser && curUser.educationLevel === 'UMUM';
      var resMenuBtn = QuizApi.byId('btn-result-menu');
      var resHofBtn = QuizApi.byId('btn-result-hof');
      if (resMenuBtn) {
        resMenuBtn.innerHTML = isUmumUser ? '&#127760; Kembali ke Dashboard' : '&#128218; Pilih Bab Lain';
      }
      if (resHofBtn) {
        resHofBtn.className = isUmumUser ? 'btn btn-gold btn-lg hidden' : 'btn btn-gold btn-lg';
      }

      QuizApp.showView('view-result');
    });
  }

  function startNextSession() {
    if (!_nextChapter || !_nextChapter.subjectId || !_nextChapter.chapterId) {
      QuizApp.showMenu();
      return;
    }
    start(_nextChapter.subjectId, _nextChapter.chapterId, _requestedQuestionCount);
  }

  function startFinalExam(subjectId) {
    start(subjectId, 0, 0, 'final_exam');
  }

  function confirmExit() {
    stopBlink();
    if (window.confirm('Yakin ingin keluar dari kuis ini? Progres sesi berjalan tidak akan disimpan.')) {
      stopAutoNext();
      stopCountdown();
      QuizApp.showMenu();
    }
  }

  return {
    start: start,
    startFinalExam: startFinalExam,
    pickOption: pickOption,
    submitEssay: submitEssay,
    nextQuestion: nextQuestion,
    startNextSession: startNextSession,
    confirmExit: confirmExit
  };
})();
