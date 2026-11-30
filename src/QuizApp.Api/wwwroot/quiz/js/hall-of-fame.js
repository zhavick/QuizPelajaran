/* Pure ES5 Halaman Hall of Fame — Peraih Bintang Terbanyak Berdasarkan Bintang & Skor */
var QuizHof = (function () {
  var _scope = 'level';

  function load(scope) {
    _scope = scope || 'level';
    QuizApi.byId('hof-filter-level').className = _scope === 'level' ? 'btn btn-orange btn-sm' : 'btn btn-sky btn-sm';
    QuizApi.byId('hof-filter-all').className = _scope === 'all' ? 'btn btn-orange btn-sm' : 'btn btn-purple btn-sm';

    QuizApi.byId('hof-podium').innerHTML = '<p>Memuat Hall of Fame...</p>';
    QuizApi.byId('hof-table-wrap').innerHTML = '';

    QuizApi.request('GET', '/quiz/api/hall-of-fame?scope=' + _scope + '&limit=30', null, function (err, data) {
      if (err) {
        QuizApp.showAlert(err.message, 'error');
        return;
      }

      var myRankEl = QuizApi.byId('hof-my-rank');
      if (data.myRank) {
        myRankEl.innerHTML = 'Peringkat Kamu: #' + data.myRank + ' (&#9733; ' + data.myStats.totalStars + ' | Skor ' + data.myStats.totalScore + ')';
      } else {
        myRankEl.innerHTML = 'Selesaikan 1 bab untuk masuk Hall of Fame!';
      }

      renderPodium(data.entries || []);
      renderTable(data.entries || []);
    });
  }

  function renderPodium(entries) {
    var wrap = QuizApi.byId('hof-podium');
    if (entries.length === 0) {
      wrap.innerHTML = '<div class="info-banner">Belum ada peraih bintang. Jadilah juara pertama di Hall of Fame!</div>';
      return;
    }

    var medals = ['&#129351;', '&#129352;', '&#129353;'];
    var topCount = entries.length < 3 ? entries.length : 3;
    var html = '';
    for (var i = 0; i < topCount; i++) {
      var e = entries[i];
      html += '<div class="podium-card podium-' + (i + 1) + '">';
      html += '<div class="podium-medal">' + medals[i] + ' #' + e.rank + '</div>';
      html += '<div class="podium-name">' + QuizApi.escapeHtml(e.fullName) + '</div>';
      html += '<div class="podium-meta">' + QuizApi.escapeHtml(e.educationLevel) + ' Kls ' + e.gradeLevel + ' &bull; ' + QuizApi.escapeHtml(e.schoolName) + '</div>';
      html += '<div class="podium-score"><span class="star-gold">&#9733;</span> ' + e.totalStars + ' Bintang &bull; Skor ' + e.totalScore + '</div>';
      html += '</div>';
    }
    wrap.innerHTML = html;
  }

  function renderTable(entries) {
    var wrap = QuizApi.byId('hof-table-wrap');
    if (entries.length === 0) {
      wrap.innerHTML = '';
      return;
    }

    var html = '<table class="hof-table">';
    html += '<thead><tr><th>#</th><th>Nama Siswa</th><th>Jenjang &amp; Kelas</th><th>Sekolah</th><th>Bintang</th><th>Total Skor</th></tr></thead><tbody>';

    for (var i = 0; i < entries.length; i++) {
      var e = entries[i];
      html += '<tr class="' + (e.isMe ? 'row-me' : '') + '">';
      html += '<td><strong>#' + e.rank + '</strong></td>';
      html += '<td>' + QuizApi.escapeHtml(e.fullName) + (e.isMe ? ' (Kamu)' : '') + '</td>';
      html += '<td>' + QuizApi.escapeHtml(e.educationLevel) + ' - Kls ' + e.gradeLevel + '</td>';
      html += '<td>' + QuizApi.escapeHtml(e.schoolName) + '</td>';
      html += '<td><span class="star-gold">&#9733;</span> <strong>' + e.totalStars + '</strong></td>';
      html += '<td><strong>' + e.totalScore + '</strong></td>';
      html += '</tr>';
    }

    html += '</tbody></table>';
    wrap.innerHTML = html;
  }

  return {
    load: load
  };
})();
