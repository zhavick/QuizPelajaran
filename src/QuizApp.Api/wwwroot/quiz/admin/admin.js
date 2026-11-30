(() => {
  const TOKEN_KEY = 'quizapp_admin_token';
  let categories = [];
  let subjects = [];
  let chapters = [];
  let currentPreviewId = null;

  const $ = (id) => document.getElementById(id);
  const esc = (s) => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const getToken = () => localStorage.getItem(TOKEN_KEY) || '';

  function showToast(msg, isError = false) {
    const el = $('toast');
    el.textContent = msg;
    el.className = `alert ${isError ? 'alert-error' : 'alert-success'}`;
    setTimeout(() => { el.className = 'alert hidden'; }, 4500);
  }

  async function api(url, opts = {}) {
    const headers = Object.assign({}, opts.headers || {});
    if (getToken()) headers['Authorization'] = `Bearer ${getToken()}`;
    if (opts.json !== undefined) {
      headers['Content-Type'] = 'application/json';
      opts.body = JSON.stringify(opts.json);
    }
    const res = await fetch(url, { ...opts, headers });
    const data = await res.json().catch(() => ({}));
    if (res.status === 401) {
      logout();
      throw new Error(data.error || 'Sesi admin berakhir.');
    }
    if (!res.ok) throw new Error(data.error || `HTTP ${res.status}`);
    return data;
  }

  async function downloadFile(url, fallbackName) {
    const res = await fetch(url, { headers: { Authorization: `Bearer ${getToken()}` } });
    if (!res.ok) {
      showToast('Gagal mengunduh file.', true);
      return;
    }
    const blob = await res.blob();
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = fallbackName;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  function logout() {
    localStorage.removeItem(TOKEN_KEY);
    $('admin-app').classList.add('hidden');
    $('admin-login-screen').classList.remove('hidden');
  }

  function switchTab(tabName) {
    document.querySelectorAll('.nav-btn').forEach(b => b.classList.toggle('active', b.dataset.tab === tabName));
    document.querySelectorAll('.tab-panel').forEach(p => p.classList.toggle('hidden', p.id !== `tab-${tabName}`));
    if (tabName === 'overview') loadOverview();
    if (tabName === 'curriculum') loadCurriculum();
    if (tabName === 'questions') loadQuestions();
    if (tabName === 'students') loadStudents();
  }

  async function loadOverview() {
    try {
      const d = await api('/quiz/api/admin/overview');
      $('st-categories').textContent = d.categories;
      $('st-subjects').textContent = d.subjects;
      $('st-chapters').textContent = d.chapters;
      $('st-questions').textContent = d.questions;
      $('st-students').textContent = d.students;
      $('st-plays').textContent = d.plays;
    } catch (e) { showToast(e.message, true); }
  }

  async function loadCurriculum() {
    try {
      [categories, subjects, chapters] = await Promise.all([
        api('/quiz/api/admin/categories'),
        api('/quiz/api/admin/subjects'),
        api('/quiz/api/admin/chapters')
      ]);

      $('sub-cat').innerHTML = categories.map(c => `<option value="${c.id}">${esc(c.name)}</option>`).join('');
      const subOpts = subjects.map(s => `<option value="${s.id}">[${esc(s.categoryName)}] ${esc(s.name)}</option>`).join('');
      $('ch-subject').innerHTML = subOpts;
      $('q-subject').innerHTML = subOpts;
      $('filter-q-subject').innerHTML = `<option value="">Semua Mapel</option>${subOpts}`;
      $('imp-target-subject').innerHTML = `<option value="">Ikuti kolom di file</option>${subOpts}`;

      syncChapterDropdown('q-subject', 'q-chapter', false);
      syncChapterDropdown('imp-target-subject', 'imp-target-chapter', true);

      $('tbody-subjects').innerHTML = subjects.map(s => `
        <tr>
          <td><span class="pill pill-info">${esc(s.categoryName)}</span></td>
          <td><strong>${esc(s.name)}</strong></td>
          <td>${s.essayMode === 'math_plain' ? '<span class="pill pill-warn">Matematika</span>' : 'Standard'}</td>
          <td>${s.chapterCount} bab / ${s.questionCount} soal</td>
          <td><button class="btn btn-danger btn-sm" onclick="window._delSub(${s.id})">Hapus</button></td>
        </tr>`).join('');

      $('tbody-chapters').innerHTML = chapters.map(ch => `
        <tr>
          <td><strong>${esc(ch.subjectName)}</strong> (${esc(ch.level)})</td>
          <td>Sem ${ch.semester} &bull; ${ch.semesterPeriod === 'early_mid' ? 'Awal–Tengah' : 'Tengah–Akhir'}</td>
          <td>${esc(ch.title)}</td>
          <td>${ch.questionCount}</td>
          <td><button class="btn btn-danger btn-sm" onclick="window._delCh(${ch.id})">Hapus</button></td>
        </tr>`).join('');
    } catch (e) { showToast(e.message, true); }
  }

  function syncChapterDropdown(subSelectId, chSelectId, allowEmpty) {
    const sid = Number($(subSelectId).value);
    const list = sid ? chapters.filter(c => c.subjectId === sid) : [];
    const opts = list.map(c => `<option value="${c.id}">Sem ${c.semester} (${c.semesterPeriod === 'early_mid' ? 'UTS' : 'UAS'}) - ${esc(c.title)}</option>`).join('');
    $(chSelectId).innerHTML = (allowEmpty ? '<option value="">Ikuti kolom di file</option>' : '') + opts;
  }

  async function loadQuestions() {
    try {
      const qs = new URLSearchParams();
      if ($('filter-q-subject').value) qs.set('subjectId', $('filter-q-subject').value);
      if ($('filter-q-type').value) qs.set('type', $('filter-q-type').value);
      if ($('filter-q-search').value.trim()) qs.set('search', $('filter-q-search').value.trim());

      const list = await api(`/quiz/api/admin/questions?${qs.toString()}`);
      $('tbody-questions').innerHTML = list.map(q => `
        <tr>
          <td>#${q.id}</td>
          <td><span class="pill pill-info">${esc(q.level)}</span> <strong>${esc(q.subjectName)}</strong><br><small>Sem ${q.semester} - ${esc(q.chapterTitle)}</small></td>
          <td>${esc(q.type)}</td>
          <td>${esc(q.questionText)}<br><small class="muted">Kunci: ${esc(q.answerKey)}</small></td>
          <td>${q.imageUrl ? `<img src="${esc(q.imageUrl)}" style="max-height:42px;border-radius:4px;">` : '-'}</td>
          <td><button class="btn btn-danger btn-sm" onclick="window._delQ(${q.id})">Hapus</button></td>
        </tr>`).join('') || '<tr><td colspan="6">Belum ada soal.</td></tr>';
    } catch (e) { showToast(e.message, true); }
  }

  async function loadStudents() {
    try {
      const qs = new URLSearchParams();
      if ($('filter-st-level').value) qs.set('level', $('filter-st-level').value);
      if ($('filter-st-search').value.trim()) qs.set('search', $('filter-st-search').value.trim());

      const list = await api(`/quiz/api/admin/students?${qs.toString()}`);
      $('tbody-students').innerHTML = list.map(s => `
        <tr>
          <td><strong>${esc(s.fullName)}</strong></td>
          <td>${esc(s.email)}<br><small>${esc(s.phone)}</small></td>
          <td><span class="pill pill-info">${esc(s.educationLevel)}</span> Kls ${s.gradeLevel || '-'}</td>
          <td>${esc(s.schoolName || '-')}<br><small>Wali: ${esc(s.homeroomTeacher || '-')}</small></td>
          <td>&#10084; ${s.lives.currentLives}/${s.lives.maxLives}</td>
          <td><strong>&#9733; ${s.totalStars}</strong> &bull; Skor ${s.totalScore}</td>
          <td><button class="btn btn-outline btn-sm" onclick="window._resetLives(${s.id})">Reset 5 Nyawa</button></td>
        </tr>`).join('') || '<tr><td colspan="7">Belum ada siswa terdaftar.</td></tr>';
    } catch (e) { showToast(e.message, true); }
  }

  // Global delete/action handlers
  window._delSub = async (id) => {
    if (!confirm('Hapus mata pelajaran beserta semua bab & soalnya?')) return;
    await api(`/quiz/api/admin/subjects/${id}`, { method: 'DELETE' });
    showToast('Mata pelajaran dihapus.');
    loadCurriculum();
  };
  window._delCh = async (id) => {
    if (!confirm('Hapus bab beserta soal di dalamnya?')) return;
    await api(`/quiz/api/admin/chapters/${id}`, { method: 'DELETE' });
    showToast('Bab dihapus.');
    loadCurriculum();
  };
  window._delQ = async (id) => {
    if (!confirm('Hapus soal ini?')) return;
    await api(`/quiz/api/admin/questions/${id}`, { method: 'DELETE' });
    showToast('Soal dihapus.');
    loadQuestions();
  };
  window._resetLives = async (id) => {
    await api(`/quiz/api/admin/students/${id}/reset-lives`, { method: 'POST' });
    showToast('Nyawa siswa berhasil di-reset ke 5/5.');
    loadStudents();
  };

  // Event listeners
  $('admin-login-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    $('login-error').classList.add('hidden');
    try {
      const d = await api('/quiz/api/admin/login', { method: 'POST', json: { password: $('admin-password').value } });
      localStorage.setItem(TOKEN_KEY, d.token);
      $('admin-password').value = '';
      enterApp();
    } catch (err) {
      $('login-error').textContent = err.message;
      $('login-error').classList.remove('hidden');
    }
  });

  $('btn-admin-logout').addEventListener('click', logout);
  document.querySelectorAll('.nav-btn').forEach(b => b.addEventListener('click', () => switchTab(b.dataset.tab)));

  $('form-subject').addEventListener('submit', async (e) => {
    e.preventDefault();
    try {
      await api('/quiz/api/admin/subjects', {
        method: 'POST',
        json: {
          categoryId: Number($('sub-cat').value),
          name: $('sub-name').value,
          essayMode: $('sub-essay-mode').value,
          pgCount: Number($('sub-pg').value),
          essayCount: Number($('sub-es').value),
          isActive: true
        }
      });
      $('sub-name').value = '';
      showToast('Mata pelajaran ditambahkan.');
      loadCurriculum();
    } catch (err) { showToast(err.message, true); }
  });

  $('form-chapter').addEventListener('submit', async (e) => {
    e.preventDefault();
    try {
      await api('/quiz/api/admin/chapters', {
        method: 'POST',
        json: {
          subjectId: Number($('ch-subject').value),
          semester: Number($('ch-semester').value),
          semesterPeriod: $('ch-period').value,
          chapterNumber: Number($('ch-num').value),
          title: $('ch-title').value,
          isActive: true
        }
      });
      $('ch-title').value = '';
      showToast('Bab semester ditambahkan.');
      loadCurriculum();
    } catch (err) { showToast(err.message, true); }
  });

  $('q-subject').addEventListener('change', () => syncChapterDropdown('q-subject', 'q-chapter', false));
  $('imp-target-subject').addEventListener('change', () => syncChapterDropdown('imp-target-subject', 'imp-target-chapter', true));

  $('q-type').addEventListener('change', () => {
    const t = $('q-type').value;
    $('q-options-box').classList.toggle('hidden', t !== 'multiple_choice');
    $('q-key-label').textContent = t === 'multiple_choice'
      ? 'Kunci Jawaban (0=A, 1=B, 2=C, 3=D)'
      : (t === 'true_false' ? 'Kunci Jawaban (0=Benar, 1=Salah)' : 'Kunci Esai (pisah variasi dengan | atau kw:kata1|kata2)');
  });

  $('q-image-file').addEventListener('change', async (e) => {
    const file = e.target.files[0];
    if (!file) return;
    const fd = new FormData();
    fd.append('file', file);
    try {
      const res = await api('/quiz/api/admin/upload', { method: 'POST', body: fd });
      $('q-image-url').value = res.imageUrl;
      $('q-image-preview').innerHTML = `<img src="${esc(res.imageUrl)}"><small>Terkompresi: ${res.width}x${res.height}px (${Math.round(res.sizeBytes / 1024)} KB .jpg)</small>`;
      $('q-image-preview').classList.remove('hidden');
      showToast('Gambar berhasil dioptimasi untuk iPad 1!');
    } catch (err) { showToast(err.message, true); }
  });

  $('form-question').addEventListener('submit', async (e) => {
    e.preventDefault();
    const type = $('q-type').value;
    const options = type === 'multiple_choice'
      ? [$('q-opt-a').value, $('q-opt-b').value, $('q-opt-c').value, $('q-opt-d').value]
      : (type === 'true_false' ? ['Benar', 'Salah'] : null);

    try {
      await api('/quiz/api/admin/questions', {
        method: 'POST',
        json: {
          subjectId: Number($('q-subject').value),
          chapterId: Number($('q-chapter').value),
          type,
          questionText: $('q-text').value,
          imageUrl: $('q-image-url').value || null,
          options,
          answerKey: $('q-key').value,
          sampleAnswer: $('q-sample').value || null,
          points: Number($('q-points').value)
        }
      });
      $('form-question').reset();
      $('q-image-url').value = '';
      $('q-image-preview').classList.add('hidden');
      showToast('Soal berhasil disimpan!');
      loadQuestions();
    } catch (err) { showToast(err.message, true); }
  });

  $('btn-q-reset').addEventListener('click', () => {
    $('form-question').reset();
    $('q-image-url').value = '';
    $('q-image-preview').classList.add('hidden');
  });

  $('btn-filter-q').addEventListener('click', loadQuestions);
  $('btn-filter-st').addEventListener('click', loadStudents);

  $('btn-reset-scores').addEventListener('click', async () => {
    if (!confirm('PERINGATAN: Reset seluruh skor dan bintang semua siswa?')) return;
    await api('/quiz/api/admin/scores/reset', { method: 'DELETE' });
    showToast('Semua skor dan progres bintang telah di-reset.');
    loadStudents();
  });

  // Import & Export
  $('btn-dl-xlsx').addEventListener('click', () => downloadFile('/quiz/api/admin/import/template?format=xlsx', 'template_soal.xlsx'));
  $('btn-dl-csv').addEventListener('click', () => downloadFile('/quiz/api/admin/import/template?format=csv', 'template_soal.csv'));
  $('btn-exp-q-xlsx').addEventListener('click', () => downloadFile('/quiz/api/admin/export?type=questions&format=xlsx', 'bank_soal.xlsx'));
  $('btn-exp-q-csv').addEventListener('click', () => downloadFile('/quiz/api/admin/export?type=questions&format=csv', 'bank_soal.csv'));
  $('btn-exp-s-xlsx').addEventListener('click', () => downloadFile('/quiz/api/admin/export?type=students&format=xlsx', 'rekap_siswa.xlsx'));
  $('btn-exp-s-csv').addEventListener('click', () => downloadFile('/quiz/api/admin/export?type=students&format=csv', 'rekap_siswa.csv'));

  $('form-import-preview').addEventListener('submit', async (e) => {
    e.preventDefault();
    const file = $('imp-file').files[0];
    if (!file) return;
    const fd = new FormData();
    fd.append('file', file);
    if ($('imp-target-subject').value) fd.append('targetSubjectId', $('imp-target-subject').value);
    if ($('imp-target-chapter').value) fd.append('targetChapterId', $('imp-target-chapter').value);

    try {
      const data = await api('/quiz/api/admin/import/preview', { method: 'POST', body: fd });
      currentPreviewId = data.previewId;
      $('imp-summary').innerHTML = `
        <span class="pill pill-info">Total: ${data.totalRows}</span>
        <span class="pill pill-ok">Valid: ${data.validRows}</span>
        <span class="pill pill-err">Error: ${data.invalidRows}</span>
        <span class="pill pill-warn">Duplikat: ${data.duplicateRows}</span>
        ${data.zipImageCount > 0 ? `<span class="pill pill-info">Gambar ZIP: ${data.zipImageCount}</span>` : ''}
      `;
      $('tbody-import-preview').innerHTML = data.rows.map(r => `
        <tr class="${!r.isValid ? 'row-err' : (r.isDuplicate ? 'row-dup' : '')}">
          <td>#${r.rowNumber}</td>
          <td>${!r.isValid ? '<span class="pill pill-err">Error</span>' : (r.isDuplicate ? '<span class="pill pill-warn">Duplikat</span>' : '<span class="pill pill-ok">Valid</span>')}</td>
          <td>${esc(r.level)} / ${esc(r.subjectName)}<br><small>Sem ${r.semester} (${r.semesterPeriod === 'early_mid' ? 'UTS' : 'UAS'}) - ${esc(r.chapterTitle)}</small></td>
          <td>${esc(r.type)}</td>
          <td>${esc(r.questionText)}</td>
          <td>${r.errors.length ? esc(r.errors.join('; ')) : (r.imageRef ? `Gambar: ${esc(r.imageRef)}` : 'Siap disimpan')}</td>
        </tr>`).join('');
      $('import-preview-card').classList.remove('hidden');
      showToast('Preview validasi selesai. Periksa tabel sebelum konfirmasi simpan.');
    } catch (err) { showToast(err.message, true); }
  });

  $('btn-commit-import').addEventListener('click', async () => {
    if (!currentPreviewId) return;
    try {
      const res = await api('/quiz/api/admin/import/commit', {
        method: 'POST',
        json: {
          previewId: currentPreviewId,
          errorPolicy: $('imp-error-policy').value,
          duplicatePolicy: $('imp-dup-policy').value
        }
      });
      currentPreviewId = null;
      $('import-preview-card').classList.add('hidden');
      $('form-import-preview').reset();
      showToast(`Import selesai! Ditambahkan: ${res.inserted}, Diperbarui: ${res.updated}, Dilewati: ${res.skipped}.`);
      loadCurriculum();
      loadOverview();
    } catch (err) { showToast(err.message, true); }
  });

  async function enterApp() {
    $('admin-login-screen').classList.add('hidden');
    $('admin-app').classList.remove('hidden');
    await loadOverview();
    await loadCurriculum();
  }

  if (getToken()) {
    enterApp();
  }
})();
