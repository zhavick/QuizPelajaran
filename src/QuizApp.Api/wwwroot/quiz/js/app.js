/* Pure ES5 App Router & Level-Adaptive Theme Controller */
var QuizApp = (function () {
  var VIEWS = ['view-welcome', 'view-profile', 'view-menu', 'view-play', 'view-result', 'view-hof'];

  function applyTheme(level) {
    var cls = 'theme-sd';
    if (level === 'SMP') cls = 'theme-smp';
    else if (level === 'SMA') cls = 'theme-sma';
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
      info.innerHTML = QuizApi.escapeHtml(user.fullName) + ' (' + QuizApi.escapeHtml(user.educationLevel) + (user.gradeLevel ? (' Kls ' + user.gradeLevel) : '') + ')';
      btnLogout.className = 'btn btn-coral btn-sm';
      if (user.profileCompleted) {
        btnHof.className = 'btn btn-gold btn-sm';
        btnMenu.className = 'btn btn-sky btn-sm';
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

    if (!user.profileCompleted) {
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
      showView('view-welcome');
      return;
    }
    if (!user.profileCompleted) {
      QuizAuth.prepareProfileForm(user);
      showView('view-profile');
      return;
    }
    applyTheme(user.educationLevel);
    updateTopBar(user);
    showView('view-menu');
    QuizMenu.loadSubjects();
  }

  function showHallOfFame() {
    var user = QuizApi.getStoredUser();
    if (!user) {
      showView('view-welcome');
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
    showView('view-welcome');
  }

  function boot() {
    var token = QuizApi.getToken();
    if (!token) {
      applyTheme('SD');
      updateTopBar(null);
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
    applyTheme: applyTheme,
    showView: showView,
    showAlert: showAlert,
    hideAlert: hideAlert,
    onAuthenticated: onAuthenticated,
    showMenu: showMenu,
    showHallOfFame: showHallOfFame,
    logout: logout,
    boot: boot
  };
})();

window.onload = function () {
  QuizApp.boot();
};
