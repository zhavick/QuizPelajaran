/* Pure ES5 App Router & Level-Adaptive Theme Controller (SD, SMP, SMA, UMUM) */
var QuizApp = (function () {
  var VIEWS = ['view-welcome', 'view-profile', 'view-menu', 'view-umum-dashboard', 'view-graduate', 'view-play', 'view-result', 'view-hof'];
  var _publicConfig = {
    appName: 'QuizPelajaran — SDIT Darul Hikmah',
    schoolNameDefault: 'SDIT Darul Hikmah',
    allowRegistration: true,
    maintenanceMode: false
  };

  function getPublicConfig() {
    return _publicConfig;
  }

  function applyPublicConfig(cfg) {
    if (!cfg) return;
    if (cfg.appName) _publicConfig.appName = cfg.appName;
    if (cfg.schoolNameDefault) _publicConfig.schoolNameDefault = cfg.schoolNameDefault;
    if (typeof cfg.allowRegistration !== 'undefined') _publicConfig.allowRegistration = !!cfg.allowRegistration;
    if (typeof cfg.maintenanceMode !== 'undefined') _publicConfig.maintenanceMode = !!cfg.maintenanceMode;

    document.title = _publicConfig.appName;
    var badge = QuizApi.byId('brand-app-badge');
    if (badge) badge.innerHTML = '&#9733; ' + QuizApi.escapeHtml(_publicConfig.appName);
    var welcomeTitle = QuizApi.byId('welcome-app-title');
    if (welcomeTitle) welcomeTitle.innerHTML = 'Selamat Datang di ' + QuizApi.escapeHtml(_publicConfig.appName) + '!';
  }

  function loadPublicConfig() {
    QuizApi.request('GET', '/quiz/api/config/public', null, function (err, data) {
      if (!err && data) {
        applyPublicConfig(data);
      }
    });
  }

  function applyTheme(level) {
    var cls = 'theme-sd';
    if (level === 'SMP') cls = 'theme-smp';
    else if (level === 'SMA') cls = 'theme-sma';
    else if (level === 'UMUM') cls = 'theme-umum';
    document.body.className = cls;
  }

  function showView(viewId) {
    for (var i = 0; i < VIEWS.length; i++) {
      var el = QuizApi.byId(VIEWS[i]);
      if (el) {
        el.className = (VIEWS[i] === viewId) ? 'view-panel' : 'view-panel hidden';
      }
    }
    window.scrollTo(0, 0);
  }

  function showAlert(message, type) {
    var box = QuizApi.byId('global-alert');
    var cls = 'alert-info';
    if (type === 'error') cls = 'alert-error';
    else if (type === 'success') cls = 'alert-success';
    box.className = 'alert-box ' + cls;
    box.innerHTML = QuizApi.escapeHtml(message);
  }

  function hideAlert() {
    var box = QuizApi.byId('global-alert');
    box.className = 'alert-box hidden';
    box.innerHTML = '';
  }

  function updateTopBar(user) {
    var info = QuizApi.byId('top-user-info');
    var btnHof = QuizApi.byId('btn-nav-hof');
    var btnMenu = QuizApi.byId('btn-nav-menu');
    var btnLogout = QuizApi.byId('btn-nav-logout');

    if (user) {
      var isUmum = user.educationLevel === 'UMUM';
      var tierLabel = user.proTier ? user.proTier : 'Beginner Pro';
      var labelSuffix = isUmum ? ('Ilmu Umum • ' + tierLabel) : (user.educationLevel + (user.gradeLevel ? (' Kls ' + user.gradeLevel) : ''));
      info.innerHTML = QuizApi.escapeHtml(user.fullName) + ' (' + QuizApi.escapeHtml(labelSuffix) + ')';
      btnLogout.className = 'btn btn-coral btn-sm';
      if (user.profileCompleted) {
        btnMenu.className = 'btn btn-sky btn-sm';
        btnMenu.innerHTML = isUmum ? '&#127760; Dashboard' : '&#128218; Mapel';
        // Untuk akun Ilmu Umum: fokus hanya pada Dashboard (aturan, statistik nilai & list kategori)
        btnHof.className = isUmum ? 'btn btn-gold btn-sm hidden' : 'btn btn-gold btn-sm';
      } else {
        btnHof.className = 'btn btn-gold btn-sm hidden';
        btnMenu.className = 'btn btn-sky btn-sm hidden';
      }
    } else {
      info.innerHTML = '';
      btnHof.className = 'btn btn-gold btn-sm hidden';
      btnMenu.className = 'btn btn-sky btn-sm hidden';
      btnLogout.className = 'btn btn-coral btn-sm hidden';
      QuizApi.byId('life-bar').className = 'life-bar clearfix hidden';
    }
  }

  function onAuthenticated(user, notice) {
    applyTheme(user.educationLevel);
    updateTopBar(user);
    if (user.lives) QuizMenu.renderLives(user.lives);

    if (notice) showAlert(notice, 'success');
    else hideAlert();

    if (!user.profileCompleted && user.educationLevel !== 'UMUM') {
      QuizAuth.prepareProfileForm(user);
      showView('view-profile');
    } else {
      showMenu();
    }
  }

  function showMenu() {
    var user = QuizApi.getStoredUser();
    if (!user) {
      applyTheme('SD');
      updateTopBar(null);
      QuizAuth.backToModeChoice();
      showView('view-welcome');
      return;
    }
    if (!user.profileCompleted && user.educationLevel !== 'UMUM') {
      QuizAuth.prepareProfileForm(user);
      showView('view-profile');
      return;
    }
    applyTheme(user.educationLevel);
    updateTopBar(user);

    if (user.educationLevel === 'UMUM') {
      showView('view-umum-dashboard');
      QuizMenu.loadUmumDashboard();
    } else {
      showView('view-menu');
      QuizMenu.loadSubjects();
    }
  }

  function showGraduate() {
    var user = QuizApi.getStoredUser();
    if (!user || user.educationLevel === 'UMUM') {
      showMenu();
      return;
    }
    hideAlert();
    showView('view-graduate');
    QuizApi.request('GET', '/quiz/api/profile/stats', null, function (err, data) {
      if (err || !data) {
        showAlert(err ? err.message : 'Gagal memuat informasi kelulusan.', 'error');
        return;
      }
      QuizAuth.prepareGraduateForm(data.user || user, data.nextPromotion, data.graduationHistory || []);
    });
  }

  function showHallOfFame() {
    var user = QuizApi.getStoredUser();
    if (!user) {
      showView('view-welcome');
      return;
    }
    if (user.educationLevel === 'UMUM') {
      showMenu();
      return;
    }
    hideAlert();
    showView('view-hof');
    QuizHof.load('level');
  }

  function logout() {
    QuizApi.clearSession();
    applyTheme('SD');
    updateTopBar(null);
    hideAlert();
    QuizAuth.backToModeChoice();
    showView('view-welcome');
  }

  function boot() {
    loadPublicConfig();
    var token = QuizApi.getToken();
    if (!token) {
      applyTheme('SD');
      updateTopBar(null);
      QuizAuth.backToModeChoice();
      showView('view-welcome');
      return;
    }

    QuizApi.request('GET', '/quiz/api/profile', null, function (err, data) {
      if (err || !data || !data.user) {
        logout();
        return;
      }
      QuizApi.updateStoredUser(data.user);
      onAuthenticated(data.user, null);
    });
  }

  return {
    getPublicConfig: getPublicConfig,
    applyPublicConfig: applyPublicConfig,
    applyTheme: applyTheme,
    updateTopBar: updateTopBar,
    showView: showView,
    showAlert: showAlert,
    hideAlert: hideAlert,
    onAuthenticated: onAuthenticated,
    showMenu: showMenu,
    showGraduate: showGraduate,
    showHallOfFame: showHallOfFame,
    logout: logout,
    boot: boot
  };
})();

window.onload = function () {
  QuizApp.boot();
};
