/* Pure ES5 Auth, Access Mode Choice (UMUM vs SCHOOL), School Profile Auto-Sync & Graduation */
var QuizAuth = (function () {
  var _accessMode = 'SCHOOL';

  function levelForGrade(grade) {
    var g = parseInt(grade, 10);
    if (g >= 1 && g <= 6) return 'SD';
    if (g >= 7 && g <= 9) return 'SMP';
    if (g >= 10 && g <= 12) return 'SMA';
    return 'SD';
  }

  function defaultGradeForLevel(level) {
    if (level === 'SMP') return 7;
    if (level === 'SMA') return 10;
    return 1;
  }

  function backToModeChoice() {
    QuizApp.hideAlert();
    var modePanel = QuizApi.byId('mode-choice-panel');
    var formPanel = QuizApi.byId('auth-form-panel');
    if (modePanel) modePanel.className = '';
    if (formPanel) formPanel.className = 'welcome-grid clearfix hidden';
    QuizApp.applyTheme('SD');
  }

  function selectAccessMode(mode) {
    _accessMode = (mode === 'UMUM') ? 'UMUM' : 'SCHOOL';
    QuizApp.hideAlert();

    var modePanel = QuizApi.byId('mode-choice-panel');
    var formPanel = QuizApi.byId('auth-form-panel');
    if (modePanel) modePanel.className = 'hidden';
    if (formPanel) formPanel.className = 'welcome-grid clearfix';

    var schoolFields = QuizApi.byId('reg-school-fields');
    var banner = QuizApi.byId('selected-mode-banner');
    var heroIcon = QuizApi.byId('auth-hero-icon');
    var heroTitle = QuizApi.byId('auth-hero-title');
    var heroSub = QuizApi.byId('auth-hero-sub');
    var regBtn = QuizApi.byId('btn-register-submit');

    if (_accessMode === 'UMUM') {
      if (schoolFields) schoolFields.className = 'hidden';
      if (banner) banner.innerHTML = '&#127760; Mode Terpilih: <strong>Akses Ilmu Umum</strong> (Langsung ke Dashboard Aturan, Statistik Nilai &amp; List Kategori)';
      if (heroIcon) heroIcon.innerHTML = '&#127760;';
      if (heroTitle) heroTitle.innerHTML = 'Daftar Akun Ilmu Umum';
      if (heroSub) heroSub.innerHTML = 'Buat akun singkat untuk langsung mengakses Dashboard Ilmu Umum berisi aturan main, statistik nilaimu, dan daftar kategori kuis.';
      if (regBtn) regBtn.innerHTML = 'DAFTAR &amp; BUKA DASHBOARD UMUM &raquo;';
      QuizApp.applyTheme('UMUM');
    } else {
      if (schoolFields) schoolFields.className = '';
      if (banner) banner.innerHTML = '&#127979; Mode Terpilih: <strong>Pelajaran Sekolah Berdasarkan Kelas</strong> (SD, SMP, SMA)';
      if (heroIcon) heroIcon.innerHTML = '&#127891;';
      if (heroTitle) heroTitle.innerHTML = 'Daftar Pelajaran Berdasarkan Kelas';
      if (heroSub) heroSub.innerHTML = 'Pilih jenjang &amp; kelasmu sekarang. Saat nanti lulus/naik kelas, akunmu dapat diperbarui naik ke jenjang berikutnya!';
      if (regBtn) regBtn.innerHTML = 'DAFTAR &amp; LANJUTKAN &raquo;';
      onRegisterLevelChange();
    }

    switchTab('register');
  }

  function openLoginDirectly() {
    QuizApp.hideAlert();
    var modePanel = QuizApi.byId('mode-choice-panel');
    var formPanel = QuizApi.byId('auth-form-panel');
    if (modePanel) modePanel.className = 'hidden';
    if (formPanel) formPanel.className = 'welcome-grid clearfix';
    var banner = QuizApi.byId('selected-mode-banner');
    if (banner) banner.innerHTML = '&#128273; Masuk dengan akun yang sudah terdaftar (Ilmu Umum maupun Pelajaran Sekolah).';
    switchTab('login');
  }

  function switchTab(mode) {
    var regForm = QuizApi.byId('form-register');
    var logForm = QuizApi.byId('form-login');
    var tabReg = QuizApi.byId('tab-register');
    var tabLog = QuizApi.byId('tab-login');
    QuizApp.hideAlert();

    if (mode === 'login') {
      regForm.className = 'hidden';
      logForm.className = '';
      tabReg.className = 'tab-btn';
      tabLog.className = 'tab-btn tab-active';
    } else {
      regForm.className = '';
      logForm.className = 'hidden';
      tabReg.className = 'tab-btn tab-active';
      tabLog.className = 'tab-btn';
    }
  }

  function onRegisterLevelChange() {
    var lvlEl = QuizApi.byId('reg-level');
    var gradeSel = QuizApi.byId('reg-grade');
    if (!lvlEl || !gradeSel) return;
    var lvl = lvlEl.value;
    var html = '<option value="*">* (Semua Kelas)</option>';
    if (lvl === 'SMP') {
      html += '<option value="7" selected>Kelas 7</option>';
      html += '<option value="8">Kelas 8</option>';
      html += '<option value="9">Kelas 9</option>';
    } else if (lvl === 'SMA') {
      html += '<option value="10" selected>Kelas 10</option>';
      html += '<option value="11">Kelas 11</option>';
      html += '<option value="12">Kelas 12</option>';
    } else {
      html += '<option value="1" selected>Kelas 1</option>';
      html += '<option value="2">Kelas 2</option>';
      html += '<option value="3">Kelas 3</option>';
      html += '<option value="4">Kelas 4</option>';
      html += '<option value="5">Kelas 5</option>';
      html += '<option value="6">Kelas 6</option>';
    }
    gradeSel.innerHTML = html;
    QuizApp.applyTheme(lvl);
  }

  function submitRegister(ev) {
    if (ev && ev.preventDefault) ev.preventDefault();
    QuizApp.hideAlert();

    var passwordVal = QuizApi.byId('reg-password').value;
    var confirmEl = QuizApi.byId('reg-password-confirm');
    var confirmVal = confirmEl ? confirmEl.value : passwordVal;

    if (passwordVal.length < 6) {
      QuizApp.showAlert('Password minimal 6 karakter.', 'error');
      return false;
    }
    if (passwordVal !== confirmVal) {
      QuizApp.showAlert('Konfirmasi password tidak sama dengan password. Mohon ketik ulang dengan benar.', 'error');
      if (confirmEl && confirmEl.focus) confirmEl.focus();
      return false;
    }

    var eduLevel = (_accessMode === 'UMUM') ? 'UMUM' : QuizApi.byId('reg-level').value;
    var gradeNum = 0;
    if (_accessMode !== 'UMUM') {
      var regGradeEl = QuizApi.byId('reg-grade');
      var gradeVal = regGradeEl ? regGradeEl.value : '1';
      gradeNum = (gradeVal === '*' || gradeVal === '0') ? 0 : parseInt(gradeVal, 10);
    }

    var payload = {
      fullName: QuizApi.byId('reg-name').value,
      phone: QuizApi.byId('reg-phone').value,
      email: QuizApi.byId('reg-email').value,
      password: passwordVal,
      confirmPassword: confirmVal,
      educationLevel: eduLevel,
      gradeLevel: gradeNum
    };

    var btn = QuizApi.byId('btn-register-submit');
    btn.disabled = true;
    btn.innerHTML = 'Mendaftar...';

    QuizApi.request('POST', '/quiz/api/auth/register', payload, function (err, data) {
      btn.disabled = false;
      btn.innerHTML = (_accessMode === 'UMUM') ? 'DAFTAR &amp; BUKA DASHBOARD UMUM &raquo;' : 'DAFTAR &amp; LANJUTKAN &raquo;';
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      QuizApi.setSession(data.token, data.user);
      QuizApp.onAuthenticated(data.user, data.message || 'Pendaftaran berhasil!');
    });

    return false;
  }

  function submitLogin(ev) {
    if (ev && ev.preventDefault) ev.preventDefault();
    QuizApp.hideAlert();

    var payload = {
      identifier: QuizApi.byId('login-id').value,
      password: QuizApi.byId('login-password').value
    };

    var btn = QuizApi.byId('btn-login-submit');
    btn.disabled = true;
    btn.innerHTML = 'Masuk...';

    QuizApi.request('POST', '/quiz/api/auth/login', payload, function (err, data) {
      btn.disabled = false;
      btn.innerHTML = 'MASUK &amp; MULAI BERMAIN &raquo;';
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      QuizApi.setSession(data.token, data.user);
      QuizApp.onAuthenticated(data.user, null);
    });

    return false;
  }

  function prepareProfileForm(user) {
    var lvl = (user && user.educationLevel) ? user.educationLevel : 'SD';
    if (lvl === 'UMUM') lvl = 'SD';
    var grade = '1';
    if (user && typeof user.gradeLevel !== 'undefined' && user.gradeLevel !== null) {
      grade = (user.gradeLevel === 0) ? '*' : String(user.gradeLevel);
    } else {
      grade = String(defaultGradeForLevel(lvl));
    }
    var pubCfg = (QuizApp && QuizApp.getPublicConfig) ? QuizApp.getPublicConfig() : null;
    var defaultSchool = (pubCfg && pubCfg.schoolNameDefault) ? pubCfg.schoolNameDefault : 'SDIT Darul Hikmah';
    QuizApi.byId('prof-level-display').value = lvl;
    QuizApi.byId('prof-grade').value = grade;
    QuizApi.byId('prof-school').value = (user && user.schoolName) ? user.schoolName : defaultSchool;
    QuizApi.byId('prof-teacher').value = (user && user.homeroomTeacher) ? user.homeroomTeacher : '';
    QuizApi.byId('profile-sync-banner').className = 'info-banner hidden';
  }

  function onProfileLevelChange() {
    var levelSel = QuizApi.byId('prof-level-display');
    var gradeSel = QuizApi.byId('prof-grade');
    var chosenLevel = levelSel.value;
    var currentGradeLevel = levelForGrade(gradeSel.value);

    if (currentGradeLevel !== chosenLevel) {
      gradeSel.value = String(defaultGradeForLevel(chosenLevel));
      showSyncNotice('Jenjang dipilih ' + chosenLevel + ', kelas otomatis diarahkan ke Kelas ' + gradeSel.value + '.');
    }
    QuizApp.applyTheme(chosenLevel);
  }

  function onProfileGradeChange() {
    var levelSel = QuizApi.byId('prof-level-display');
    var gradeSel = QuizApi.byId('prof-grade');
    if (gradeSel.value === '*' || gradeSel.value === '0') {
      QuizApi.byId('profile-sync-banner').className = 'info-banner hidden';
      return;
    }
    var grade = parseInt(gradeSel.value, 10);
    var expectedLevel = levelForGrade(grade);
    var prevLevel = levelSel.value;

    // Aturan Auto-Revert: misal dropdown SMP (kelas 7-9) lalu user pilih Kelas 1 -> kembali ke SD
    if (prevLevel !== expectedLevel) {
      levelSel.value = expectedLevel;
      QuizApp.applyTheme(expectedLevel);
      showSyncNotice('Kelas ' + grade + ' termasuk jenjang ' + expectedLevel + ' — jenjang otomatis disesuaikan dari ' + prevLevel + ' kembali ke ' + expectedLevel + '!');
    } else {
      QuizApi.byId('profile-sync-banner').className = 'info-banner hidden';
    }
  }

  function showSyncNotice(msg) {
    var banner = QuizApi.byId('profile-sync-banner');
    banner.innerHTML = '&#128260; ' + QuizApi.escapeHtml(msg);
    banner.className = 'info-banner';
  }

  function submitSchoolProfile(ev) {
    if (ev && ev.preventDefault) ev.preventDefault();
    QuizApp.hideAlert();

    var gradeVal = QuizApi.byId('prof-grade').value;
    var gradeNum = (gradeVal === '*' || gradeVal === '0') ? 0 : parseInt(gradeVal, 10);

    var payload = {
      schoolName: QuizApi.byId('prof-school').value,
      gradeLevel: gradeNum,
      homeroomTeacher: QuizApi.byId('prof-teacher').value
    };

    var btn = QuizApi.byId('btn-profile-submit');
    btn.disabled = true;
    btn.innerHTML = 'Menyimpan...';

    QuizApi.request('PUT', '/quiz/api/profile/school', payload, function (err, data) {
      btn.disabled = false;
      btn.innerHTML = 'SIMPAN PROFIL &amp; PILIH MAPEL &raquo;';
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      QuizApi.updateStoredUser(data.user);
      var msg = data.levelAdjusted && data.adjustmentMessage
        ? data.adjustmentMessage
        : 'Profil sekolah tersimpan! Ayo pilih mata pelajaran.';
      QuizApp.onAuthenticated(data.user, msg);
    });

    return false;
  }

  function prepareGraduateForm(user, nextPromotion, history) {
    var curEl = QuizApi.byId('grad-current-info');
    var nextEl = QuizApi.byId('grad-next-info');
    var submitBtn = QuizApi.byId('btn-graduate-submit');

    var curGrade = (user && user.gradeLevel && user.gradeLevel > 0) ? ('Kelas ' + user.gradeLevel) : 'Semua Kelas (*)';
    if (curEl) {
      curEl.innerHTML = 'Status Saat Ini: <strong>' + QuizApi.escapeHtml(user.educationLevel) + ' &mdash; ' + curGrade + '</strong>' + (user.schoolName ? ' (' + QuizApi.escapeHtml(user.schoolName) + ')' : '');
    }

    if (nextPromotion && nextPromotion.canPromote) {
      var nextGradeLabel = (nextPromotion.nextGrade && nextPromotion.nextGrade > 0) ? ('Kelas ' + nextPromotion.nextGrade) : 'Akses Ilmu Umum';
      if (nextEl) {
        nextEl.innerHTML = 'Tujuan Kenaikan Otomatis: &#10145; <strong>' + QuizApi.escapeHtml(nextPromotion.nextLevel) + ' (' + nextGradeLabel + ')</strong>';
      }
      if (submitBtn) submitBtn.disabled = false;
    } else {
      if (nextEl) {
        nextEl.innerHTML = QuizApi.escapeHtml(nextPromotion ? nextPromotion.previewMessage : 'Tidak tersedia kenaikan kelas.');
      }
      if (submitBtn) submitBtn.disabled = true;
    }

    var histWrap = QuizApi.byId('grad-history-wrap');
    var histList = QuizApi.byId('grad-history-list');
    if (histWrap && histList) {
      if (history && history.length > 0) {
        var html = '';
        for (var i = 0; i < history.length; i++) {
          var h = history[i];
          var fG = h.fromGrade ? (' Kls ' + h.fromGrade) : '';
          var tG = h.toGrade ? (' Kls ' + h.toGrade) : '';
          html += '<div class="grad-history-item">';
          html += '<strong>' + QuizApi.escapeHtml(h.fromLevel + fG) + ' &rarr; ' + QuizApi.escapeHtml(h.toLevel + tG) + '</strong>';
          if (h.academicYear) html += ' &bull; TA ' + QuizApi.escapeHtml(h.academicYear);
          if (h.note) html += '<br><span>' + QuizApi.escapeHtml(h.note) + '</span>';
          html += '</div>';
        }
        histList.innerHTML = html;
        histWrap.className = 'grad-history-wrap';
      } else {
        histWrap.className = 'grad-history-wrap hidden';
      }
    }
  }

  function submitGraduation(ev) {
    if (ev && ev.preventDefault) ev.preventDefault();
    QuizApp.hideAlert();

    var payload = {
      academicYear: QuizApi.byId('grad-year').value,
      note: QuizApi.byId('grad-note').value,
      newSchoolName: QuizApi.byId('grad-new-school').value,
      newHomeroomTeacher: QuizApi.byId('grad-new-teacher').value
    };

    var btn = QuizApi.byId('btn-graduate-submit');
    btn.disabled = true;
    btn.innerHTML = 'Memproses Kenaikan Jenjang...';

    QuizApi.request('POST', '/quiz/api/profile/graduate', payload, function (err, data) {
      btn.disabled = false;
      btn.innerHTML = '&#127891; KONFIRMASI KELULUSAN &amp; NAIK JENJANG &raquo;';
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      QuizApi.updateStoredUser(data.user);
      QuizApi.byId('grad-note').value = '';
      QuizApi.byId('grad-new-school').value = '';
      QuizApi.byId('grad-new-teacher').value = '';
      var filterEl = QuizApi.byId('menu-grade-filter');
      if (filterEl) filterEl.removeAttribute('data-loaded');
      QuizApp.onAuthenticated(data.user, data.message || 'Selamat! Jenjang akun kamu berhasil diperbarui.');
    });

    return false;
  }

  return {
    backToModeChoice: backToModeChoice,
    selectAccessMode: selectAccessMode,
    openLoginDirectly: openLoginDirectly,
    switchTab: switchTab,
    onRegisterLevelChange: onRegisterLevelChange,
    submitRegister: submitRegister,
    submitLogin: submitLogin,
    prepareProfileForm: prepareProfileForm,
    onProfileLevelChange: onProfileLevelChange,
    onProfileGradeChange: onProfileGradeChange,
    submitSchoolProfile: submitSchoolProfile,
    prepareGraduateForm: prepareGraduateForm,
    submitGraduation: submitGraduation
  };
})();
