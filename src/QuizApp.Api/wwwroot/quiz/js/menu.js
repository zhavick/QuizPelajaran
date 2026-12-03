/* Pure ES5 Menu Mapel, Semester/Bab, Status Bintang & 5 Nyawa Global */
var QuizMenu = (function () {
  var _subjects = [];
  var _selectedSubject = null;
  var _selectedSemester = 1;
  var _semesterView = 'all';
  var _lifeStatus = null;
  var _lifeInterval = null;

  function loadSubjects(overrideGrade) {
    var user = QuizApi.getStoredUser();
    if (!user) return;

    updateGreeting(user);
    QuizApi.byId('subject-list').innerHTML = '<p style="padding:16px;">Memuat mata pelajaran...</p>';
    QuizApi.byId('chapter-section').className = 'section-box hidden';

    var filterEl = QuizApi.byId('menu-grade-filter');
    var selectedGrade = '*';

    if (typeof overrideGrade !== 'undefined') {
      selectedGrade = overrideGrade;
      if (filterEl) filterEl.value = overrideGrade;
    } else if (filterEl) {
      if (!filterEl.getAttribute('data-loaded')) {
        filterEl.setAttribute('data-loaded', '1');
        selectedGrade = (user.gradeLevel && user.gradeLevel > 0) ? String(user.gradeLevel) : '*';
        filterEl.value = selectedGrade;
      } else {
        selectedGrade = filterEl.value;
      }
    } else if (user.gradeLevel && user.gradeLevel > 0) {
      selectedGrade = String(user.gradeLevel);
    }

    var url = '/quiz/api/subjects' + (selectedGrade ? '?grade=' + encodeURIComponent(selectedGrade) : '');
    QuizApi.request('GET', url, null, function (err, data) {
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      _subjects = data.subjects || [];
      QuizApi.byId('menu-level-badge').innerHTML = QuizApi.escapeHtml(data.level);
      renderLives(data.lives);
      renderSubjects();
    });
  }

  function onGradeFilterChange() {
    var filterEl = QuizApi.byId('menu-grade-filter');
    var val = filterEl ? filterEl.value : '*';
    loadSubjects(val);
  }

  function setSemesterView(view) {
    _semesterView = view;
    var btnAll = QuizApi.byId('tab-sem-all');
    var btn1 = QuizApi.byId('tab-sem-1');
    var btn2 = QuizApi.byId('tab-sem-2');
    if (btnAll) btnAll.className = (view === 'all') ? 'btn btn-orange btn-sm' : 'btn btn-sky btn-sm';
    if (btn1) btn1.className = (view === 1) ? 'btn btn-orange btn-sm' : 'btn btn-sky btn-sm';
    if (btn2) btn2.className = (view === 2) ? 'btn btn-purple btn-sm' : 'btn btn-sky btn-sm';

    if (view === 1 || view === 2) {
      _selectedSemester = view;
    }
    renderSubjects();

    if (_selectedSubject) {
      loadChapters(_selectedSubject.id, _selectedSemester);
    }
  }

  function updateGreeting(user) {
    var lvl = user.educationLevel || 'SD';
    var titleEl = QuizApi.byId('menu-greeting-title');
    var subEl = QuizApi.byId('menu-greeting-sub');
    var gradeText = (user.gradeLevel && user.gradeLevel > 0) ? ('Kelas ' + user.gradeLevel) : 'Semua Kelas';

    if (lvl === 'SD') {
      var schName = user.schoolName || 'SDIT Darul Hikmah';
      titleEl.innerHTML = 'Halo Adik Pintar, ' + QuizApi.escapeHtml(user.fullName) + '! &#127775;';
      subEl.innerHTML = gradeText + ' (' + QuizApi.escapeHtml(schName) + ') — Yuk pilih pelajaran dan kumpulkan Bintang!';
    } else if (lvl === 'SMP') {
      titleEl.innerHTML = 'Siap Taklukkan Tantangan, ' + QuizApi.escapeHtml(user.fullName) + '? &#128640;';
      subEl.innerHTML = 'SMP ' + gradeText + ' (' + QuizApi.escapeHtml(user.schoolName || '') + ') — Pilih mapel &amp; bab semestermu.';
    } else {
      titleEl.innerHTML = 'Tunjukkan Prestasimu, ' + QuizApi.escapeHtml(user.fullName) + '! &#127942;';
      subEl.innerHTML = 'SMA ' + gradeText + ' (' + QuizApi.escapeHtml(user.schoolName || '') + ') — Selesaikan bab semester dan raih puncak Hall of Fame.';
    }
  }

  function renderSubjectCards(semesterNum, colorOffset) {
    var html = '';
    for (var i = 0; i < _subjects.length; i++) {
      var s = _subjects[i];
      var colorClass = 'sub-color-' + ((i + (colorOffset || 0)) % 6);
      var isSelected = _selectedSubject && _selectedSubject.id === s.id && _selectedSemester === semesterNum;
      var selectedClass = isSelected ? ' selected-subject' : '';

      var semChapters = (semesterNum === 1) ? s.sem1Chapters : s.sem2Chapters;
      if (typeof semChapters === 'undefined' || semChapters === null) semChapters = 2;
      if (semChapters <= 0) continue;
      var semCompleted = (semesterNum === 1) ? s.sem1Completed : s.sem2Completed;
      if (typeof semCompleted === 'undefined' || semCompleted === null) semCompleted = 0;
      var semStars = (semesterNum === 1) ? s.sem1Stars : s.sem2Stars;
      if (typeof semStars === 'undefined' || semStars === null) semStars = 0;

      var semBadgeClass = (semesterNum === 1) ? 'pill pill-orange' : 'pill pill-purple';
      var semBadgeText = (semesterNum === 1) ? 'Semester 1 (Ganjil)' : 'Semester 2 (Genap)';
      var babRangeText = (semesterNum === 1) ? 'Bab 1 & 2' : 'Bab 3 & 4';

      html += '<div class="subject-card ' + colorClass + selectedClass + '" onclick="QuizMenu.selectSubjectAndSemester(' + s.id + ', ' + semesterNum + ')" style="cursor:pointer;">';
      html += '<div style="margin-bottom:6px;"><span class="' + semBadgeClass + '" style="font-size:11px;padding:2px 8px;">' + semBadgeText + '</span></div>';
      html += '<div class="subject-name">' + QuizApi.escapeHtml(s.name) + '</div>';
      html += '<div class="subject-meta">' + babRangeText + ' &bull; Tuntas: ' + semCompleted + '/' + semChapters + '</div>';
      html += '<div class="subject-meta">&#9733; ' + semStars + ' Bintang</div>';
      html += '<div style="margin-top:8px;"><span class="btn btn-sm" style="background:#FFFFFF;color:#1E293B;font-weight:bold;padding:3px 8px;border-radius:6px;display:inline-block;font-size:12px;">Buka Bab Pelajaran &raquo;</span></div>';
      html += '</div>';
    }
    return html;
  }

  function renderSubjects() {
    var wrap = QuizApi.byId('subject-list');
    if (_subjects.length === 0) {
      wrap.innerHTML = '<p style="padding:16px;">Belum ada mata pelajaran untuk pilihan ini. Pilih tanda bintang (*) untuk menampilkan semua kelas.</p>';
      return;
    }

    var html = '';
    if (_semesterView === 1 || _semesterView === 'all') {
      html += '<div class="semester-block">';
      html += '  <div class="semester-header-bar ganjil-bar clearfix">';
      html += '    <span class="semester-pill pill-orange">&#128216; SEMESTER 1 (GANJIL)</span>';
      html += '    <span class="semester-note">Materi Pembelajaran Bab 1 &amp; 2 (Penilaian Tengah Semester &amp; Akhir Semester Ganjil)</span>';
      html += '  </div>';
      html += '  <div class="subject-grid clearfix">';
      html += renderSubjectCards(1, 0);
      html += '  </div>';
      html += '</div>';
    }

    if (_semesterView === 'all') {
      html += '<div class="semester-divider-line"></div>';
    }

    if (_semesterView === 2 || _semesterView === 'all') {
      html += '<div class="semester-block">';
      html += '  <div class="semester-header-bar genap-bar clearfix">';
      html += '    <span class="semester-pill pill-purple">&#128217; SEMESTER 2 (GENAP)</span>';
      html += '    <span class="semester-note">Materi Pembelajaran Bab 3 &amp; 4 (Penilaian Tengah Semester &amp; Kenaikan Kelas)</span>';
      html += '  </div>';
      html += '  <div class="subject-grid clearfix">';
      html += renderSubjectCards(2, 3);
      html += '  </div>';
      html += '</div>';
    }

    wrap.innerHTML = html;
  }

  function selectSubjectAndSemester(subjectId, semester) {
    _selectedSemester = semester || 1;
    for (var i = 0; i < _subjects.length; i++) {
      if (_subjects[i].id === subjectId) {
        _selectedSubject = _subjects[i];
        break;
      }
    }
    if (!_selectedSubject) return;
    renderSubjects();
    selectSemester(_selectedSemester);

    var chSec = QuizApi.byId('chapter-section');
    if (chSec && chSec.scrollIntoView) {
      chSec.scrollIntoView(true);
    }
  }

  function selectSubject(subjectId) {
    selectSubjectAndSemester(subjectId, _selectedSemester || 1);
  }

  function selectSemester(sem) {
    _selectedSemester = sem;
    var btn1 = QuizApi.byId('sem-btn-1');
    var btn2 = QuizApi.byId('sem-btn-2');
    if (btn1) btn1.className = sem === 1 ? 'btn btn-orange btn-sm' : 'btn btn-sky btn-sm';
    if (btn2) btn2.className = sem === 2 ? 'btn btn-orange btn-sm' : 'btn btn-purple btn-sm';
    if (_selectedSubject) {
      loadChapters(_selectedSubject.id, _selectedSemester);
    }
  }

  function loadChapters(subjectId, semester) {
    var sec = QuizApi.byId('chapter-section');
    sec.className = 'section-box';
    QuizApi.byId('selected-subject-title').innerHTML = '&#128218; ' + QuizApi.escapeHtml(_selectedSubject.name) + ' — Semester ' + semester;
    QuizApi.byId('chapter-list').innerHTML = '<p>Memuat daftar bab...</p>';

    QuizApi.request('GET', '/quiz/api/chapters?subjectId=' + subjectId + '&semester=' + semester, null, function (err, data) {
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      renderChapters(data.chapters || []);
    });
  }

  function renderChapters(chapters) {
    var wrap = QuizApi.byId('chapter-list');
    if (chapters.length === 0) {
      wrap.innerHTML = '<p>Belum ada bab aktif pada semester ini.</p>';
      return;
    }

    var earlyMid = [];
    var midLate = [];
    for (var i = 0; i < chapters.length; i++) {
      if (chapters[i].semesterPeriod === 'early_mid') earlyMid.push(chapters[i]);
      else midLate.push(chapters[i]);
    }

    var html = '';
    if (earlyMid.length > 0) {
      html += '<div class="period-heading">&#128216; Periode Awal &ndash; Tengah Semester (UTS)</div>';
      html += renderChapterRows(earlyMid);
    }
    if (midLate.length > 0) {
      html += '<div class="period-heading">&#128217; Periode Tengah &ndash; Akhir Semester (UAS)</div>';
      html += renderChapterRows(midLate);
    }
    wrap.innerHTML = html;
  }

  function renderChapterRows(list) {
    var html = '';
    for (var i = 0; i < list.length; i++) {
      var ch = list[i];
      var doneClass = ch.isCompleted ? ' chapter-done' : '';
      html += '<div class="chapter-row clearfix' + doneClass + '">';
      html += '<div class="chapter-info">';
      html += '<div class="chapter-title">' + QuizApi.escapeHtml(ch.title) + '</div>';
      html += '<div class="chapter-progress">';
      if (ch.isCompleted) {
        html += QuizApi.renderStarsHtml(ch.bestStars, 3) + ' <strong>Tuntas</strong> &bull; Skor Terbaik: <strong>' + ch.bestScore + '</strong> &bull; (' + ch.questionCount + ' soal)';
      } else {
        html += 'Belum diselesaikan &bull; (' + ch.questionCount + ' soal)';
      }
      html += '</div></div>';
      html += '<div class="chapter-action">';
      html += '<button type="button" class="btn btn-green" onclick="QuizGame.start(' + _selectedSubject.id + ', ' + ch.id + ')">' + (ch.isCompleted ? 'Main Lagi' : 'Mulai Kuis') + ' &raquo;</button>';
      html += '</div></div>';
    }
    return html;
  }

  function renderLives(status) {
    if (!status) return;
    _lifeStatus = status;

    var bar = QuizApi.byId('life-bar');
    bar.className = 'life-bar clearfix';
    QuizApi.byId('life-hearts').innerHTML = QuizApi.renderHeartsHtml(status.currentLives, status.maxLives);
    QuizApi.byId('life-text').innerHTML = status.currentLives + ' / ' + status.maxLives;

    var timerEl = QuizApi.byId('life-timer');
    var topupBtn = QuizApi.byId('btn-topup-life');

    if (status.currentLives >= status.maxLives) {
      timerEl.innerHTML = 'Nyawa Penuh!';
      topupBtn.className = 'btn btn-green btn-sm hidden';
    } else if (status.recoverableLives > 0) {
      timerEl.innerHTML = 'Siap klaim +' + status.recoverableLives + ' nyawa!';
      topupBtn.innerHTML = '+ Top-Up (' + status.recoverableLives + ' Nyawa)';
      topupBtn.className = 'btn btn-green btn-sm';
    } else {
      timerEl.innerHTML = '+1 Nyawa: ' + QuizApi.formatDuration(status.nextLifeInSeconds) + ' | Full: ' + QuizApi.formatDuration(status.fullInSeconds);
      topupBtn.className = 'btn btn-green btn-sm hidden';
    }

    startLifeTicker();
  }

  function startLifeTicker() {
    if (_lifeInterval) {
      clearInterval(_lifeInterval);
      _lifeInterval = null;
    }
    if (!_lifeStatus || _lifeStatus.currentLives >= _lifeStatus.maxLives) return;

    _lifeInterval = setInterval(function () {
      if (!_lifeStatus || _lifeStatus.currentLives >= _lifeStatus.maxLives) {
        clearInterval(_lifeInterval);
        _lifeInterval = null;
        return;
      }
      if (_lifeStatus.nextLifeInSeconds > 0) {
        _lifeStatus.nextLifeInSeconds--;
        if (_lifeStatus.fullInSeconds > 0) _lifeStatus.fullInSeconds--;
        if (_lifeStatus.recoverableLives === 0) {
          QuizApi.byId('life-timer').innerHTML = '+1 Nyawa: ' + QuizApi.formatDuration(_lifeStatus.nextLifeInSeconds) + ' | Full: ' + QuizApi.formatDuration(_lifeStatus.fullInSeconds);
        }
      } else {
        refreshLives();
      }
    }, 1000);
  }

  function refreshLives() {
    QuizApi.request('GET', '/quiz/api/lives', null, function (err, data) {
      if (!err && data) renderLives(data);
    });
  }

  function topUpLives() {
    QuizApi.request('POST', '/quiz/api/lives/topup', {}, function (err, data) {
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      if (data.lives) renderLives(data.lives);
      QuizApp.showAlert(data.message, data.added > 0 ? 'success' : 'info');
    });
  }

  return {
    loadSubjects: loadSubjects,
    onGradeFilterChange: onGradeFilterChange,
    setSemesterView: setSemesterView,
    selectSubjectAndSemester: selectSubjectAndSemester,
    selectSubject: selectSubject,
    selectSemester: selectSemester,
    renderLives: renderLives,
    refreshLives: refreshLives,
    topUpLives: topUpLives
  };
})();
