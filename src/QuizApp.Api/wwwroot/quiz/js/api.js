/* Pure ES5 API Client & Helper Utilities — 100% Kompatibel Safari iOS 5.1.1 */
var QuizApi = (function () {
  var TOKEN_KEY = 'quizapp_student_token';
  var USER_KEY = 'quizapp_student_user';

  function getToken() {
    try { return window.localStorage.getItem(TOKEN_KEY) || ''; }
    catch (e) { return ''; }
  }

  function setSession(token, user) {
    try {
      window.localStorage.setItem(TOKEN_KEY, token || '');
      window.localStorage.setItem(USER_KEY, JSON.stringify(user || null));
    } catch (e) {}
  }

  function updateStoredUser(user) {
    try { window.localStorage.setItem(USER_KEY, JSON.stringify(user || null)); }
    catch (e) {}
  }

  function getStoredUser() {
    try {
      var raw = window.localStorage.getItem(USER_KEY);
      return raw ? JSON.parse(raw) : null;
    } catch (e) {
      return null;
    }
  }

  function clearSession() {
    try {
      window.localStorage.removeItem(TOKEN_KEY);
      window.localStorage.removeItem(USER_KEY);
    } catch (e) {}
  }

  function request(method, url, body, callback) {
    var xhr = new XMLHttpRequest();
    xhr.open(method, url, true);
    xhr.setRequestHeader('Accept', 'application/json');
    if (body !== null && body !== undefined) {
      xhr.setRequestHeader('Content-Type', 'application/json');
    }
    var token = getToken();
    if (token) {
      xhr.setRequestHeader('Authorization', 'Bearer ' + token);
    }

    xhr.onreadystatechange = function () {
      if (xhr.readyState !== 4) return;
      var parsed = null;
      try {
        parsed = xhr.responseText ? JSON.parse(xhr.responseText) : {};
      } catch (e) {
        parsed = { error: 'Respon server tidak valid.' };
      }

      if (xhr.status >= 200 && xhr.status < 300) {
        callback(null, parsed, xhr.status);
      } else {
        var msg = (parsed && parsed.error) ? parsed.error : ('Terjadi kesalahan (HTTP ' + xhr.status + ')');
        callback({ message: msg, status: xhr.status, data: parsed }, null, xhr.status);
      }
    };

    try {
      xhr.send(body !== null && body !== undefined ? JSON.stringify(body) : null);
    } catch (err) {
      callback({ message: 'Gagal terhubung ke server.', status: 0, data: null }, null, 0);
    }
  }

  function escapeHtml(str) {
    if (str === null || str === undefined) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function pad2(n) {
    return n < 10 ? ('0' + n) : String(n);
  }

  function formatDuration(totalSeconds) {
    if (!totalSeconds || totalSeconds <= 0) return '00:00';
    var h = Math.floor(totalSeconds / 3600);
    var m = Math.floor((totalSeconds % 3600) / 60);
    var s = totalSeconds % 60;
    if (h > 0) return h + 'j ' + pad2(m) + 'm ' + pad2(s) + 'd';
    return pad2(m) + ':' + pad2(s);
  }

  function renderStarsHtml(earned, maxStars) {
    var max = maxStars || 3;
    var html = '';
    for (var i = 1; i <= max; i++) {
      if (i <= earned) {
        html += '<span class="star-gold">&#9733;</span>';
      } else {
        html += '<span class="star-dim">&#9733;</span>';
      }
    }
    return html;
  }

  function renderHeartsHtml(current, maxLives) {
    var max = maxLives || 5;
    var html = '';
    for (var i = 1; i <= max; i++) {
      html += (i <= current) ? '&#10084;' : '&#9825;';
    }
    return html;
  }

  function byId(id) {
    return document.getElementById(id);
  }

  return {
    getToken: getToken,
    setSession: setSession,
    updateStoredUser: updateStoredUser,
    getStoredUser: getStoredUser,
    clearSession: clearSession,
    request: request,
    escapeHtml: escapeHtml,
    formatDuration: formatDuration,
    renderStarsHtml: renderStarsHtml,
    renderHeartsHtml: renderHeartsHtml,
    byId: byId
  };
})();
