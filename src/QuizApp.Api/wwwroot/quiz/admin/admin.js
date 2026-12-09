(() => {
  const TOKEN_KEY = 'quizapp_admin_token';
  let categories = [];
  let subjects = [];
  let chapters = [];
  let cachedUsers = [];
  let cachedQuestions = [];
  let cachedAuditLogs = [];
  let cachedOvAudits = [];
  let cachedDbTables = [];
  let cachedImportRows = [];
  let builtInImages = [];
  let currentPreviewId = null;

  const $ = (id) => document.getElementById(id);
  const esc = (s) => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const getToken = () => localStorage.getItem(TOKEN_KEY) || '';

  function formatBytes(bytes) {
    const n = Number(bytes || 0);
    if (n < 1024) return `${n} B`;
    if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`;
    return `${(n / (1024 * 1024)).toFixed(2)} MB`;
  }

  function formatNumber(n) {
    return Number(n || 0).toLocaleString('id-ID');
  }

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
    if ($('admin-username')) $('admin-username').value = '';
    if ($('admin-password')) $('admin-password').value = '';
    $('admin-app').classList.add('hidden');
    $('admin-login-screen').classList.remove('hidden');
  }

  // ==================== UNIVERSAL PAGINATION ENGINE ====================
  const pgState = {
    dbTables: { page: 1, pageSize: 5, sizes: [5, 10, 20] },
    ovAudits: { page: 1, pageSize: 5, sizes: [5, 10, 20, 50] },
    users: { page: 1, pageSize: 10, sizes: [10, 20, 50, 100] },
    audit: { page: 1, pageSize: 10, sizes: [10, 20, 50, 100] },
    importPreview: { page: 1, pageSize: 10, sizes: [10, 20, 50, 100] },
    categories: { page: 1, pageSize: 5, sizes: [5, 10, 20] },
    subjects: { page: 1, pageSize: 10, sizes: [10, 20, 50, 100] },
    chapters: { page: 1, pageSize: 10, sizes: [10, 20, 50, 100] },
    questions: { page: 1, pageSize: 10, sizes: [10, 20, 50, 100] }
  };

  function buildPageNumbers(current, total) {
    if (total <= 7) {
      return Array.from({ length: total }, (_, i) => i + 1);
    }
    const pages = [1];
    const start = Math.max(2, current - 1);
    const end = Math.min(total - 1, current + 1);
    if (start > 2) pages.push('...');
    for (let p = start; p <= end; p++) pages.push(p);
    if (end < total - 1) pages.push('...');
    pages.push(total);
    return pages;
  }

  function renderPaginatedTable(key, items, { tbodyId, pagerId, colspan, emptyText, renderRow, resetPage = false }) {
    const st = pgState[key] || (pgState[key] = { page: 1, pageSize: 10, sizes: [10, 20, 50, 100] });
    if (resetPage) st.page = 1;

    const total = items.length;
    const totalPages = Math.max(1, Math.ceil(total / st.pageSize));
    if (st.page > totalPages) st.page = totalPages;
    if (st.page < 1) st.page = 1;

    const startIdx = (st.page - 1) * st.pageSize;
    const slice = items.slice(startIdx, startIdx + st.pageSize);
    const tbody = $(tbodyId);
    if (tbody) {
      tbody.innerHTML = slice.length
        ? slice.map(renderRow).join('')
        : `<tr><td colspan="${colspan}">${esc(emptyText)}</td></tr>`;
    }

    const pager = $(pagerId);
    if (!pager) return;

    const from = total === 0 ? 0 : startIdx + 1;
    const to = Math.min(total, startIdx + st.pageSize);
    const sizeOpts = (st.sizes || [10, 20, 50, 100])
      .map(sz => `<option value="${sz}" ${sz === st.pageSize ? 'selected' : ''}>${sz} / hal</option>`)
      .join('');

    const pageNums = buildPageNumbers(st.page, totalPages);
    const numButtons = pageNums.map(p => {
      if (p === '...') return '<span class="pg-ellipsis">&hellip;</span>';
      return `<button type="button" class="pg-btn ${p === st.page ? 'active' : ''}" data-pg="${p}">${p}</button>`;
    }).join('');

    pager.innerHTML = `
      <div class="pg-info">
        <span>Menampilkan <strong>${formatNumber(from)}&ndash;${formatNumber(to)}</strong> dari <strong>${formatNumber(total)}</strong> data (Hal. ${st.page}/${totalPages})</span>
        <select class="pg-size-select" aria-label="Jumlah baris per halaman">${sizeOpts}</select>
      </div>
      <div class="pg-controls">
        <button type="button" class="pg-btn" data-pg="1" ${st.page <= 1 ? 'disabled' : ''} title="Halaman Pertama">&laquo;</button>
        <button type="button" class="pg-btn" data-pg="${st.page - 1}" ${st.page <= 1 ? 'disabled' : ''} title="Sebelumnya">&lsaquo;</button>
        ${numButtons}
        <button type="button" class="pg-btn" data-pg="${st.page + 1}" ${st.page >= totalPages ? 'disabled' : ''} title="Berikutnya">&rsaquo;</button>
        <button type="button" class="pg-btn" data-pg="${totalPages}" ${st.page >= totalPages ? 'disabled' : ''} title="Halaman Terakhir">&raquo;</button>
      </div>
    `;

    const rerender = () => renderPaginatedTable(key, items, { tbodyId, pagerId, colspan, emptyText, renderRow, resetPage: false });
    pager.querySelectorAll('.pg-btn[data-pg]').forEach(btn => {
      btn.addEventListener('click', () => {
        const nextPage = Number(btn.dataset.pg);
        if (nextPage >= 1 && nextPage <= totalPages && nextPage !== st.page) {
          st.page = nextPage;
          rerender();
        }
      });
    });
    const sizeSelect = pager.querySelector('.pg-size-select');
    if (sizeSelect) {
      sizeSelect.addEventListener('change', () => {
        st.pageSize = Number(sizeSelect.value);
        st.page = 1;
        rerender();
      });
    }
  }

  // ==================== NAVIGATION & MASTER TABPAGE ====================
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
    if (tabName === 'duels') loadDuelsTab();
  }

  function switchMasterTab(subtabName) {
    document.querySelectorAll('.subtab-btn').forEach(btn => {
      const isActive = btn.dataset.masterTab === subtabName;
      btn.classList.toggle('active', isActive);
      btn.setAttribute('aria-selected', isActive ? 'true' : 'false');
    });
    document.querySelectorAll('.subtab-panel').forEach(panel => {
      panel.classList.toggle('hidden', panel.id !== `master-panel-${subtabName}`);
    });
  }

  // ==================== TAB 0: RINGKASAN + STATISTIK DATABASE ====================
  function renderDatabaseStats(dbStats) {
    if (!dbStats) return;
    $('db-file-badge').textContent = dbStats.dbFileName || 'quiz.db';
    $('db-engine').textContent = `${dbStats.engine || 'SQLite'} ${dbStats.sqliteVersion || ''}`.trim();
    const walNote = dbStats.walSizeBytes > 0 ? ` (+${formatBytes(dbStats.walSizeBytes)} WAL)` : '';
    $('db-size').textContent = `${formatBytes(dbStats.dbSizeBytes)}${walNote}`;
    $('db-journal').textContent = `${dbStats.journalMode || 'WAL'} / FK ${dbStats.foreignKeys ? 'ON' : 'OFF'}`;
    $('db-pages').textContent = `${formatNumber(dbStats.pageCount)} hal (${formatBytes(dbStats.pageSize)}/hal)`;
    $('db-tables-count').textContent = `${dbStats.totalTables ?? 0} tabel`;
    $('db-total-rows').textContent = formatNumber(dbStats.totalRows ?? 0);

    cachedDbTables = dbStats.tables || [];
    renderPaginatedTable('dbTables', cachedDbTables, {
      tbodyId: 'tbody-db-tables',
      pagerId: 'pg-db-tables',
      colspan: 5,
      emptyText: 'Belum ada informasi tabel database.',
      renderRow: (t) => `
        <tr>
          <td><code><strong>${esc(t.name)}</strong></code></td>
          <td><span class="pill pill-info">${esc(t.module)}</span></td>
          <td>${esc(t.description)}</td>
          <td><strong>${formatNumber(t.rowCount)}</strong></td>
          <td>
            <div class="prop-bar-wrap">
              <div class="prop-bar-track"><div class="prop-bar-fill" style="width:${Math.min(100, Math.max(t.rowCount > 0 ? 3 : 0, t.percentage))}%"></div></div>
              <span class="prop-bar-pct">${t.percentage}%</span>
            </div>
          </td>
        </tr>`
    });
  }

  function renderOverviewAudits(resetPage = false) {
    renderPaginatedTable('ovAudits', cachedOvAudits, {
      tbodyId: 'tbody-ov-audits',
      pagerId: 'pg-ov-audits',
      colspan: 5,
      emptyText: 'Belum ada aktivitas audit.',
      resetPage,
      renderRow: (a) => {
        const isDanger = a.action.includes('DELETE') || a.action.includes('FAILED') || a.action.includes('CLEAR') || a.action.includes('RESET');
        const pillCls = isDanger ? 'pill-err' : (a.action === 'UPDATE' ? 'pill-warn' : 'pill-ok');
        return `
          <tr>
            <td><small>${esc(a.createdAt)}</small></td>
            <td>${esc(a.actor)}</td>
            <td><span class="pill pill-info">${esc(a.module)}</span></td>
            <td><span class="pill ${pillCls}">${esc(a.action)}</span></td>
            <td>${esc(a.summary)}</td>
          </tr>`;
      }
    });
  }

  async function loadOverview() {
    try {
      const d = await api('/quiz/api/admin/overview');
      $('st-categories').textContent = formatNumber(d.categories);
      $('st-subjects').textContent = formatNumber(d.subjects);
      $('st-chapters').textContent = formatNumber(d.chapters);
      $('st-questions').textContent = formatNumber(d.questions);
      $('st-img-questions').textContent = formatNumber(d.imageQuestions ?? 0);
      $('st-students').textContent = formatNumber(d.students);
      $('st-plays').textContent = formatNumber(d.plays);
      $('st-audits').textContent = formatNumber(d.auditLogs ?? 0);
      if (d.appName) {
        $('brand-app-name').textContent = d.appName;
        document.title = `Panel Admin — ${d.appName}`;
        if ($('admin-login-app-title')) $('admin-login-app-title').textContent = `${d.appName} — Admin`;
      }
      $('ov-maintenance-badge').classList.toggle('hidden', !d.maintenanceMode);

      renderDatabaseStats(d.databaseStats);
      cachedOvAudits = d.recentAudits || [];
      renderOverviewAudits(true);
    } catch (e) { showToast(e.message, true); }
  }

  // ==================== MODUL 1: PENGELOLAAN USER ====================
  function renderUsersTable(resetPage = false) {
    renderPaginatedTable('users', cachedUsers, {
      tbodyId: 'tbody-students',
      pagerId: 'pg-users',
      colspan: 7,
      emptyText: 'Belum ada user terdaftar.',
      resetPage,
      renderRow: (s) => `
        <tr>
          <td><strong>${esc(s.fullName)}</strong><br><small class="muted">#${s.id} &bull; ${s.profileCompleted ? 'Profil Lengkap' : 'Belum Lengkap'}</small></td>
          <td>${esc(s.email)}<br><small>${esc(s.phone)}</small></td>
          <td><span class="pill pill-info">${esc(s.educationLevel)}</span> ${s.gradeLevel ? `Kls ${s.gradeLevel}` : 'Semua (*)'}</td>
          <td>${esc(s.schoolName || '-')}<br><small>Wali: ${esc(s.homeroomTeacher || '-')}</small></td>
          <td>&#10084; ${s.lives.currentLives}/${s.lives.maxLives}</td>
          <td><strong>&#9733; ${s.totalStars}</strong> &bull; Skor ${formatNumber(s.totalScore)}<br><small class="muted">⚔️ Elo ${s.duelRating ?? 1000} (${s.duelWins ?? 0}M/${s.duelLosses ?? 0}K)</small></td>
          <td>
            <div class="action-stack">
              <button class="btn btn-outline btn-sm" onclick="window._editUser(${s.id})">Edit</button>
              <button class="btn btn-outline btn-sm" onclick="window._resetUserPwd(${s.id})">Reset Pass</button>
              <button class="btn btn-outline btn-sm" onclick="window._resetLives(${s.id})">5 Nyawa</button>
              <button class="btn btn-outline btn-sm" onclick="window._resetDuelRating(${s.id})">Reset Duel</button>
              <button class="btn btn-danger btn-sm" onclick="window._delUser(${s.id})">Hapus</button>
            </div>
          </td>
        </tr>`
    });
  }

  async function loadUsers() {
    try {
      const qs = new URLSearchParams();
      if ($('filter-st-level').value) qs.set('level', $('filter-st-level').value);
      if ($('filter-st-grade').value !== '') qs.set('grade', $('filter-st-grade').value);
      if ($('filter-st-search').value.trim()) qs.set('search', $('filter-st-search').value.trim());

      cachedUsers = await api(`/quiz/api/admin/users?${qs.toString()}`);
      renderUsersTable(true);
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

  window._resetDuelRating = async (id) => {
    if (!confirm('Reset rating Elo & statistik Duel user ini kembali ke 1000? (Tercatat di Audit Trail)')) return;
    try {
      const res = await api(`/quiz/api/admin/users/${id}/reset-duel-rating`, { method: 'POST' });
      showToast(res.message || 'Rating Duel user berhasil di-reset.');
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

  // ==================== MODUL 2: AUDIT TRAIL + CHARTS ====================
  const MODULE_COLORS = {
    AUTH: '#2563eb',
    USERS: '#7c3aed',
    MASTER: '#0891b2',
    QUESTIONS: '#16a34a',
    IMPORT_EXPORT: '#d97706',
    CONFIG: '#db2777',
    AUDIT: '#475569'
  };
  const FALLBACK_PALETTE = ['#2563eb', '#16a34a', '#d97706', '#dc2626', '#7c3aed', '#0891b2', '#db2777', '#4f46e5', '#0d9488'];

  function actionColor(action, idx) {
    const a = String(action || '').toUpperCase();
    if (a.includes('DELETE') || a.includes('FAILED') || a.includes('CLEAR') || a.includes('RESET')) return '#dc2626';
    if (a.includes('UPDATE') || a.includes('CHANGE')) return '#d97706';
    if (a.includes('CREATE') || a.includes('REGISTER')) return '#16a34a';
    if (a.includes('LOGIN')) return '#2563eb';
    if (a.includes('IMPORT') || a.includes('EXPORT')) return '#0891b2';
    return FALLBACK_PALETTE[idx % FALLBACK_PALETTE.length];
  }

  function renderAuditCharts(stats) {
    const total = stats?.total ?? 0;
    $('audit-total-pill').textContent = `${formatNumber(total)} log tercatat`;

    // 1. Horizontal Bar Chart: Aktivitas per Modul
    const byMod = stats?.byModule || [];
    if (!byMod.length) {
      $('chart-audit-module').innerHTML = '<div class="chart-empty">Belum ada data aktivitas modul.</div>';
    } else {
      const maxMod = Math.max(...byMod.map(x => x.count), 1);
      $('chart-audit-module').innerHTML = `<div class="hbar-list">${byMod.map((m, idx) => {
        const pct = Math.round((m.count / maxMod) * 100);
        const share = total > 0 ? ((m.count * 100) / total).toFixed(0) : 0;
        const color = MODULE_COLORS[m.label] || FALLBACK_PALETTE[idx % FALLBACK_PALETTE.length];
        return `
          <div class="hbar-row" title="${esc(m.label)}: ${m.count} (${share}%)">
            <span class="hbar-label">${esc(m.label)}</span>
            <div class="hbar-track"><div class="hbar-fill" style="width:${Math.max(4, pct)}%;background:${color};"></div></div>
            <span class="hbar-val">${formatNumber(m.count)} <small class="muted">(${share}%)</small></span>
          </div>`;
      }).join('')}</div>`;
    }

    // 2. SVG Donut Chart: Distribusi Jenis Aksi
    const byAct = stats?.byAction || [];
    if (!byAct.length || total === 0) {
      $('chart-audit-action').innerHTML = '<div class="chart-empty">Belum ada data distribusi aksi.</div>';
    } else {
      const r = 56;
      const cx = 75;
      const cy = 75;
      const circ = 2 * Math.PI * r;
      let offset = 0;
      const slices = byAct.map((a, idx) => {
        const frac = a.count / total;
        const dash = frac * circ;
        const color = actionColor(a.label, idx);
        const seg = `<circle cx="${cx}" cy="${cy}" r="${r}" fill="none" stroke="${color}" stroke-width="22" stroke-dasharray="${dash.toFixed(2)} ${(circ - dash).toFixed(2)}" stroke-dashoffset="${(-offset).toFixed(2)}" transform="rotate(-90 ${cx} ${cy})"><title>${esc(a.label)}: ${a.count}</title></circle>`;
        offset += dash;
        return { seg, color, label: a.label, count: a.count, pct: ((a.count * 100) / total).toFixed(1) };
      });

      $('chart-audit-action').innerHTML = `
        <div class="donut-wrap">
          <svg width="150" height="150" viewBox="0 0 150 150" role="img" aria-label="Chart distribusi aksi audit">
            <circle cx="${cx}" cy="${cy}" r="${r}" fill="none" stroke="#f1f5f9" stroke-width="22"></circle>
            ${slices.map(s => s.seg).join('')}
            <text x="${cx}" y="${cy - 4}" text-anchor="middle" font-size="20" font-weight="800" fill="#0f172a">${formatNumber(total)}</text>
            <text x="${cx}" y="${cy + 14}" text-anchor="middle" font-size="10" font-weight="700" fill="#64748b">TOTAL LOG</text>
          </svg>
          <div class="donut-legend">
            ${slices.map(s => `
              <div class="donut-legend-item">
                <span class="donut-legend-left"><span class="donut-dot" style="background:${s.color};"></span>${esc(s.label)}</span>
                <strong>${formatNumber(s.count)} <small class="muted">(${s.pct}%)</small></strong>
              </div>`).join('')}
          </div>
        </div>`;
    }

    // 3. SVG Column Chart: Tren Aktivitas Harian (14 Hari Terakhir)
    const byDate = stats?.byDate || [];
    if (!byDate.length) {
      $('chart-audit-daily').innerHTML = '<div class="chart-empty">Belum ada data tren harian.</div>';
    } else {
      const width = 760;
      const height = 190;
      const padL = 36;
      const padR = 16;
      const padT = 24;
      const padB = 34;
      const chartW = width - padL - padR;
      const chartH = height - padT - padB;
      const maxVal = Math.max(...byDate.map(d => d.count), 1);
      const slotW = chartW / byDate.length;
      const barW = Math.min(44, Math.max(16, slotW * 0.56));

      const gridLines = [0, 0.25, 0.5, 0.75, 1].map(f => {
        const y = padT + chartH * (1 - f);
        const val = Math.round(maxVal * f);
        return `
          <line x1="${padL}" y1="${y.toFixed(1)}" x2="${width - padR}" y2="${y.toFixed(1)}" stroke="#e2e8f0" stroke-dasharray="${f === 0 ? '0' : '3 3'}"></line>
          <text x="${padL - 6}" y="${(y + 4).toFixed(1)}" text-anchor="end" font-size="10" fill="#64748b">${val}</text>`;
      }).join('');

      const bars = byDate.map((d, i) => {
        const bh = Math.max(3, (d.count / maxVal) * chartH);
        const x = padL + i * slotW + (slotW - barW) / 2;
        const y = padT + chartH - bh;
        const shortDate = d.date.length >= 10 ? d.date.slice(5) : d.date;
        return `
          <g>
            <rect x="${x.toFixed(1)}" y="${y.toFixed(1)}" width="${barW.toFixed(1)}" height="${bh.toFixed(1)}" rx="5" fill="#2563eb">
              <title>${esc(d.date)}: ${d.count} aktivitas</title>
            </rect>
            <text x="${(x + barW / 2).toFixed(1)}" y="${(y - 5).toFixed(1)}" text-anchor="middle" font-size="10.5" font-weight="700" fill="#0f172a">${d.count}</text>
            <text x="${(x + barW / 2).toFixed(1)}" y="${height - 12}" text-anchor="middle" font-size="10" fill="#475569">${esc(shortDate)}</text>
          </g>`;
      }).join('');

      $('chart-audit-daily').innerHTML = `
        <svg class="daily-svg" viewBox="0 0 ${width} ${height}" role="img" aria-label="Chart tren aktivitas audit harian">
          ${gridLines}
          ${bars}
        </svg>`;
    }
  }

  function renderAuditTable(resetPage = false) {
    renderPaginatedTable('audit', cachedAuditLogs, {
      tbodyId: 'tbody-audit',
      pagerId: 'pg-audit',
      colspan: 8,
      emptyText: 'Belum ada catatan audit.',
      resetPage,
      renderRow: (a) => {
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
      }
    });
  }

  async function loadAuditLogs() {
    try {
      const qs = new URLSearchParams();
      if ($('filter-audit-module').value) qs.set('module', $('filter-audit-module').value);
      if ($('filter-audit-action').value) qs.set('action', $('filter-audit-action').value);
      if ($('filter-audit-search').value.trim()) qs.set('search', $('filter-audit-search').value.trim());

      const qStr = qs.toString();
      const [list, stats] = await Promise.all([
        api(`/quiz/api/admin/audit-logs?${qStr}`),
        api(`/quiz/api/admin/audit-logs/stats?${qStr}`)
      ]);
      cachedAuditLogs = list;
      renderAuditCharts(stats);
      renderAuditTable(true);
    } catch (e) { showToast(e.message, true); }
  }

  // ==================== MODUL 3: KONFIGURASI APLIKASI ====================
  const SETTING_KEYS = [
    'app_name', 'school_name_default', 'max_lives', 'life_recovery_minutes',
    'default_pg_count', 'default_essay_count', 'default_pg_points', 'default_essay_points',
    'allow_registration', 'maintenance_mode',
    'umum_show_topics', 'umum_question_count',
    'umum_time_limit_seconds', 'umum_time_limit_50_seconds', 'umum_time_limit_70_seconds',
    'umum_difficulty',
    'umum_allow_essay', 'umum_points_per_question', 'umum_shuffle_questions',
    'umum_passing_score_percent', 'umum_deduct_life_on_wrong',
    'umum_advance_threshold_percent', 'umum_expert_threshold_percent',
    'duel_enabled', 'duel_allow_students', 'duel_tactical_enabled',
    'duel_rounds_count', 'duel_questions_per_round', 'duel_seconds_per_question',
    'duel_turn_timeout_hours', 'duel_bot_wait_seconds', 'duel_max_active_matches',
    'duel_friendly_ranked_daily_cap', 'duel_bot_elo_cap', 'duel_hof_archive_enabled',
    'show_fun_fact_students'
  ];

  function formatSecondsPreview(sec) {
    const n = Math.max(0, Number(sec || 0));
    if (n === 0) return '= Tanpa batas waktu';
    const m = Math.floor(n / 60);
    const s = n % 60;
    return `= ${m} menit ${s} detik`;
  }

  function updateUmumTimePreview() {
    const pairs = [
      ['cfg-umum_time_limit_seconds', 'cfg-umum-time-preview'],
      ['cfg-umum_time_limit_50_seconds', 'cfg-umum-time-50-preview'],
      ['cfg-umum_time_limit_70_seconds', 'cfg-umum-time-70-preview']
    ];
    pairs.forEach(([inputId, outId]) => {
      const el = $(inputId);
      const out = $(outId);
      if (el && out) out.textContent = formatSecondsPreview(el.value);
    });
  }

  async function loadSettings() {
    try {
      const data = await api('/quiz/api/admin/settings');
      const map = {};
      (data.settings || []).forEach(s => { map[s.key] = s.value; });
      SETTING_KEYS.forEach(k => {
        const el = $(`cfg-${k}`);
        if (el && map[k] !== undefined) el.value = map[k];
      });
      updateUmumTimePreview();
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

  // ==================== MODUL 5: MASTER DATA QUIZ (TABPAGE + PAGINATION) ====================
  async function loadMasterDropdowns() {
    [categories, subjects, chapters] = await Promise.all([
      api('/quiz/api/admin/categories'),
      api('/quiz/api/admin/subjects'),
      api('/quiz/api/admin/chapters')
    ]);

    $('cnt-master-categories').textContent = formatNumber(categories.length);
    $('cnt-master-subjects').textContent = formatNumber(subjects.length);
    $('cnt-master-chapters').textContent = formatNumber(chapters.length);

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
      renderCategoriesTable(true);
      renderSubjectsTable(true);
      renderChaptersTable(true);
    } catch (e) { showToast(e.message, true); }
  }

  function renderCategoriesTable(resetPage = false) {
    renderPaginatedTable('categories', categories, {
      tbodyId: 'tbody-categories',
      pagerId: 'pg-categories',
      colspan: 5,
      emptyText: 'Belum ada jenjang/kategori.',
      resetPage,
      renderRow: (c) => `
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
        </tr>`
    });
  }

  function renderSubjectsTable(resetPage = true) {
    const catFilter = $('filter-sub-cat').value;
    const kw = $('filter-sub-search').value.trim().toLowerCase();
    const list = subjects.filter(s =>
      (!catFilter || String(s.categoryId) === catFilter) &&
      (!kw || s.name.toLowerCase().includes(kw))
    );
    renderPaginatedTable('subjects', list, {
      tbodyId: 'tbody-subjects',
      pagerId: 'pg-subjects',
      colspan: 5,
      emptyText: 'Tidak ada mata pelajaran yang cocok.',
      resetPage,
      renderRow: (s) => `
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
        </tr>`
    });
  }

  function renderChaptersTable(resetPage = true) {
    const subFilter = $('filter-ch-subject').value;
    const semFilter = $('filter-ch-sem').value;
    const kw = ($('filter-ch-search')?.value || '').trim().toLowerCase();
    const list = chapters.filter(ch =>
      (!subFilter || String(ch.subjectId) === subFilter) &&
      (!semFilter || String(ch.semester) === semFilter) &&
      (!kw || ch.title.toLowerCase().includes(kw) || ch.subjectName.toLowerCase().includes(kw))
    );
    renderPaginatedTable('chapters', list, {
      tbodyId: 'tbody-chapters',
      pagerId: 'pg-chapters',
      colspan: 5,
      emptyText: 'Tidak ada bab yang cocok.',
      resetPage,
      renderRow: (ch) => `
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
        </tr>`
    });
  }

  window._editCat = (id) => {
    const c = categories.find(x => x.id === id);
    if (!c) return;
    switchMasterTab('categories');
    $('cat-id').value = c.id;
    $('cat-name').value = c.name;
    $('cat-order').value = c.sortOrder;
    $('cat-form-title').textContent = `Edit Jenjang #${c.id}`;
    window.scrollTo({ top: 0, behavior: 'smooth' });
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
    switchMasterTab('subjects');
    $('sub-id').value = s.id;
    $('sub-cat').value = String(s.categoryId);
    $('sub-name').value = s.name;
    $('sub-essay-mode').value = s.essayMode;
    $('sub-pg').value = s.pgCount;
    $('sub-es').value = s.essayCount;
    $('sub-active').checked = s.isActive;
    $('sub-form-title').textContent = `Edit Mapel #${s.id}`;
    window.scrollTo({ top: 0, behavior: 'smooth' });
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
    switchMasterTab('chapters');
    $('ch-id').value = ch.id;
    $('ch-subject').value = String(ch.subjectId);
    $('ch-semester').value = String(ch.semester);
    $('ch-period').value = ch.semesterPeriod;
    $('ch-num').value = ch.chapterNumber;
    $('ch-title').value = ch.title;
    $('ch-active').checked = ch.isActive;
    $('ch-form-title').textContent = `Edit Bab #${ch.id}`;
    window.scrollTo({ top: 0, behavior: 'smooth' });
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

  function renderQuestionsTable(resetPage = false) {
    $('q-count-badge').textContent = `${formatNumber(cachedQuestions.length)} soal ditemukan`;
    renderPaginatedTable('questions', cachedQuestions, {
      tbodyId: 'tbody-questions',
      pagerId: 'pg-questions',
      colspan: 6,
      emptyText: 'Belum ada soal yang cocok.',
      resetPage,
      renderRow: (q) => `
        <tr>
          <td>#${q.id}</td>
          <td><span class="pill pill-info">${esc(q.level)}</span> <strong>${esc(q.subjectName)}</strong><br><small>Sem ${q.semester} - ${esc(q.chapterTitle)}</small></td>
          <td>${esc(q.type)}<br><small class="muted">${q.points} poin</small></td>
          <td>${esc(q.questionText)}<br><small class="muted">Kunci: ${esc(q.answerKey)}</small>${(q.funFact || q.sampleAnswer) ? ` <span class="pill pill-ok" title="${esc(q.funFact || q.sampleAnswer)}">💡 Fakta Ajaib</span>` : ' <span class="pill pill-warn">Tanpa Fakta</span>'}</td>
          <td>${q.imageUrl ? `<img src="${esc(q.imageUrl)}" style="max-height:42px;border-radius:4px;">` : '-'}</td>
          <td>
            <div class="action-stack">
              <button class="btn btn-outline btn-sm" onclick="window._editQ(${q.id})">Edit</button>
              <button class="btn btn-danger btn-sm" onclick="window._delQ(${q.id})">Hapus</button>
            </div>
          </td>
        </tr>`
    });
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
      renderQuestionsTable(true);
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
    if ($('q-fun-fact')) $('q-fun-fact').value = q.funFact || '';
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

  // ==================== MODUL 4: IMPORT PREVIEW PAGINATION ====================
  function renderImportPreviewTable(resetPage = false) {
    renderPaginatedTable('importPreview', cachedImportRows, {
      tbodyId: 'tbody-import-preview',
      pagerId: 'pg-import-preview',
      colspan: 6,
      emptyText: 'Tidak ada baris data pada file import.',
      resetPage,
      renderRow: (r) => `
        <tr class="${!r.isValid ? 'row-err' : (r.isDuplicate ? 'row-dup' : '')}">
          <td>#${r.rowNumber}</td>
          <td>${!r.isValid ? '<span class="pill pill-err">Error</span>' : (r.isDuplicate ? '<span class="pill pill-warn">Duplikat</span>' : '<span class="pill pill-ok">Valid</span>')}</td>
          <td>${esc(r.level)} / ${esc(r.subjectName)}<br><small>Sem ${r.semester} (${r.semesterPeriod === 'early_mid' ? 'UTS' : 'UAS'}) - ${esc(r.chapterTitle)}</small></td>
          <td>${esc(r.type)}</td>
          <td>${esc(r.questionText)}</td>
          <td>${r.errors.length ? esc(r.errors.join('; ')) : (r.imageRef ? `Gambar: ${esc(r.imageRef)}` : 'Siap disimpan')}</td>
        </tr>`
    });
  }

  // ==================== EVENT LISTENERS ====================
  $('admin-login-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    $('login-error').classList.add('hidden');
    const username = ($('admin-username')?.value || '').trim();
    const password = $('admin-password')?.value || '';
    if (!username || !password) {
      $('login-error').textContent = 'Username dan Password admin wajib diisi.';
      $('login-error').classList.remove('hidden');
      return;
    }
    try {
      const d = await api('/quiz/api/admin/login', { method: 'POST', json: { username, password } });
      localStorage.setItem(TOKEN_KEY, d.token);
      $('admin-username').value = '';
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
  document.querySelectorAll('.subtab-btn').forEach(b => b.addEventListener('click', () => switchMasterTab(b.dataset.masterTab)));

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
  ['cfg-umum_time_limit_seconds', 'cfg-umum_time_limit_50_seconds', 'cfg-umum_time_limit_70_seconds'].forEach(id => {
    if ($(id)) $(id).addEventListener('input', updateUmumTimePreview);
  });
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
  $('btn-filter-sub').addEventListener('click', () => renderSubjectsTable(true));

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
  $('btn-filter-ch').addEventListener('click', () => renderChaptersTable(true));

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
      funFact: ($('q-fun-fact')?.value || '').trim() || null,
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

  // ==================== MODUL 7: MONITORING DUEL OTAK & MODERASI HALL OF FAME DUEL ====================
  let duelsPage = 1;
  const duelsPageSize = 15;

  async function loadDuelsTab(page = 1) {
    duelsPage = page;
    try {
      const qs = new URLSearchParams({ page: String(duelsPage), pageSize: String(duelsPageSize) });
      if ($('filter-duel-status')?.value) qs.set('status', $('filter-duel-status').value);
      if ($('filter-duel-mode')?.value) qs.set('mode', $('filter-duel-mode').value);
      if ($('filter-duel-search')?.value.trim()) qs.set('search', $('filter-duel-search').value.trim());

      const [st, list] = await Promise.all([
        api('/quiz/api/admin/duels/stats'),
        api(`/quiz/api/admin/duels?${qs.toString()}`)
      ]);

      $('dst-total').textContent = formatNumber(st.totalMatches);
      $('dst-active').textContent = formatNumber(st.activeMatches);
      $('dst-finished').textContent = formatNumber(st.finishedMatches);
      $('dst-modes').textContent = `${formatNumber(st.classicMatches)} / ${formatNumber(st.tacticalMatches)}`;
      $('dst-types').textContent = `${formatNumber(st.humanMatches)} / ${formatNumber(st.botMatches)}`;
      $('dst-queue').textContent = formatNumber(st.queueCount);
      $('dst-hof').textContent = formatNumber(st.seasonalArchiveRows);
      $('dst-funfact').textContent = formatNumber(st.questionsWithFunFact);

      $('duels-total-pill').textContent = `${formatNumber(list.total)} duel`;
      const items = list.items || [];
      $('tbody-duels').innerHTML = items.length
        ? items.map(m => `
          <tr>
            <td>#${m.id}</td>
            <td><span class="pill ${m.mode === 'tactical' ? 'pill-warn' : 'pill-info'}">${esc(m.mode)}</span><br><small class="muted">${esc(m.matchType)} ${m.isRanked ? '• Ranked' : '• Unranked'}</small></td>
            <td><strong>${esc(m.player1Name)}</strong> vs <strong>${esc(m.player2Name || '-')}</strong></td>
            <td><strong>${m.p1Score} - ${m.p2Score}</strong><br><small class="muted">Ronde ${m.currentRound}/${m.totalRounds}</small></td>
            <td><small>P1: ${m.p1RatingDelta >= 0 ? '+' : ''}${m.p1RatingDelta} | P2: ${m.p2RatingDelta >= 0 ? '+' : ''}${m.p2RatingDelta}</small></td>
            <td><span class="pill ${m.status === 'finished' ? 'pill-ok' : (m.status === 'in_progress' ? 'pill-info' : 'pill-warn')}">${esc(m.status)}</span></td>
            <td><small>${esc(m.createdAt)}</small></td>
          </tr>`).join('')
        : '<tr><td colspan="7">Belum ada pertandingan duel yang cocok.</td></tr>';

      const pager = $('pg-duels');
      if (pager) {
        pager.innerHTML = `
          <span class="pg-info">Halaman ${list.page} dari ${list.totalPages} (${formatNumber(list.total)} duel)</span>
          <div class="pg-controls">
            <button type="button" class="pg-btn" id="btn-duels-prev" ${list.page <= 1 ? 'disabled' : ''}>&laquo; Prev</button>
            <button type="button" class="pg-btn" id="btn-duels-next" ${list.page >= list.totalPages ? 'disabled' : ''}>Next &raquo;</button>
          </div>`;
        const prevBtn = $('btn-duels-prev');
        const nextBtn = $('btn-duels-next');
        if (prevBtn) prevBtn.addEventListener('click', () => loadDuelsTab(Math.max(1, duelsPage - 1)));
        if (nextBtn) nextBtn.addEventListener('click', () => loadDuelsTab(duelsPage + 1));
      }
    } catch (e) { showToast(e.message, true); }
  }

  if ($('btn-duels-refresh')) $('btn-duels-refresh').addEventListener('click', () => loadDuelsTab(duelsPage));
  if ($('btn-filter-duels')) $('btn-filter-duels').addEventListener('click', () => loadDuelsTab(1));
  if ($('form-duel-hof-snapshot')) {
    $('form-duel-hof-snapshot').addEventListener('submit', async (e) => {
      e.preventDefault();
      try {
        const res = await api('/quiz/api/admin/duels/hall-of-fame/snapshot', {
          method: 'POST',
          json: {
            periodType: $('hof-snap-period').value,
            seasonKey: $('hof-snap-key').value.trim() || null
          }
        });
        showToast(res.message || 'Arsip Hall of Fame Duel berhasil disimpan!');
        $('hof-snap-key').value = '';
        loadDuelsTab(duelsPage);
      } catch (err) { showToast(err.message, true); }
    });
  }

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
      cachedImportRows = data.rows || [];
      renderImportPreviewTable(true);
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
      cachedImportRows = [];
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

  async function loadPublicAppName() {
    try {
      const res = await fetch('/quiz/api/config/public');
      if (!res.ok) return;
      const cfg = await res.json();
      if (cfg && cfg.appName) {
        document.title = `Panel Admin — ${cfg.appName}`;
        if ($('brand-app-name')) $('brand-app-name').textContent = cfg.appName;
        if ($('admin-login-app-title')) $('admin-login-app-title').textContent = `${cfg.appName} — Admin`;
      }
    } catch { /* ignore */ }
  }

  loadPublicAppName();

  if (getToken()) {
    enterApp();
  }
})();
