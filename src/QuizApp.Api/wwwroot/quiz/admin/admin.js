(() => {
  const TOKEN_KEY = 'quizapp_admin_token';
  let categories = [];
  let subjects = [];
  let chapters = [];
  let cachedUsers = [];
  let cachedQuestions = [];
  let builtInImages = [];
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
    if (tabName === 'users') loadUsers();
    if (tabName === 'audit') loadAuditLogs();
    if (tabName === 'settings') loadSettings();
    if (tabName === 'import') loadMasterDropdowns();
    if (tabName === 'master') loadMasterData();
    if (tabName === 'questions') { loadMasterDropdowns().then(loadQuestions); loadGalleryImages(); }
  }

  // ==================== TAB 0: RINGKASAN ====================
  async function loadOverview() {
    try {
      const d = await api('/quiz/api/admin/overview');
      $('st-categories').textContent = d.categories;
      $('st-subjects').textContent = d.subjects;
      $('st-chapters').textContent = d.chapters;
      $('st-questions').textContent = d.questions;
      $('st-img-questions').textContent = d.imageQuestions ?? 0;
      $('st-students').textContent = d.students;
      $('st-plays').textContent = d.plays;
      $('st-audits').textContent = d.auditLogs ?? 0;
      if (d.appName) $('brand-app-name').textContent = d.appName;
      $('ov-maintenance-badge').classList.toggle('hidden', !d.maintenanceMode);

      const audits = d.recentAudits || [];
      $('tbody-ov-audits').innerHTML = audits.map(a => `
        <tr>
          <td><small>${esc(a.createdAt)}</small></td>
          <td>${esc(a.actor)}</td>
          <td><span class="pill pill-info">${esc(a.module)}</span></td>
          <td><span class="pill pill-ok">${esc(a.action)}</span></td>
          <td>${esc(a.summary)}</td>
        </tr>`).join('') || '<tr><td colspan="5">Belum ada aktivitas audit.</td></tr>';
    } catch (e) { showToast(e.message, true); }
  }

  // ==================== MODUL 1: PENGELOLAAN USER ====================
  async function loadUsers() {
    try {
      const qs = new URLSearchParams();
      if ($('filter-st-level').value) qs.set('level', $('filter-st-level').value);
      if ($('filter-st-grade').value !== '') qs.set('grade', $('filter-st-grade').value);
      if ($('filter-st-search').value.trim()) qs.set('search', $('filter-st-search').value.trim());

      cachedUsers = await api(`/quiz/api/admin/users?${qs.toString()}`);
      $('tbody-students').innerHTML = cachedUsers.map(s => `
        <tr>
          <td><strong>${esc(s.fullName)}</strong><br><small class="muted">#${s.id} &bull; ${s.profileCompleted ? 'Profil Lengkap' : 'Belum Lengkap'}</small></td>
          <td>${esc(s.email)}<br><small>${esc(s.phone)}</small></td>
          <td><span class="pill pill-info">${esc(s.educationLevel)}</span> ${s.gradeLevel ? `Kls ${s.gradeLevel}` : 'Semua (*)'}</td>
          <td>${esc(s.schoolName || '-')}<br><small>Wali: ${esc(s.homeroomTeacher || '-')}</small></td>
          <td>&#10084; ${s.lives.currentLives}/${s.lives.maxLives}</td>
          <td><strong>&#9733; ${s.totalStars}</strong> &bull; Skor ${s.totalScore}</td>
          <td>
            <div class="action-stack">
              <button class="btn btn-outline btn-sm" onclick="window._editUser(${s.id})">Edit</button>
              <button class="btn btn-outline btn-sm" onclick="window._resetUserPwd(${s.id})">Reset Pass</button>
              <button class="btn btn-outline btn-sm" onclick="window._resetLives(${s.id})">5 Nyawa</button>
              <button class="btn btn-danger btn-sm" onclick="window._delUser(${s.id})">Hapus</button>
            </div>
          </td>
        </tr>`).join('') || '<tr><td colspan="7">Belum ada user terdaftar.</td></tr>';
    } catch (e) { showToast(e.message, true); }
  }

  function resetUserForm() {
    $('form-user').reset();
    $('u-id').value = '';
    $('u-pass-wrap').classList.remove('hidden');
    $('user-form-title').textContent = 'Tambah User Siswa Baru';
    $('btn-user-save').textContent = 'Simpan User';
  }

  window._editUser = (id) => {
    const u = cachedUsers.find(x => x.id === id);
    if (!u) return;
    $('u-id').value = u.id;
    $('u-name').value = u.fullName;
    $('u-email').value = u.email;
    $('u-phone').value = u.phone;
    $('u-level').value = u.educationLevel;
    $('u-grade').value = String(u.gradeLevel ?? 0);
    $('u-school').value = u.schoolName || '';
    $('u-teacher').value = u.homeroomTeacher || '';
    $('u-profile-done').checked = !!u.profileCompleted;
    $('u-pass-wrap').classList.add('hidden');
    $('user-form-title').textContent = `Edit User #${u.id} — ${u.fullName}`;
    $('btn-user-save').textContent = 'Perbarui User';
    window.scrollTo({ top: 0, behavior: 'smooth' });
  };

  window._resetUserPwd = async (id) => {
    const newPassword = prompt('Masukkan password baru untuk user ini (minimal 6 karakter):');
    if (!newPassword) return;
    try {
      await api(`/quiz/api/admin/users/${id}/reset-password`, { method: 'POST', json: { newPassword } });
      showToast('Password user berhasil di-reset.');
    } catch (e) { showToast(e.message, true); }
  };

  window._resetLives = async (id) => {
    try {
      await api(`/quiz/api/admin/users/${id}/reset-lives`, { method: 'POST' });
      showToast('Nyawa user berhasil di-reset ke 5/5.');
      loadUsers();
    } catch (e) { showToast(e.message, true); }
  };

  window._delUser = async (id) => {
    if (!confirm('Hapus user ini beserta seluruh riwayat skor & progresnya?')) return;
    try {
      await api(`/quiz/api/admin/users/${id}`, { method: 'DELETE' });
      showToast('User berhasil dihapus.');
      loadUsers();
    } catch (e) { showToast(e.message, true); }
  };

  // ==================== MODUL 2: AUDIT TRAIL ====================
  async function loadAuditLogs() {
    try {
      const qs = new URLSearchParams();
      if ($('filter-audit-module').value) qs.set('module', $('filter-audit-module').value);
      if ($('filter-audit-action').value) qs.set('action', $('filter-audit-action').value);
      if ($('filter-audit-search').value.trim()) qs.set('search', $('filter-audit-search').value.trim());

      const list = await api(`/quiz/api/admin/audit-logs?${qs.toString()}`);
      $('tbody-audit').innerHTML = list.map(a => {
        const isDanger = a.action.includes('DELETE') || a.action.includes('FAILED') || a.action.includes('CLEAR') || a.action.includes('RESET');
        const pillCls = isDanger ? 'pill-err' : (a.action === 'UPDATE' ? 'pill-warn' : 'pill-ok');
        return `
          <tr>
            <td>#${a.id}</td>
            <td><small>${esc(a.createdAt)}</small></td>
            <td><strong>${esc(a.actor)}</strong></td>
            <td><span class="pill pill-info">${esc(a.module)}</span></td>
            <td><span class="pill ${pillCls}">${esc(a.action)}</span></td>
            <td><small>${esc(a.entityType || '-')} ${a.entityId ? `#${esc(a.entityId)}` : ''}</small></td>
            <td>${esc(a.summary)}</td>
            <td><small>${esc(a.ipAddress || '-')}</small></td>
          </tr>`;
      }).join('') || '<tr><td colspan="8">Belum ada catatan audit.</td></tr>';
    } catch (e) { showToast(e.message, true); }
  }

  // ==================== MODUL 3: KONFIGURASI APLIKASI ====================
  const SETTING_KEYS = [
    'app_name', 'school_name_default', 'max_lives', 'life_recovery_minutes',
    'default_pg_count', 'default_essay_count', 'default_pg_points', 'default_essay_points',
    'allow_registration', 'maintenance_mode'
  ];

  async function loadSettings() {
    try {
      const data = await api('/quiz/api/admin/settings');
      const map = {};
      (data.settings || []).forEach(s => { map[s.key] = s.value; });
      SETTING_KEYS.forEach(k => {
        const el = $(`cfg-${k}`);
        if (el && map[k] !== undefined) el.value = map[k];
      });
      $('cfg-pwd-status').innerHTML = data.hasCustomAdminPassword
        ? 'Status: <span class="pill pill-ok">Menggunakan Password Kustom (Terenkripsi PBKDF2 di DB)</span>'
        : 'Status: <span class="pill pill-warn">Masih Menggunakan Password Default (appsettings.json)</span>';

      const sys = data.systemInfo || {};
      $('cfg-system-info').innerHTML = `
        <div><strong>Runtime:</strong> .NET ${esc(sys.dotnetVersion || '-')}</div>
        <div><strong>Galeri Gambar Bawaan (/quiz/img/):</strong> ${sys.builtInImageCount ?? 0} file .jpg (maks 600px)</div>
        <div><strong>Waktu Server (UTC):</strong> ${esc(sys.serverTimeUtc || '-')}</div>
      `;
    } catch (e) { showToast(e.message, true); }
  }

  // ==================== MODUL 5: MASTER DATA QUIZ ====================
  async function loadMasterDropdowns() {
    [categories, subjects, chapters] = await Promise.all([
      api('/quiz/api/admin/categories'),
      api('/quiz/api/admin/subjects'),
      api('/quiz/api/admin/chapters')
    ]);

    const catOpts = categories.map(c => `<option value="${c.id}">${esc(c.name)}</option>`).join('');
    $('sub-cat').innerHTML = catOpts;
    $('filter-sub-cat').innerHTML = `<option value="">Semua Jenjang</option>${catOpts}`;

    const subOpts = subjects.map(s => `<option value="${s.id}">[${esc(s.categoryName)}] ${esc(s.name)}</option>`).join('');
    $('ch-subject').innerHTML = subOpts;
    $('q-subject').innerHTML = subOpts;
    $('filter-ch-subject').innerHTML = `<option value="">Semua Mapel</option>${subOpts}`;
    $('filter-q-subject').innerHTML = `<option value="">Semua Mapel</option>${subOpts}`;
    $('imp-target-subject').innerHTML = `<option value="">Ikuti kolom di file</option>${subOpts}`;
    $('exp-q-subject').innerHTML = `<option value="">Semua Mata Pelajaran</option>${subOpts}`;

    syncChapterDropdown('q-subject', 'q-chapter', false);
    syncChapterDropdown('filter-q-subject', 'filter-q-chapter', true, 'Semua Bab');
    syncChapterDropdown('imp-target-subject', 'imp-target-chapter', true, 'Ikuti kolom di file');
  }

  async function loadMasterData() {
    try {
      await loadMasterDropdowns();
      renderCategoriesTable();
      renderSubjectsTable();
      renderChaptersTable();
    } catch (e) { showToast(e.message, true); }
  }

  function renderCategoriesTable() {
    $('tbody-categories').innerHTML = categories.map(c => `
      <tr>
        <td>#${c.id}</td>
        <td><strong>${esc(c.name)}</strong></td>
        <td>${c.sortOrder}</td>
        <td>${c.subjectCount} mapel</td>
        <td>
          <div class="action-stack">
            <button class="btn btn-outline btn-sm" onclick="window._editCat(${c.id})">Edit</button>
            <button class="btn btn-danger btn-sm" onclick="window._delCat(${c.id})">Hapus</button>
          </div>
        </td>
      </tr>`).join('');
  }

  function renderSubjectsTable() {
    const catFilter = $('filter-sub-cat').value;
    const kw = $('filter-sub-search').value.trim().toLowerCase();
    const list = subjects.filter(s =>
      (!catFilter || String(s.categoryId) === catFilter) &&
      (!kw || s.name.toLowerCase().includes(kw))
    );
    $('tbody-subjects').innerHTML = list.map(s => `
      <tr>
        <td><span class="pill pill-info">${esc(s.categoryName)}</span></td>
        <td><strong>${esc(s.name)}</strong><br><small class="muted">PG:${s.pgCount} | Esai:${s.essayCount}</small></td>
        <td>
          ${s.essayMode === 'math_plain' ? '<span class="pill pill-warn">Matematika</span>' : '<span class="pill pill-info">Standard</span>'}
          ${s.isActive ? '<span class="pill pill-ok">Aktif</span>' : '<span class="pill pill-err">Nonaktif</span>'}
        </td>
        <td>${s.chapterCount} bab / ${s.questionCount} soal</td>
        <td>
          <div class="action-stack">
            <button class="btn btn-outline btn-sm" onclick="window._editSub(${s.id})">Edit</button>
            <button class="btn btn-danger btn-sm" onclick="window._delSub(${s.id})">Hapus</button>
          </div>
        </td>
      </tr>`).join('') || '<tr><td colspan="5">Tidak ada mata pelajaran yang cocok.</td></tr>';
  }

  function renderChaptersTable() {
    const subFilter = $('filter-ch-subject').value;
    const semFilter = $('filter-ch-sem').value;
    const list = chapters.filter(ch =>
      (!subFilter || String(ch.subjectId) === subFilter) &&
      (!semFilter || String(ch.semester) === semFilter)
    );
    $('tbody-chapters').innerHTML = list.map(ch => `
      <tr>
        <td><strong>${esc(ch.subjectName)}</strong> (${esc(ch.level)})</td>
        <td>Sem ${ch.semester} &bull; ${ch.semesterPeriod === 'early_mid' ? 'Awal–Tengah' : 'Tengah–Akhir'}</td>
        <td>${esc(ch.title)} ${ch.isActive ? '' : '<span class="pill pill-err">Nonaktif</span>'}</td>
        <td>${ch.questionCount}</td>
        <td>
          <div class="action-stack">
            <button class="btn btn-outline btn-sm" onclick="window._editCh(${ch.id})">Edit</button>
            <button class="btn btn-danger btn-sm" onclick="window._delCh(${ch.id})">Hapus</button>
          </div>
        </td>
      </tr>`).join('') || '<tr><td colspan="5">Tidak ada bab yang cocok.</td></tr>';
  }

  window._editCat = (id) => {
    const c = categories.find(x => x.id === id);
    if (!c) return;
    $('cat-id').value = c.id;
    $('cat-name').value = c.name;
    $('cat-order').value = c.sortOrder;
    $('cat-form-title').textContent = `Edit Jenjang #${c.id}`;
  };
  window._delCat = async (id) => {
    if (!confirm('Hapus jenjang/kategori ini?')) return;
    try {
      await api(`/quiz/api/admin/categories/${id}`, { method: 'DELETE' });
      showToast('Jenjang dihapus.');
      loadMasterData();
    } catch (e) { showToast(e.message, true); }
  };

  window._editSub = (id) => {
    const s = subjects.find(x => x.id === id);
    if (!s) return;
    $('sub-id').value = s.id;
    $('sub-cat').value = String(s.categoryId);
    $('sub-name').value = s.name;
    $('sub-essay-mode').value = s.essayMode;
    $('sub-pg').value = s.pgCount;
    $('sub-es').value = s.essayCount;
    $('sub-active').checked = s.isActive;
    $('sub-form-title').textContent = `Edit Mapel #${s.id}`;
  };
  window._delSub = async (id) => {
    if (!confirm('Hapus mata pelajaran beserta semua bab & soalnya?')) return;
    try {
      await api(`/quiz/api/admin/subjects/${id}`, { method: 'DELETE' });
      showToast('Mata pelajaran dihapus.');
      loadMasterData();
    } catch (e) { showToast(e.message, true); }
  };

  window._editCh = (id) => {
    const ch = chapters.find(x => x.id === id);
    if (!ch) return;
    $('ch-id').value = ch.id;
    $('ch-subject').value = String(ch.subjectId);
    $('ch-semester').value = String(ch.semester);
    $('ch-period').value = ch.semesterPeriod;
    $('ch-num').value = ch.chapterNumber;
    $('ch-title').value = ch.title;
    $('ch-active').checked = ch.isActive;
    $('ch-form-title').textContent = `Edit Bab #${ch.id}`;
  };
  window._delCh = async (id) => {
    if (!confirm('Hapus bab beserta soal di dalamnya?')) return;
    try {
      await api(`/quiz/api/admin/chapters/${id}`, { method: 'DELETE' });
      showToast('Bab dihapus.');
      loadMasterData();
    } catch (e) { showToast(e.message, true); }
  };

  function syncChapterDropdown(subSelectId, chSelectId, allowEmpty, emptyLabel = 'Ikuti kolom di file') {
    const sid = Number($(subSelectId).value);
    const list = sid ? chapters.filter(c => c.subjectId === sid) : [];
    const opts = list.map(c => `<option value="${c.id}">Sem ${c.semester} (${c.semesterPeriod === 'early_mid' ? 'UTS' : 'UAS'}) - ${esc(c.title)}</option>`).join('');
    $(chSelectId).innerHTML = (allowEmpty ? `<option value="">${esc(emptyLabel)}</option>` : '') + opts;
  }

  // ==================== MODUL 6: BANK SOAL DATA QUIZ ====================
  async function loadGalleryImages() {
    try {
      builtInImages = await api('/quiz/api/admin/images');
      $('q-image-gallery').innerHTML = '<option value="">-- Tanpa / Pilih Gambar Bawaan --</option>' +
        builtInImages.map(img => `<option value="${esc(img.url)}">${esc(img.name)} (${img.sizeKb} KB)</option>`).join('');
    } catch { /* ignore */ }
  }

  function showQuestionImagePreview(url, note = '') {
    if (!url) {
      $('q-image-preview').innerHTML = '';
      $('q-image-preview').classList.add('hidden');
      return;
    }
    $('q-image-preview').innerHTML = `<img src="${esc(url)}"><small>${esc(note || url)}</small>`;
    $('q-image-preview').classList.remove('hidden');
  }

  function updateQuestionTypeUI() {
    const t = $('q-type').value;
    $('q-options-box').classList.toggle('hidden', t !== 'multiple_choice');
    $('q-key-label').textContent = t === 'multiple_choice'
      ? 'Kunci Jawaban (0=A, 1=B, 2=C, 3=D)'
      : (t === 'true_false' ? 'Kunci Jawaban (0=Benar, 1=Salah)' : 'Kunci Esai (pisah variasi dengan | atau kw:kata1|kata2)');
  }

  function resetQuestionForm() {
    $('form-question').reset();
    $('q-id').value = '';
    $('q-image-url').value = '';
    $('q-image-gallery').value = '';
    $('q-form-title').textContent = 'Tambah Soal Baru';
    $('btn-q-save').textContent = 'Simpan Soal';
    showQuestionImagePreview('');
    updateQuestionTypeUI();
    syncChapterDropdown('q-subject', 'q-chapter', false);
  }

  async function loadQuestions() {
    try {
      const qs = new URLSearchParams();
      if ($('filter-q-subject').value) qs.set('subjectId', $('filter-q-subject').value);
      if ($('filter-q-chapter').value) qs.set('chapterId', $('filter-q-chapter').value);
      if ($('filter-q-type').value) qs.set('type', $('filter-q-type').value);
      if ($('filter-q-img').value) qs.set('hasImage', $('filter-q-img').value);
      if ($('filter-q-search').value.trim()) qs.set('search', $('filter-q-search').value.trim());

      cachedQuestions = await api(`/quiz/api/admin/questions?${qs.toString()}`);
      $('q-count-badge').textContent = `${cachedQuestions.length} soal ditampilkan`;
      $('tbody-questions').innerHTML = cachedQuestions.map(q => `
        <tr>
          <td>#${q.id}</td>
          <td><span class="pill pill-info">${esc(q.level)}</span> <strong>${esc(q.subjectName)}</strong><br><small>Sem ${q.semester} - ${esc(q.chapterTitle)}</small></td>
          <td>${esc(q.type)}<br><small class="muted">${q.points} poin</small></td>
          <td>${esc(q.questionText)}<br><small class="muted">Kunci: ${esc(q.answerKey)}</small></td>
          <td>${q.imageUrl ? `<img src="${esc(q.imageUrl)}" style="max-height:42px;border-radius:4px;">` : '-'}</td>
          <td>
            <div class="action-stack">
              <button class="btn btn-outline btn-sm" onclick="window._editQ(${q.id})">Edit</button>
              <button class="btn btn-danger btn-sm" onclick="window._delQ(${q.id})">Hapus</button>
            </div>
          </td>
        </tr>`).join('') || '<tr><td colspan="6">Belum ada soal yang cocok.</td></tr>';
    } catch (e) { showToast(e.message, true); }
  }

  window._editQ = (id) => {
    const q = cachedQuestions.find(x => x.id === id);
    if (!q) return;
    $('q-id').value = q.id;
    $('q-subject').value = String(q.subjectId);
    syncChapterDropdown('q-subject', 'q-chapter', false);
    $('q-chapter').value = String(q.chapterId);
    $('q-type').value = q.type;
    updateQuestionTypeUI();
    $('q-text').value = q.questionText;
    if (q.options && q.options.length >= 4) {
      $('q-opt-a').value = q.options[0] || '';
      $('q-opt-b').value = q.options[1] || '';
      $('q-opt-c').value = q.options[2] || '';
      $('q-opt-d').value = q.options[3] || '';
    }
    $('q-key').value = q.answerKey;
    $('q-sample').value = q.sampleAnswer || '';
    $('q-points').value = q.points;
    $('q-image-url').value = q.imageUrl || '';
    $('q-image-gallery').value = (q.imageUrl && q.imageUrl.startsWith('/quiz/img/')) ? q.imageUrl : '';
    showQuestionImagePreview(q.imageUrl || '');
    $('q-form-title').textContent = `Edit Soal #${q.id}`;
    $('btn-q-save').textContent = 'Perbarui Soal';
    window.scrollTo({ top: 0, behavior: 'smooth' });
  };

  window._delQ = async (id) => {
    if (!confirm('Hapus soal ini?')) return;
    try {
      await api(`/quiz/api/admin/questions/${id}`, { method: 'DELETE' });
      showToast('Soal dihapus.');
      loadQuestions();
    } catch (e) { showToast(e.message, true); }
  };

  // ==================== EVENT LISTENERS ====================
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
  document.querySelectorAll('.module-tile').forEach(b => b.addEventListener('click', () => switchTab(b.dataset.goto)));

  // Modul 1 Events
  $('form-user').addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = $('u-id').value;
    try {
      if (id) {
        await api(`/quiz/api/admin/users/${id}`, {
          method: 'PUT',
          json: {
            fullName: $('u-name').value,
            email: $('u-email').value,
            phone: $('u-phone').value,
            educationLevel: $('u-level').value,
            gradeLevel: Number($('u-grade').value),
            schoolName: $('u-school').value,
            homeroomTeacher: $('u-teacher').value,
            profileCompleted: $('u-profile-done').checked
          }
        });
        showToast('Data user berhasil diperbarui.');
      } else {
        await api('/quiz/api/admin/users', {
          method: 'POST',
          json: {
            fullName: $('u-name').value,
            email: $('u-email').value,
            phone: $('u-phone').value,
            password: $('u-password').value,
            educationLevel: $('u-level').value,
            gradeLevel: Number($('u-grade').value),
            schoolName: $('u-school').value,
            homeroomTeacher: $('u-teacher').value
          }
        });
        showToast('User siswa baru berhasil ditambahkan.');
      }
      resetUserForm();
      loadUsers();
    } catch (err) { showToast(err.message, true); }
  });
  $('btn-user-reset').addEventListener('click', resetUserForm);
  $('btn-filter-st').addEventListener('click', loadUsers);
  $('btn-reset-scores').addEventListener('click', async () => {
    if (!confirm('PERINGATAN: Reset seluruh skor dan bintang semua siswa?')) return;
    try {
      await api('/quiz/api/admin/scores/reset', { method: 'DELETE' });
      showToast('Semua skor dan progres bintang telah di-reset.');
      loadUsers();
    } catch (err) { showToast(err.message, true); }
  });

  // Modul 2 Events
  $('btn-filter-audit').addEventListener('click', loadAuditLogs);
  $('btn-export-audit').addEventListener('click', () => downloadFile('/quiz/api/admin/audit-logs/export', 'audit_trail_quizapp.csv'));
  $('btn-clear-audit').addEventListener('click', async () => {
    if (!confirm('Bersihkan seluruh catatan Audit Trail lama?')) return;
    try {
      const r = await api('/quiz/api/admin/audit-logs', { method: 'DELETE' });
      showToast(`${r.cleared} log audit berhasil dibersihkan.`);
      loadAuditLogs();
    } catch (err) { showToast(err.message, true); }
  });

  // Modul 3 Events
  $('form-settings').addEventListener('submit', async (e) => {
    e.preventDefault();
    const settings = {};
    SETTING_KEYS.forEach(k => {
      const el = $(`cfg-${k}`);
      if (el) settings[k] = el.value;
    });
    try {
      await api('/quiz/api/admin/settings', { method: 'PUT', json: { settings } });
      showToast('Konfigurasi aplikasi berhasil disimpan.');
      loadSettings();
      loadOverview();
    } catch (err) { showToast(err.message, true); }
  });

  $('form-admin-password').addEventListener('submit', async (e) => {
    e.preventDefault();
    const cur = $('pwd-current').value;
    const nw = $('pwd-new').value;
    const cf = $('pwd-confirm').value;
    if (nw !== cf) {
      showToast('Konfirmasi password baru tidak cocok.', true);
      return;
    }
    try {
      await api('/quiz/api/admin/settings/password', { method: 'POST', json: { currentPassword: cur, newPassword: nw } });
      $('form-admin-password').reset();
      showToast('Password admin berhasil diperbarui!');
      loadSettings();
    } catch (err) { showToast(err.message, true); }
  });

  // Modul 5 Events
  $('form-category').addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = $('cat-id').value;
    const payload = { name: $('cat-name').value, sortOrder: Number($('cat-order').value) };
    try {
      if (id) {
        await api(`/quiz/api/admin/categories/${id}`, { method: 'PUT', json: payload });
        showToast('Jenjang diperbarui.');
      } else {
        await api('/quiz/api/admin/categories', { method: 'POST', json: payload });
        showToast('Jenjang ditambahkan.');
      }
      $('form-category').reset();
      $('cat-id').value = '';
      $('cat-form-title').textContent = 'Master Jenjang / Kategori';
      loadMasterData();
    } catch (err) { showToast(err.message, true); }
  });
  $('btn-cat-reset').addEventListener('click', () => {
    $('form-category').reset();
    $('cat-id').value = '';
    $('cat-form-title').textContent = 'Master Jenjang / Kategori';
  });

  $('form-subject').addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = $('sub-id').value;
    const payload = {
      categoryId: Number($('sub-cat').value),
      name: $('sub-name').value,
      essayMode: $('sub-essay-mode').value,
      pgCount: Number($('sub-pg').value),
      essayCount: Number($('sub-es').value),
      isActive: $('sub-active').checked
    };
    try {
      if (id) {
        await api(`/quiz/api/admin/subjects/${id}`, { method: 'PUT', json: payload });
        showToast('Mata pelajaran diperbarui.');
      } else {
        await api('/quiz/api/admin/subjects', { method: 'POST', json: payload });
        showToast('Mata pelajaran ditambahkan.');
      }
      $('form-subject').reset();
      $('sub-id').value = '';
      $('sub-active').checked = true;
      $('sub-form-title').textContent = 'Master Mata Pelajaran';
      loadMasterData();
    } catch (err) { showToast(err.message, true); }
  });
  $('btn-sub-reset').addEventListener('click', () => {
    $('form-subject').reset();
    $('sub-id').value = '';
    $('sub-active').checked = true;
    $('sub-form-title').textContent = 'Master Mata Pelajaran';
  });
  $('btn-filter-sub').addEventListener('click', renderSubjectsTable);

  $('form-chapter').addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = $('ch-id').value;
    const payload = {
      subjectId: Number($('ch-subject').value),
      semester: Number($('ch-semester').value),
      semesterPeriod: $('ch-period').value,
      chapterNumber: Number($('ch-num').value),
      title: $('ch-title').value,
      isActive: $('ch-active').checked
    };
    try {
      if (id) {
        await api(`/quiz/api/admin/chapters/${id}`, { method: 'PUT', json: payload });
        showToast('Bab semester diperbarui.');
      } else {
        await api('/quiz/api/admin/chapters', { method: 'POST', json: payload });
        showToast('Bab semester ditambahkan.');
      }
      $('form-chapter').reset();
      $('ch-id').value = '';
      $('ch-active').checked = true;
      $('ch-form-title').textContent = 'Master Bab Semester';
      loadMasterData();
    } catch (err) { showToast(err.message, true); }
  });
  $('btn-ch-reset').addEventListener('click', () => {
    $('form-chapter').reset();
    $('ch-id').value = '';
    $('ch-active').checked = true;
    $('ch-form-title').textContent = 'Master Bab Semester';
  });
  $('btn-filter-ch').addEventListener('click', renderChaptersTable);

  // Modul 6 Events
  $('q-subject').addEventListener('change', () => syncChapterDropdown('q-subject', 'q-chapter', false));
  $('filter-q-subject').addEventListener('change', () => syncChapterDropdown('filter-q-subject', 'filter-q-chapter', true, 'Semua Bab'));
  $('imp-target-subject').addEventListener('change', () => syncChapterDropdown('imp-target-subject', 'imp-target-chapter', true, 'Ikuti kolom di file'));
  $('q-type').addEventListener('change', updateQuestionTypeUI);

  $('q-image-file').addEventListener('change', async (e) => {
    const file = e.target.files[0];
    if (!file) return;
    const fd = new FormData();
    fd.append('file', file);
    try {
      const res = await api('/quiz/api/admin/upload', { method: 'POST', body: fd });
      $('q-image-url').value = res.imageUrl;
      $('q-image-gallery').value = '';
      showQuestionImagePreview(res.imageUrl, `Terkompresi: ${res.width}x${res.height}px (${Math.round(res.sizeBytes / 1024)} KB .jpg)`);
      showToast('Gambar berhasil dioptimasi untuk iPad 1!');
    } catch (err) { showToast(err.message, true); }
  });

  $('q-image-gallery').addEventListener('change', () => {
    const url = $('q-image-gallery').value;
    $('q-image-url').value = url;
    showQuestionImagePreview(url, url ? `Galeri bawaan: ${url}` : '');
  });

  $('btn-q-clear-img').addEventListener('click', () => {
    $('q-image-url').value = '';
    $('q-image-gallery').value = '';
    $('q-image-file').value = '';
    showQuestionImagePreview('');
  });

  $('form-question').addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = $('q-id').value;
    const type = $('q-type').value;
    const options = type === 'multiple_choice'
      ? [$('q-opt-a').value, $('q-opt-b').value, $('q-opt-c').value, $('q-opt-d').value]
      : (type === 'true_false' ? ['Benar', 'Salah'] : null);

    const payload = {
      subjectId: Number($('q-subject').value),
      chapterId: Number($('q-chapter').value),
      type,
      questionText: $('q-text').value,
      imageUrl: $('q-image-url').value || null,
      options,
      answerKey: $('q-key').value,
      sampleAnswer: $('q-sample').value || null,
      points: Number($('q-points').value)
    };

    try {
      if (id) {
        await api(`/quiz/api/admin/questions/${id}`, { method: 'PUT', json: payload });
        showToast(`Soal #${id} berhasil diperbarui!`);
      } else {
        await api('/quiz/api/admin/questions', { method: 'POST', json: payload });
        showToast('Soal baru berhasil disimpan!');
      }
      resetQuestionForm();
      loadQuestions();
    } catch (err) { showToast(err.message, true); }
  });
  $('btn-q-reset').addEventListener('click', resetQuestionForm);
  $('btn-filter-q').addEventListener('click', loadQuestions);

  // Modul 4 Events (Import & Export)
  $('btn-dl-xlsx').addEventListener('click', () => downloadFile('/quiz/api/admin/import/template?format=xlsx', 'template_soal.xlsx'));
  $('btn-dl-csv').addEventListener('click', () => downloadFile('/quiz/api/admin/import/template?format=csv', 'template_soal.csv'));
  $('btn-exp-q-xlsx').addEventListener('click', () => {
    const sid = $('exp-q-subject').value;
    const url = `/quiz/api/admin/export?type=questions&format=xlsx${sid ? `&subjectId=${sid}` : ''}`;
    downloadFile(url, 'bank_soal.xlsx');
  });
  $('btn-exp-q-csv').addEventListener('click', () => {
    const sid = $('exp-q-subject').value;
    const url = `/quiz/api/admin/export?type=questions&format=csv${sid ? `&subjectId=${sid}` : ''}`;
    downloadFile(url, 'bank_soal.csv');
  });
  $('btn-exp-s-xlsx').addEventListener('click', () => downloadFile('/quiz/api/admin/export?type=students&format=xlsx', 'rekap_siswa.xlsx'));
  $('btn-exp-s-csv').addEventListener('click', () => downloadFile('/quiz/api/admin/export?type=students&format=csv', 'rekap_siswa.csv'));
  $('btn-exp-audit-csv').addEventListener('click', () => downloadFile('/quiz/api/admin/audit-logs/export', 'audit_trail_quizapp.csv'));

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
      loadMasterData();
      loadOverview();
    } catch (err) { showToast(err.message, true); }
  });

  async function enterApp() {
    $('admin-login-screen').classList.add('hidden');
    $('admin-app').classList.remove('hidden');
    await loadOverview();
    await loadMasterDropdowns();
  }

  if (getToken()) {
    enterApp();
  }
})();
