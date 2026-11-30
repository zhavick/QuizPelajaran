/* Pure ES5 Auth & School Profile Auto-Sync (SD 1-6, SMP 7-9, SMA 10-12) */
var QuizAuth = (function () {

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

    var regGradeEl = QuizApi.byId('reg-grade');
    var gradeVal = regGradeEl ? regGradeEl.value : '1';
    var gradeNum = (gradeVal === '*' || gradeVal === '0') ? 0 : parseInt(gradeVal, 10);

    var payload = {
      fullName: QuizApi.byId('reg-name').value,
      phone: QuizApi.byId('reg-phone').value,
      email: QuizApi.byId('reg-email').value,
      password: QuizApi.byId('reg-password').value,
      educationLevel: QuizApi.byId('reg-level').value,
      gradeLevel: gradeNum
    };

    var btn = QuizApi.byId('btn-register-submit');
    btn.disabled = true;
    btn.innerHTML = 'Mendaftar...';

    QuizApi.request('POST', '/quiz/api/auth/register', payload, function (err, data) {
      btn.disabled = false;
      btn.innerHTML = 'DAFTAR &amp; LANJUTKAN &raquo;';
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }
      QuizApi.setSession(data.token, data.user);
      QuizApp.onAuthenticated(data.user, 'Pendaftaran berhasil! Sekarang lengkapi data sekolahmu ya.');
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
    var grade = '1';
    if (user && typeof user.gradeLevel !== 'undefined' && user.gradeLevel !== null) {
      grade = (user.gradeLevel === 0) ? '*' : String(user.gradeLevel);
    } else {
      grade = String(defaultGradeForLevel(lvl));
    }
    QuizApi.byId('prof-level-display').value = lvl;
    QuizApi.byId('prof-grade').value = grade;
    QuizApi.byId('prof-school').value = (user && user.schoolName) ? user.schoolName : 'SDIT Darul Hikmah';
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

  return {
    switchTab: switchTab,
    onRegisterLevelChange: onRegisterLevelChange,
    submitRegister: submitRegister,
    submitLogin: submitLogin,
    prepareProfileForm: prepareProfileForm,
    onProfileLevelChange: onProfileLevelChange,
    onProfileGradeChange: onProfileGradeChange,
    submitSchoolProfile: submitSchoolProfile
  };
})();
