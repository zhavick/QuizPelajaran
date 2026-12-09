/**
 * Fase G7: Klien Modern & PWA Duel Otak (/duel/duel.js).
 * Menghubungkan REST API Duel/Sosial/Hall of Fame + SignalR Real-Time (/quiz/hubs/duel)
 * + Modular SVG Avatar Builder (<dialog>) + Mode Klasik & Mode Taktis + WebAudio SFX.
 */
(() => {
  'use strict';

  const TOKEN_KEY = 'quizapp_student_token';
  const USER_KEY = 'quizapp_student_user';
  const SFX_KEY = 'quizapp_duel_sfx';

  const $ = (id) => document.getElementById(id);
  const esc = (s) => String(s ?? '')
    .replace(/&/g, '&amp;').replace(/</g, '&lt;')
    .replace(/>/g, '&gt;').replace(/"/g, '&quot;');

  let currentUser = null;
  let lobbyData = null;
  let activeMatchId = null;
  let activeMatchDetail = null;
  let playState = null; // { matchId, mode, roundNumber, subjectName, secondsPerQuestion, myPowerups, questions, index, crowdMap, timerId }
  let hofCategory = 'elo';
  let hofPeriod = 'all';
  let avatarCatalog = null;
  let avatarDraft = null;
  let avatarDraftId = 'custom';
  let avatarActiveTab = 'presets';
  let hub = null;
  let sfxEnabled = localStorage.getItem(SFX_KEY) !== 'off';
  let audioCtx = null;
  let toastTimer = null;
  let emoteTimer = null;

  // ==================== TOKEN & API HELPERS ====================
  const getToken = () => {
    try { return localStorage.getItem(TOKEN_KEY) || ''; } catch { return ''; }
  };
  const setSession = (token, user) => {
    try {
      localStorage.setItem(TOKEN_KEY, token || '');
      localStorage.setItem(USER_KEY, JSON.stringify(user || null));
    } catch { /* ignore */ }
  };
  const clearSession = () => {
    try {
      localStorage.removeItem(TOKEN_KEY);
      localStorage.removeItem(USER_KEY);
    } catch { /* ignore */ }
  };

  function showToast(msg, kind = 'ok') {
    const el = $('duel-toast');
    if (!el) return;
    el.textContent = msg;
    el.className = `toast ${kind === 'error' ? 'toast-error' : (kind === 'info' ? 'toast-info' : '')}`;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.add('hidden'), 4200);
  }

  async function api(url, opts = {}) {
    const headers = Object.assign({ Accept: 'application/json' }, opts.headers || {});
    const tok = getToken();
    if (tok) headers.Authorization = `Bearer ${tok}`;
    let body = opts.body;
    if (opts.json !== undefined) {
      headers['Content-Type'] = 'application/json';
      body = JSON.stringify(opts.json);
    }
    const res = await fetch(url, { method: opts.method || 'GET', headers, body });
    const data = await res.json().catch(() => ({}));
    if (res.status === 401) {
      handleUnauthorized();
      throw new Error(data.error || 'Sesi berakhir. Silakan login kembali.');
    }
    if (!res.ok) {
      const err = new Error(data.error || `HTTP ${res.status}`);
      err.status = res.status;
      err.code = data.code || '';
      throw err;
    }
    return data;
  }

  // ==================== WEBAUDIO SYNTHESIZED SFX (ZERO EXTERNAL FILES) ====================
  function playSfx(kind) {
    if (!sfxEnabled) return;
    try {
      const AudioCtor = window.AudioContext || window.webkitAudioContext;
      if (!AudioCtor) return;
      if (!audioCtx) audioCtx = new AudioCtor();
      if (audioCtx.state === 'suspended') audioCtx.resume();

      const now = audioCtx.currentTime;
      const tone = (freq, start, dur, type = 'sine', gainVal = 0.12) => {
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = type;
        osc.frequency.setValueAtTime(freq, start);
        g.gain.setValueAtTime(gainVal, start);
        g.gain.exponentialRampToValueAtTime(0.001, start + dur);
        osc.connect(g);
        g.connect(audioCtx.destination);
        osc.start(start);
        osc.stop(start + dur);
      };

      if (kind === 'correct') {
        tone(523.25, now, 0.14, 'triangle', 0.14);
        tone(659.25, now + 0.08, 0.22, 'triangle', 0.14);
      } else if (kind === 'wrong') {
        tone(220, now, 0.18, 'sawtooth', 0.09);
        tone(165, now + 0.12, 0.22, 'sawtooth', 0.09);
      } else if (kind === 'powerup') {
        tone(440, now, 0.1, 'sine', 0.12);
        tone(660, now + 0.07, 0.12, 'sine', 0.12);
        tone(880, now + 0.14, 0.18, 'sine', 0.12);
      } else if (kind === 'emote') {
        tone(740, now, 0.09, 'sine', 0.09);
      } else if (kind === 'win') {
        tone(523.25, now, 0.14, 'triangle', 0.14);
        tone(659.25, now + 0.12, 0.14, 'triangle', 0.14);
        tone(783.99, now + 0.24, 0.16, 'triangle', 0.14);
        tone(1046.5, now + 0.36, 0.34, 'triangle', 0.16);
      }
    } catch { /* ignore audio errors */ }
  }

  function updateSfxButton() {
    const btn = $('btn-sfx-toggle');
    if (btn) btn.textContent = sfxEnabled ? '🔊 SFX: ON' : '🔇 SFX: OFF';
  }

  // ==================== VIEW NAVIGATION ====================
  const VIEWS = ['lobby', 'match', 'play', 'hof', 'friends'];

  function showView(name) {
    stopPlayTimer();
    VIEWS.forEach(v => {
      const el = $(`duel-${v}-view`);
      if (el) el.classList.toggle('hidden', v !== name);
    });
    document.querySelectorAll('.primary-nav .nav-pill').forEach(btn => {
      btn.classList.toggle('active', btn.dataset.view === name);
    });
  }

  function handleUnauthorized() {
    if (hub) hub.stop();
    clearSession();
    currentUser = null;
    $('duel-app-shell').classList.add('hidden');
    $('duel-auth-view').classList.remove('hidden');
  }

  function showAuthScreen(isStudentBlocked = false) {
    if (hub) hub.stop();
    $('duel-app-shell').classList.add('hidden');
    $('duel-auth-view').classList.remove('hidden');
    $('auth-student-notice').classList.toggle('hidden', !isStudentBlocked);
    $('auth-error').classList.add('hidden');
  }

  // ==================== SIGNALR REAL-TIME CONNECTION ====================
  function connectRealtime() {
    if (hub) hub.stop();
    hub = new window.SignalRLite('/quiz/hubs/duel', getToken);

    hub.onStateChange((st) => {
      const pill = $('rt-status-pill');
      const txt = $('rt-status-text');
      if (!pill || !txt) return;
      pill.classList.remove('online', 'reconnecting');
      if (st === 'connected') {
        pill.classList.add('online');
        txt.textContent = 'Live Real-Time';
        if (activeMatchId) hub.invoke('JoinMatch', activeMatchId).catch(() => {});
      } else if (st === 'reconnecting' || st === 'connecting') {
        pill.classList.add('reconnecting');
        txt.textContent = 'Menyambung...';
      } else {
        txt.textContent = 'Mode Turn-Based';
      }
    });

    hub.on('ChallengeReceived', (payload) => {
      playSfx('powerup');
      showToast(`⚔️ Tantangan Duel (${payload.mode || 'classic'}) masuk dari ${payload.fromName || 'Teman'}!`, 'info');
      loadLobby();
    });

    hub.on('MatchMatched', (payload) => {
      playSfx('win');
      showToast(`🎯 Lawan ditemukan: ${payload.opponentName || 'Penantang'}!`, 'ok');
      if (payload.matchId) openMatch(payload.matchId);
      else loadLobby();
    });

    hub.on('MatchUpdated', (payload) => {
      if (activeMatchId && payload && Number(payload.matchId) === Number(activeMatchId)) {
        // Jangan ganggu jika user sedang menjawab soal di play view
        if ($('duel-play-view').classList.contains('hidden')) {
          openMatch(activeMatchId, true);
        }
      }
      loadLobby(true);
    });

    hub.on('QuickEmoteReceived', (payload) => {
      playSfx('emote');
      if (activeMatchId && Number(payload.matchId) === Number(activeMatchId)) {
        const banner = $('live-emote-banner');
        banner.innerHTML = `<span class="emote-bubble">${esc(payload.emoji)} ${esc(payload.fromName)}: "${esc(payload.label)}"</span>`;
        banner.classList.remove('hidden');
        clearTimeout(emoteTimer);
        emoteTimer = setTimeout(() => banner.classList.add('hidden'), 4500);
      } else {
        showToast(`${payload.emoji} ${payload.fromName}: ${payload.label}`, 'info');
      }
    });

    hub.on('FriendPresenceChanged', () => {
      if (!$('duel-friends-view').classList.contains('hidden')) {
        loadFriendsView(true);
      }
    });

    hub.on('OpponentDisconnected', (payload) => {
      if (activeMatchId && Number(payload.matchId) === Number(activeMatchId)) {
        showToast(`⚠️ Lawan terputus (grace period ${payload.graceSeconds || 20} dtk). Duel tetap tersimpan!`, 'info');
      }
    });

    hub.on('OpponentReconnected', (payload) => {
      if (activeMatchId && Number(payload.matchId) === Number(activeMatchId)) {
        showToast('✅ Lawan terhubung kembali secara real-time!', 'ok');
      }
    });

    hub.start();
  }

  // ==================== LOBBY VIEW ====================
  async function loadLobby(silent = false) {
    try {
      const data = await api('/quiz/api/duel/lobby');
      lobbyData = data;
      currentUser = data.me;
      renderLobby(data);
    } catch (err) {
      if (err.code === 'DUEL_NOT_ALLOWED') {
        showAuthScreen(true);
        return;
      }
      if (!silent) showToast(err.message, 'error');
    }
  }

  function renderLobby(data) {
    const me = data.me;
    $('hero-avatar-slot').innerHTML = window.AvatarRenderer.renderSvg(me.avatarConfig, 78);
    $('hero-name').textContent = me.fullName;
    $('hero-division').textContent = `🏅 ${me.duelDivision}`;
    $('hero-protier').textContent = me.proTier || 'Beginner Pro';
    $('hero-friend-code').textContent = me.friendCode || '-';
    $('hero-xp-text').textContent = `Level ${me.duelLevel} • ${me.duelXp} XP • Puncak Elo: ${me.peakDuelRating}`;
    $('hero-elo').textContent = String(me.duelRating);
    $('hero-wld').textContent = `${me.duelWins} / ${me.duelLosses}`;
    $('hero-streak').textContent = `🔥 ${me.duelStreak}`;

    // Mode Taktis toggle jika dinonaktifkan Admin
    const modeSel = $('challenge-mode-select');
    const tacOpt = modeSel?.querySelector('option[value="tactical"]');
    if (tacOpt) {
      tacOpt.disabled = !data.tacticalEnabled;
      if (!data.tacticalEnabled && modeSel.value === 'tactical') modeSel.value = 'classic';
    }

    // Matchmaking status banner
    const mm = data.matchmaking || {};
    $('matchmaking-banner').classList.toggle('hidden', !mm.inQueue);
    if (mm.inQueue) {
      $('matchmaking-text').textContent = `🔍 Sedang mencari lawan acak (${mm.mode === 'tactical' ? 'Mode Taktis' : 'Mode Klasik'})...`;
    }

    // Undangan masuk
    const invites = data.incomingInvites || [];
    $('lobby-invites-list').innerHTML = invites.length
      ? invites.map(m => `
        <div class="match-row">
          <div class="match-row-left">
            ${window.AvatarRenderer.renderSvg(m.opponent.avatarConfig, 46)}
            <div>
              <strong>${esc(m.opponent.fullName)}</strong>
              <div>
                <span class="pill ${m.mode === 'tactical' ? 'pill-purple' : 'pill-indigo'}">${m.mode === 'tactical' ? '🎯 Taktis' : '🛡️ Klasik'}</span>
                <span class="pill pill-slate">Elo ${m.opponent.duelRating}</span>
              </div>
            </div>
          </div>
          <div style="display:flex;gap:6px;">
            <button type="button" class="btn btn-emerald btn-sm" data-act="accept" data-id="${m.matchId}">Terima</button>
            <button type="button" class="btn btn-danger btn-sm" data-act="decline" data-id="${m.matchId}">Tolak</button>
          </div>
        </div>`).join('')
      : '<p style="color:var(--text-muted);margin:0;">Belum ada undangan duel masuk.</p>';

    // Pertandingan aktif
    const active = data.activeMatches || [];
    $('lobby-active-count').textContent = `${active.length} aktif`;
    $('lobby-active-list').innerHTML = active.length
      ? active.map(m => `
        <div class="match-row">
          <div class="match-row-left">
            ${window.AvatarRenderer.renderSvg(m.opponent.avatarConfig, 46)}
            <div>
              <strong>${esc(m.opponent.fullName)} ${m.opponent.isBot ? '🤖' : ''}</strong>
              <div style="font-size:0.82rem;color:var(--text-muted);">
                Ronde ${m.currentRound}/${m.totalRounds} • ${esc(m.turnHint || m.status)}
              </div>
            </div>
          </div>
          <div style="display:flex;align-items:center;gap:10px;">
            <span class="match-score-big">${m.myScore} - ${m.opponentScore}</span>
            <button type="button" class="btn ${m.isMyTurn ? 'btn-primary' : 'btn-outline'} btn-sm" data-act="open-match" data-id="${m.matchId}">
              ${m.isMyTurn ? 'Main »' : 'Lihat'}
            </button>
          </div>
        </div>`).join('')
      : '<p style="color:var(--text-muted);margin:0;">Belum ada pertandingan berjalan. Yuk mulai Quick Match atau lawan Bot AI!</p>';

    // Category Mastery
    const mastery = data.categoryMastery || [];
    $('lobby-mastery-grid').innerHTML = mastery.length
      ? mastery.map(c => `
        <div class="mastery-item">
          <div class="mastery-top">
            <span>${esc(c.subjectName)}</span>
            <span>${c.accuracyPercent}% (${c.correct}/${c.answered})</span>
          </div>
          <div class="bar-track"><div class="bar-fill" style="width:${Math.min(100, c.accuracyPercent)}%;"></div></div>
        </div>`).join('')
      : '<p style="color:var(--text-muted);margin:0;">Mainkan duel untuk membangun statistik Category Mastery.</p>';

    // Riwayat
    const history = data.recentHistory || [];
    $('lobby-history-list').innerHTML = history.length
      ? history.map(m => {
        const badgeCls = m.outcome === 'win' ? 'pill-emerald' : (m.outcome === 'loss' ? 'pill-rose' : 'pill-slate');
        const outcomeLbl = m.outcome === 'win' ? 'MENANG' : (m.outcome === 'loss' ? 'KALAH' : (m.status === 'finished' ? 'SERI' : m.status.toUpperCase()));
        const deltaStr = m.myRatingDelta > 0 ? `+${m.myRatingDelta}` : String(m.myRatingDelta || 0);
        return `
          <div class="match-row">
            <div class="match-row-left">
              ${window.AvatarRenderer.renderSvg(m.opponent.avatarConfig, 40)}
              <div>
                <strong>vs ${esc(m.opponent.fullName)}</strong>
                <div>
                  <span class="pill ${badgeCls}">${outcomeLbl}</span>
                  <span class="pill pill-slate">${m.mode === 'tactical' ? '🎯 Taktis' : '🛡️ Klasik'}</span>
                  <span class="pill pill-gold">Elo ${deltaStr}</span>
                </div>
              </div>
            </div>
            <div style="display:flex;align-items:center;gap:10px;">
              <strong>${m.myScore} - ${m.opponentScore}</strong>
              <button type="button" class="btn btn-outline btn-sm" data-act="open-match" data-id="${m.matchId}">Detail</button>
            </div>
          </div>`;
      }).join('')
      : '<p style="color:var(--text-muted);margin:0;">Belum ada riwayat pertandingan selesai.</p>';
  }

  // ==================== 6-ROUND MATCH BOARD VIEW ====================
  async function openMatch(matchId, silent = false) {
    try {
      activeMatchId = Number(matchId);
      const detail = await api(`/quiz/api/duel/${activeMatchId}`);
      activeMatchDetail = detail;
      showView('match');
      renderMatchDetail(detail);
      if (hub && hub.state === 'connected') {
        hub.invoke('JoinMatch', activeMatchId).catch(() => {});
      }
    } catch (err) {
      if (!silent) showToast(err.message, 'error');
    }
  }

  function renderMatchDetail(d) {
    $('m-p1-avatar').innerHTML = window.AvatarRenderer.renderSvg(d.player1.avatarConfig, 72);
    $('m-p1-name').textContent = d.player1.fullName + (d.mySlot === 1 ? ' (Kamu)' : '');
    $('m-p1-rating').textContent = `Elo ${d.player1.duelRating}${d.status === 'finished' ? ` (${d.p1RatingDelta >= 0 ? '+' : ''}${d.p1RatingDelta})` : ''}`;
    $('m-p1-score').textContent = String(d.p1Score);

    $('m-p2-avatar').innerHTML = window.AvatarRenderer.renderSvg(d.player2.avatarConfig, 72);
    $('m-p2-name').textContent = d.player2.fullName + (d.player2.isBot ? ' 🤖' : (d.mySlot === 2 ? ' (Kamu)' : ''));
    $('m-p2-rating').textContent = `Elo ${d.player2.duelRating}${d.status === 'finished' && !d.player2.isBot ? ` (${d.p2RatingDelta >= 0 ? '+' : ''}${d.p2RatingDelta})` : ''}`;
    $('m-p2-score').textContent = String(d.p2Score);

    $('m-mode-badge').textContent = d.mode === 'tactical' ? '🎯 MODE TAKTIS' : '🛡️ MODE KLASIK';
    $('m-ranked-pill').textContent = d.isRanked ? 'Ranked Elo' : 'Friendly Unranked';
    $('m-status-text').textContent = d.status === 'finished'
      ? (d.winnerSlot === 0 ? '🤝 Pertandingan Seri!' : (d.winnerSlot === d.mySlot ? '🏆 KAMU MENANG!' : '💪 Lawan Menang — Balas di Rematch!'))
      : `Ronde ${d.currentRound} / ${d.totalRounds} • ${d.status}`;

    $('btn-match-forfeit').classList.toggle('hidden', d.status !== 'in_progress');
    $('btn-match-rematch').classList.toggle('hidden', d.status !== 'finished');
    $('match-emote-bar').classList.toggle('hidden', d.player2.isBot || d.status !== 'in_progress');

    // Action card (Accept / Choose Category / Play Round / Waiting / Finished)
    const actCard = $('match-action-card');
    if (d.status === 'waiting_accept') {
      if (d.mySlot === 2) {
        actCard.innerHTML = `
          <div style="text-align:center;">
            <h3 style="margin-top:0;">⚔️ Kamu Ditantang Duel!</h3>
            <p>Terima tantangan untuk memulai Ronde 1 sekarang.</p>
            <div style="display:flex;justify-content:center;gap:10px;">
              <button type="button" class="btn btn-emerald" id="btn-inline-accept">✅ Terima Tantangan</button>
              <button type="button" class="btn btn-danger" id="btn-inline-decline">✕ Tolak</button>
            </div>
          </div>`;
        $('btn-inline-accept').onclick = () => acceptMatch(d.matchId);
        $('btn-inline-decline').onclick = () => declineMatch(d.matchId);
      } else {
        actCard.innerHTML = '<p style="margin:0;text-align:center;font-weight:700;">⏳ Menunggu lawan menerima tantangan duel...</p>';
      }
    } else if (d.status === 'in_progress') {
      const curR = (d.rounds || []).find(r => r.roundNumber === d.currentRound);
      if (curR && !curR.chosenSubjectId) {
        if (curR.chooserSlot === d.mySlot) {
          actCard.innerHTML = `
            <h3 style="margin:0 0 10px;">📚 Giliran Kamu! Pilih Kategori untuk Ronde ${curR.roundNumber}</h3>
            <div class="grid-3">
              ${(curR.offeredSubjects || []).map(s => `
                <button type="button" class="btn btn-primary" data-pick-sub="${s.id}" data-round="${curR.roundNumber}">
                  ${esc(s.name)}
                </button>`).join('')}
            </div>`;
          actCard.querySelectorAll('[data-pick-sub]').forEach(btn => {
            btn.addEventListener('click', () => chooseCategory(d.matchId, Number(btn.dataset.round), Number(btn.dataset.pickSub)));
          });
        } else {
          actCard.innerHTML = `<p style="margin:0;text-align:center;font-weight:700;">⏳ Menunggu lawan memilih kategori untuk Ronde ${curR.roundNumber}...</p>`;
        }
      } else if (curR) {
        const myDone = d.mySlot === 1 ? curR.p1Completed : curR.p2Completed;
        if (!myDone) {
          actCard.innerHTML = `
            <div style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:12px;">
              <div>
                <h3 style="margin:0;">🔥 Ronde ${curR.roundNumber}: ${esc(curR.chosenSubjectName || 'Kategori Terpilih')}</h3>
                <small style="color:var(--text-muted);">3 Soal Pilihan Ganda • ${d.secondsPerQuestion} detik/soal${d.mode === 'tactical' ? ' • Kartu Taktis Aktif' : ''}</small>
              </div>
              <button type="button" class="btn btn-accent" id="btn-start-round">▶ Mulai Jawab Ronde ${curR.roundNumber}</button>
            </div>`;
          $('btn-start-round').onclick = () => startPlayRound(d.matchId, curR.roundNumber);
        } else {
          actCard.innerHTML = `<p style="margin:0;text-align:center;font-weight:700;">✅ Kamu sudah menyelesaikan Ronde ${curR.roundNumber}. Menunggu lawan menyelesaikan gilirannya...</p>`;
        }
      }
    } else {
      actCard.innerHTML = `
        <div style="text-align:center;">
          <h3 style="margin:0 0 6px;">${d.winnerSlot === 0 ? '🤝 Pertandingan Berakhir Seri!' : (d.winnerSlot === d.mySlot ? '🏆 Kemenangan Gemilang!' : '👏 Pertandingan Selesai!')}</h3>
          <p style="margin:0;color:var(--text-muted);">Skor Akhir: <strong>${d.p1Score}</strong> - <strong>${d.p2Score}</strong> (Benar: ${d.p1Correct} vs ${d.p2Correct})</p>
        </div>`;
    }

    // 6-round board
    const rounds = d.rounds || [];
    const renderDots = (answers, qPerRound) => {
      let html = '';
      for (let i = 0; i < qPerRound; i++) {
        const a = answers && answers[i];
        if (!a) html += '<span class="ans-dot" title="Belum dijawab">•</span>';
        else if (a.isCorrect) html += `<span class="ans-dot ok" title="+${a.pointsAwarded} poin">✓</span>`;
        else if (a.pointsAwarded > 0) html += `<span class="ans-dot shield" title="Perisai +${a.pointsAwarded}">🛡</span>`;
        else html += '<span class="ans-dot bad" title="Salah">✕</span>';
      }
      return html;
    };

    $('match-rounds-board').innerHTML = Array.from({ length: d.totalRounds }, (_, idx) => {
      const rNum = idx + 1;
      const r = rounds.find(x => x.roundNumber === rNum);
      return `
        <div class="round-row">
          <div class="dots-group">${renderDots(r?.p1Answers, d.questionsPerRound)}</div>
          <div class="round-center">
            <strong>Ronde ${rNum}</strong><br>
            <small style="color:var(--text-muted);">${esc(r?.chosenSubjectName || (r ? 'Pilih Kategori' : 'Belum dimulai'))}</small>
          </div>
          <div class="dots-group right">${renderDots(r?.p2Answers, d.questionsPerRound)}</div>
        </div>`;
    }).join('');
  }

  async function chooseCategory(matchId, roundNumber, subjectId) {
    try {
      await api(`/quiz/api/duel/${matchId}/round/choose-category`, {
        method: 'POST',
        json: { roundNumber, subjectId }
      });
      playSfx('powerup');
      await startPlayRound(matchId, roundNumber);
    } catch (err) { showToast(err.message, 'error'); }
  }

  // ==================== LIVE QUESTION PLAY & TACTICAL POWER-UPS ====================
  async function startPlayRound(matchId, roundNumber) {
    try {
      const data = await api(`/quiz/api/duel/${matchId}/round/play?round=${roundNumber}`);
      const firstUnanswered = (data.questions || []).findIndex(q => !q.alreadyAnswered);
      playState = {
        matchId: data.matchId,
        mode: data.mode,
        roundNumber: data.roundNumber,
        subjectName: data.subjectName,
        secondsPerQuestion: data.secondsPerQuestion || 20,
        myPowerups: data.myPowerups || {},
        questions: data.questions || [],
        index: firstUnanswered >= 0 ? firstUnanswered : 0,
        crowdMap: {},
        timerId: null
      };
      showView('play');
      renderCurrentQuestion();
    } catch (err) { showToast(err.message, 'error'); }
  }

  function stopPlayTimer() {
    if (playState && playState.timerId) {
      clearInterval(playState.timerId);
      playState.timerId = null;
    }
  }

  function renderCurrentQuestion() {
    stopPlayTimer();
    if (!playState || !playState.questions.length) return;
    const q = playState.questions[playState.index];
    if (!q) {
      openMatch(playState.matchId);
      return;
    }

    $('play-round-badge').textContent = `Ronde ${playState.roundNumber}`;
    $('play-subject-badge').textContent = playState.subjectName;
    $('play-q-progress').textContent = `Soal ${playState.index + 1} / ${playState.questions.length}`;
    $('play-question-text').textContent = q.questionText;

    if (q.imageUrl) {
      $('play-image').src = q.imageUrl;
      $('play-image-wrap').classList.remove('hidden');
    } else {
      $('play-image-wrap').classList.add('hidden');
    }

    // Power-up deck (khusus Mode Taktis)
    const deck = $('play-powerup-deck');
    const isTactical = playState.mode === 'tactical';
    deck.classList.toggle('hidden', !isTactical);
    if (isTactical) {
      const mapKey = {
        fifty_fifty: 'fiftyFifty',
        double_points: 'doublePoints',
        extra_time: 'extraTime',
        crowd_stats: 'crowdStats',
        shield: 'shield'
      };
      const activeList = q.activePowerups || [];
      deck.querySelectorAll('.pu-btn').forEach(btn => {
        const pu = btn.dataset.pu;
        const cnt = Number(playState.myPowerups[mapKey[pu]] || 0);
        const cntEl = $(`pu-cnt-${pu}`);
        if (cntEl) cntEl.textContent = String(cnt);
        const isActive = activeList.includes(pu);
        btn.classList.toggle('active-pu', isActive);
        btn.disabled = q.alreadyAnswered || isActive || cnt <= 0;
      });
    }

    // Render 4 options
    const elim = new Set(q.eliminatedOptions || []);
    const crowd = playState.crowdMap[q.questionId] || null;
    const labels = ['A', 'B', 'C', 'D'];
    $('play-options-grid').innerHTML = (q.options || []).map((optText, idx) => {
      const isElim = elim.has(idx);
      let extraCls = isElim ? 'eliminated' : '';
      if (q.alreadyAnswered) {
        if (q.correctOptionIndex !== undefined && idx === q.correctOptionIndex) extraCls += ' correct';
        else if (idx === q.selectedOptionIndex && !q.isCorrect) extraCls += ' wrong';
      }
      const crowdHtml = crowd && crowd[idx] !== undefined ? `<span class="crowd-pill">📊 ${crowd[idx]}% pemain</span>` : '';
      return `
        <button type="button" class="opt-btn opt-${idx % 4} ${extraCls}" data-opt-idx="${idx}" ${q.alreadyAnswered || isElim ? 'disabled' : ''}>
          <span><strong>${labels[idx] || idx + 1}.</strong> ${esc(optText)}</span>
          ${crowdHtml}
        </button>`;
    }).join('');

    $('play-options-grid').querySelectorAll('.opt-btn').forEach(btn => {
      btn.addEventListener('click', () => submitDuelAnswer(Number(btn.dataset.optIdx)));
    });

    // Feedback & Fakta Ajaib
    const fb = $('play-result-feedback');
    const ff = $('play-fun-fact');
    const nextBtn = $('btn-next-question');

    if (q.alreadyAnswered) {
      fb.classList.remove('hidden');
      fb.innerHTML = q.isCorrect
        ? `<div class="alert-banner alert-ok">✅ Benar! +${q.pointsAwarded} poin</div>`
        : `<div class="alert-banner alert-error">${q.shieldSaved ? `🛡️ Terlindungi Perisai! +${q.pointsAwarded} poin` : '❌ Jawaban kurang tepat / waktu habis.'}</div>`;
      if (q.funFact) {
        $('play-fun-fact-text').textContent = q.funFact;
        ff.classList.remove('hidden');
      } else {
        ff.classList.add('hidden');
      }
      nextBtn.classList.remove('hidden');
      nextBtn.textContent = playState.index + 1 < playState.questions.length
        ? 'Lanjut Soal Berikutnya »'
        : 'Lihat Papan Skor Ronde »';
      $('play-timer-text').textContent = 'Selesai';
      $('play-timer-bar').style.width = '0%';
      return;
    }

    fb.classList.add('hidden');
    ff.classList.add('hidden');
    nextBtn.classList.add('hidden');

    // Sinkronisasi countdown server via deadlineAt
    const deadlineMs = Date.parse(q.deadlineAt);
    const totalSec = Math.max(playState.secondsPerQuestion, Math.ceil((deadlineMs - Date.now()) / 1000));
    const tick = () => {
      const remMs = Math.max(0, deadlineMs - Date.now());
      const remSec = Math.ceil(remMs / 1000);
      $('play-timer-text').textContent = `${remSec} dtk`;
      const pct = Math.max(0, Math.min(100, (remMs / (totalSec * 1000)) * 100));
      $('play-timer-bar').style.width = `${pct.toFixed(1)}%`;
      if (remMs <= 0) {
        stopPlayTimer();
        submitDuelAnswer(-1);
      }
    };
    tick();
    playState.timerId = setInterval(tick, 250);
  }

  async function activatePowerup(puType) {
    if (!playState) return;
    const q = playState.questions[playState.index];
    if (!q || q.alreadyAnswered) return;
    try {
      const res = await api(`/quiz/api/duel/${playState.matchId}/round/powerup`, {
        method: 'POST',
        json: {
          roundNumber: playState.roundNumber,
          questionId: q.questionId,
          powerupType: puType
        }
      });
      playSfx('powerup');
      q.activePowerups = res.activePowerups || [];
      q.eliminatedOptions = res.eliminatedOptions || [];
      if (res.deadlineAt) q.deadlineAt = res.deadlineAt;
      if (res.crowdPercentages) playState.crowdMap[q.questionId] = res.crowdPercentages;
      if (res.remainingPowerups) playState.myPowerups = res.remainingPowerups;
      showToast(`✨ Kartu taktis '${puType}' aktif!`, 'info');
      renderCurrentQuestion();
    } catch (err) { showToast(err.message, 'error'); }
  }

  async function submitDuelAnswer(selectedIndex) {
    if (!playState) return;
    const q = playState.questions[playState.index];
    if (!q || q.alreadyAnswered) return;
    stopPlayTimer();
    try {
      const res = await api(`/quiz/api/duel/${playState.matchId}/round/answer`, {
        method: 'POST',
        json: {
          roundNumber: playState.roundNumber,
          questionId: q.questionId,
          selectedOptionIndex: selectedIndex
        }
      });
      q.alreadyAnswered = true;
      q.selectedOptionIndex = selectedIndex;
      q.isCorrect = res.isCorrect;
      q.shieldSaved = res.shieldSaved;
      q.correctOptionIndex = res.correctOptionIndex;
      q.pointsAwarded = res.pointsAwarded;
      q.funFact = res.funFact;
      playSfx(res.isCorrect ? 'correct' : 'wrong');
      if (res.perfectRoundBonus > 0) {
        showToast(`🌟 Bonus Ronde Sempurna +${res.perfectRoundBonus} poin!`, 'ok');
      }
      if (res.matchFinished) {
        playSfx('win');
      }
      renderCurrentQuestion();
    } catch (err) { showToast(err.message, 'error'); }
  }

  // ==================== HALL OF FAME KHUSUS DUEL OTAK ====================
  async function loadHallOfFame() {
    try {
      const seasonType = $('hof-season-type')?.value || 'monthly';
      const [board, seasons] = await Promise.all([
        api(`/quiz/api/duel/hall-of-fame?category=${encodeURIComponent(hofCategory)}&period=${encodeURIComponent(hofPeriod)}&limit=50`),
        api(`/quiz/api/duel/hall-of-fame/seasons?periodType=${encodeURIComponent(seasonType)}&limit=12`)
      ]);
      renderHallOfFame(board, seasons);
    } catch (err) { showToast(err.message, 'error'); }
  }

  function renderHallOfFame(board, seasonsData) {
    const entries = board.entries || [];
    const podium = board.podium || [];
    const crowns = { 1: '👑 #1', 2: '🥈 #2', 3: '🥉 #3' };

    $('hof-metric-col').textContent = (entries[0]?.primaryMetricLabel) || 'Skor Utama';

    $('hof-podium').innerHTML = podium.length
      ? podium.map(p => `
        <div class="podium-card rank-${p.rank}">
          <span class="pill pill-gold">${crowns[p.rank] || `#${p.rank}`}</span>
          ${window.AvatarRenderer.renderSvg(p.avatarConfig, p.rank === 1 ? 82 : 66)}
          <strong>${esc(p.fullName)}</strong>
          <span class="pill pill-indigo">${esc(p.division)}</span>
          <strong style="font-size:1.15rem;color:var(--primary);">${p.primaryMetric}</strong>
          <small style="color:var(--text-muted);">${p.wins}M - ${p.losses}K (${p.winRatePercent}%)</small>
        </div>`).join('')
      : '<p style="grid-column:1/-1;text-align:center;color:var(--text-muted);">Belum ada juara pada kategori &amp; periode ini. Jadilah yang pertama!</p>';

    $('hof-tbody').innerHTML = entries.length
      ? entries.map(e => `
        <tr class="${e.isMe ? 'is-me' : ''}">
          <td><strong>#${e.rank}</strong></td>
          <td>
            <div style="display:flex;align-items:center;gap:8px;">
              ${window.AvatarRenderer.renderSvg(e.avatarConfig, 34)}
              <span>${esc(e.fullName)} ${e.isMe ? '<span class="pill pill-indigo">Kamu</span>' : ''}</span>
            </div>
          </td>
          <td><span class="pill pill-gold">${esc(e.division)}</span></td>
          <td><strong>${e.primaryMetric}</strong></td>
          <td>${e.wins}-${e.losses}-${e.draws}</td>
          <td>${e.winRatePercent}%</td>
          <td>🔥 ${e.bestStreak}</td>
        </tr>`).join('')
      : '<tr><td colspan="7" style="text-align:center;color:var(--text-muted);">Belum ada data peringkat.</td></tr>';

    // My Standing Sticky Card
    const ms = board.myStanding;
    const bar = $('hof-my-standing');
    if (ms) {
      bar.classList.remove('hidden');
      bar.innerHTML = ms.ranked
        ? `<div>
             <strong>Posisi Kamu: #${ms.rank}</strong> dari ${ms.totalRanked} pemain
             ${ms.isTop3 ? '<span class="pill pill-gold" style="margin-left:6px;">🏆 TOP 3 PODIUM</span>' : (ms.isTop10 ? '<span class="pill pill-emerald" style="margin-left:6px;">⭐ TOP 10</span>' : '')}
           </div>
           <div>
             ${ms.rank > 1 && ms.nextRankPlayerName
               ? `Selisih <strong>+${ms.gapToNextRank}</strong> ${esc(ms.primaryMetricLabel)} ke #${ms.rank - 1} (${esc(ms.nextRankPlayerName)})`
               : '👑 Kamu berada di puncak peringkat kategori ini!'}
           </div>`
        : '<div><strong>Kamu belum masuk peringkat kategori ini.</strong> Mainkan 1 pertandingan duel untuk masuk Hall of Fame!</div>';
    }

    // Arsip Legenda Musiman
    const seasons = seasonsData?.seasons || [];
    $('hof-seasons-list').innerHTML = seasons.length
      ? seasons.map(s => {
        const eloTop = (s.categories?.elo || []).map(x => `#${x.rankPos} ${esc(x.playerName)} (${x.metricValue})`).join(' • ');
        const clsTop = (s.categories?.classic || []).map(x => `#${x.rankPos} ${esc(x.playerName)} (${x.wins}M)`).join(' • ');
        const tacTop = (s.categories?.tactical || []).map(x => `#${x.rankPos} ${esc(x.playerName)} (${x.wins}M)`).join(' • ');
        return `
          <div class="match-row">
            <div>
              <strong>🏅 Musim ${esc(s.seasonKey)} (${s.periodType === 'weekly' ? 'Mingguan' : 'Bulanan'})</strong>
              <div style="font-size:0.84rem;color:var(--text-muted);margin-top:4px;">
                <div>🏆 Grandmaster Elo: ${eloTop || '-'}</div>
                <div>🛡️ Raja Klasik: ${clsTop || '-'} • 🎯 Raja Taktis: ${tacTop || '-'}</div>
              </div>
            </div>
          </div>`;
      }).join('')
      : '<p style="color:var(--text-muted);margin:0;">Belum ada arsip legenda musiman tercatat.</p>';
  }

  // ==================== TEMAN & ACHIEVEMENTS ====================
  async function loadFriendsView(silent = false) {
    try {
      const [fr, ach] = await Promise.all([
        api('/quiz/api/social/friends'),
        api('/quiz/api/duel/achievements')
      ]);
      renderFriends(fr);
      renderAchievements(ach.achievements || []);
    } catch (err) {
      if (!silent) showToast(err.message, 'error');
    }
  }

  function renderFriends(data) {
    const incoming = data.incomingRequests || [];
    const outgoing = data.outgoingRequests || [];
    const reqHtml = [
      ...incoming.map(r => `
        <div class="match-row">
          <div class="match-row-left">
            ${window.AvatarRenderer.renderSvg(r.avatarConfig, 40)}
            <div><strong>${esc(r.fullName)}</strong><br><small>Masuk • Elo ${r.duelRating}</small></div>
          </div>
          <div style="display:flex;gap:6px;">
            <button type="button" class="btn btn-emerald btn-sm" data-fr-act="accept" data-fid="${r.friendshipId}">Terima</button>
            <button type="button" class="btn btn-danger btn-sm" data-fr-act="decline" data-fid="${r.friendshipId}">Tolak</button>
          </div>
        </div>`),
      ...outgoing.map(r => `
        <div class="match-row">
          <div class="match-row-left">
            ${window.AvatarRenderer.renderSvg(r.avatarConfig, 40)}
            <div><strong>${esc(r.fullName)}</strong><br><small>Menunggu persetujuan...</small></div>
          </div>
          <button type="button" class="btn btn-outline btn-sm" data-fr-act="remove" data-fid="${r.friendshipId}">Batalkan</button>
        </div>`)
    ].join('');
    $('friend-requests-list').innerHTML = reqHtml || '<p style="color:var(--text-muted);margin:0;">Tidak ada permintaan pertemanan tertunda.</p>';

    const friends = data.friends || [];
    $('friends-list').innerHTML = friends.length
      ? friends.map(f => `
        <div class="match-row">
          <div class="match-row-left">
            ${window.AvatarRenderer.renderSvg(f.avatarConfig, 48)}
            <div>
              <strong><span class="online-dot ${f.isOnline ? 'on' : ''}"></span>${esc(f.fullName)}</strong>
              <div style="font-size:0.82rem;color:var(--text-muted);">
                ${esc(f.duelDivision)} (Elo ${f.duelRating}) • H2H Kamu: <strong>${f.headToHead.myWins}M - ${f.headToHead.friendWins}K - ${f.headToHead.draws}S</strong>
              </div>
            </div>
          </div>
          <div style="display:flex;gap:6px;flex-wrap:wrap;">
            <button type="button" class="btn btn-primary btn-sm" data-duel-friend="${f.userId}" data-mode="classic">🛡️ Klasik</button>
            <button type="button" class="btn btn-accent btn-sm" data-duel-friend="${f.userId}" data-mode="tactical">🎯 Taktis</button>
            <button type="button" class="btn btn-outline btn-sm" data-fr-act="remove" data-fid="${f.friendshipId}">Hapus</button>
          </div>
        </div>`).join('')
      : '<p style="color:var(--text-muted);margin:0;">Belum ada teman. Cari nama atau kode teman untuk mulai berteman!</p>';
  }

  function renderAchievements(list) {
    $('achievements-grid').innerHTML = list.map(a => `
      <div class="ach-card ${a.unlocked ? 'unlocked' : 'locked'}">
        <div class="ach-icon">${esc(a.icon)}</div>
        <div>
          <strong>${esc(a.title)} ${a.unlocked ? '✅' : '🔒'}</strong>
          <div style="font-size:0.8rem;color:var(--text-muted);margin-top:2px;">${esc(a.description)}</div>
        </div>
      </div>`).join('');
  }

  async function searchFriends() {
    const q = ($('friend-search-input').value || '').trim();
    if (q.length < 2) {
      showToast('Ketik minimal 2 karakter untuk mencari pemain.', 'error');
      return;
    }
    try {
      const res = await api(`/quiz/api/social/users/search?q=${encodeURIComponent(q)}`);
      const users = res.users || [];
      $('friend-search-results').innerHTML = users.length
        ? users.map(u => `
          <div class="match-row">
            <div class="match-row-left">
              ${window.AvatarRenderer.renderSvg(u.avatarConfig, 40)}
              <div><strong>${esc(u.fullName)}</strong><br><small>${esc(u.friendCode)} • Elo ${u.duelRating}</small></div>
            </div>
            ${u.relation === 'none'
              ? `<button type="button" class="btn btn-primary btn-sm" data-add-friend="${u.id}">+ Tambah</button>`
              : `<span class="pill pill-slate">${esc(u.relation)}</span>`}
          </div>`).join('')
        : '<p style="color:var(--text-muted);margin:0;">Tidak ditemukan pemain UMUM yang cocok.</p>';
    } catch (err) { showToast(err.message, 'error'); }
  }

  // ==================== AVATAR BUILDER (<DIALOG>) ====================
  async function openAvatarModal() {
    try {
      avatarCatalog = await api('/quiz/api/social/avatar/catalog');
      avatarDraft = Object.assign({}, avatarCatalog.currentConfig);
      avatarDraftId = avatarCatalog.currentAvatarId || 'custom';
      renderAvatarBuilder();
      const dlg = $('duel-avatar-modal');
      if (dlg && !dlg.open) dlg.showModal();
    } catch (err) { showToast(err.message, 'error'); }
  }

  function renderAvatarBuilder() {
    if (!avatarCatalog || !avatarDraft) return;
    $('avatar-live-preview').innerHTML = window.AvatarRenderer.renderSvg(avatarDraft, 128);

    const wrap = $('avatar-layer-options');
    const L = avatarCatalog.layers;

    const renderGroup = (title, items, field, isColor = false, checkUnlock = false) => `
      <div style="margin-bottom:14px;">
        <div style="font-weight:800;font-size:0.86rem;margin-bottom:6px;color:var(--text-muted);">${title}</div>
        <div class="swatch-grid">
          ${items.map(it => {
            const locked = checkUnlock && !it.unlocked;
            const sel = String(avatarDraft[field]).toLowerCase() === String(it.id).toLowerCase();
            return `
              <button type="button" class="swatch-btn ${sel ? 'selected' : ''} ${locked ? 'locked' : ''}"
                data-av-field="${field}" data-av-val="${esc(it.id)}" data-locked="${locked ? '1' : '0'}"
                title="${esc(locked ? (it.unlockRule || 'Terkunci') : it.label)}">
                ${isColor ? `<span class="color-chip" style="background:${esc(it.value)};"></span>` : ''}
                <span>${locked ? '🔒 ' : ''}${esc(it.label)}</span>
              </button>`;
          }).join('')}
        </div>
      </div>`;

    if (avatarActiveTab === 'presets') {
      wrap.innerHTML = `<div class="swatch-grid">
        ${(avatarCatalog.presets || []).map(p => `
          <button type="button" class="swatch-btn ${avatarDraftId === p.id ? 'selected' : ''}" data-av-preset="${esc(p.id)}" style="flex-direction:column;text-align:center;align-items:center;">
            ${window.AvatarRenderer.renderSvg(p.config, 56)}
            <span>${esc(p.name)}</span>
          </button>`).join('')}
      </div>`;
    } else if (avatarActiveTab === 'skin') {
      wrap.innerHTML = renderGroup('Warna Kulit', L.skins, 'skin', true);
    } else if (avatarActiveTab === 'hair') {
      wrap.innerHTML = renderGroup('Gaya Rambut / Hijab / Topi', L.hairs, 'hair', false)
        + renderGroup('Warna Rambut / Hijab', L.hairColors, 'hairColor', true);
    } else if (avatarActiveTab === 'face') {
      wrap.innerHTML = renderGroup('Ekspresi Mata', L.eyes, 'eyes', false)
        + renderGroup('Ekspresi Mulut', L.mouths, 'mouth', false);
    } else if (avatarActiveTab === 'accessory') {
      wrap.innerHTML = renderGroup('Aksesoris (Beberapa terbuka lewat prestasi!)', L.accessories, 'accessory', false, true);
    } else {
      wrap.innerHTML = renderGroup('Pakaian', L.outfits, 'outfit', true)
        + renderGroup('Warna Latar', L.bgColors, 'bgColor', true)
        + renderGroup('Bingkai Divisi (Terbuka sesuai Elo / Pro Tier)', L.frames, 'frame', true, true);
    }
  }

  function randomizeAvatar() {
    if (!avatarCatalog) return;
    const L = avatarCatalog.layers;
    const pick = (arr) => arr[Math.floor(Math.random() * arr.length)];
    const openAcc = L.accessories.filter(x => x.unlocked);
    const openFrm = L.frames.filter(x => x.unlocked);
    avatarDraftId = 'custom';
    avatarDraft = {
      skin: pick(L.skins).id,
      hair: pick(L.hairs).id,
      hairColor: pick(L.hairColors).id,
      eyes: pick(L.eyes).id,
      mouth: pick(L.mouths).id,
      accessory: pick(openAcc).id,
      outfit: pick(L.outfits).id,
      bgColor: pick(L.bgColors).id,
      frame: pick(openFrm).id
    };
    playSfx('emote');
    renderAvatarBuilder();
  }

  async function saveAvatar() {
    try {
      await api('/quiz/api/social/avatar', {
        method: 'PUT',
        json: { presetId: avatarDraftId, config: avatarDraft }
      });
      $('duel-avatar-modal').close();
      playSfx('correct');
      showToast('🎨 Avatar berhasil disimpan & diperbarui di seluruh Arena Duel!');
      loadLobby(true);
      if (!$('duel-hof-view').classList.contains('hidden')) loadHallOfFame();
      if (!$('duel-friends-view').classList.contains('hidden')) loadFriendsView(true);
    } catch (err) { showToast(err.message, 'error'); }
  }

  // ==================== CHALLENGE ACTIONS ====================
  async function startChallenge(payload) {
    try {
      const res = await api('/quiz/api/duel/challenge', { method: 'POST', json: payload });
      playSfx('powerup');
      showToast(res.message || 'Tantangan diproses!');
      if (res.matched && res.matchId) {
        await openMatch(res.matchId);
      } else {
        await loadLobby(true);
      }
    } catch (err) { showToast(err.message, 'error'); }
  }

  async function acceptMatch(id) {
    try {
      await api(`/quiz/api/duel/${id}/accept`, { method: 'POST' });
      playSfx('correct');
      await openMatch(id);
    } catch (err) { showToast(err.message, 'error'); }
  }

  async function declineMatch(id) {
    try {
      await api(`/quiz/api/duel/${id}/decline`, { method: 'POST' });
      showToast('Undangan duel ditolak.', 'info');
      showView('lobby');
      loadLobby(true);
    } catch (err) { showToast(err.message, 'error'); }
  }

  // ==================== DIALOG LIGHT-DISMISS FALLBACK (MWG) ====================
  function installDialogLightDismissFallback() {
    if ('closedBy' in HTMLDialogElement.prototype) return;
    const outside = (e, dialog) => {
      const r = dialog.getBoundingClientRect();
      return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    };
    document.querySelectorAll('dialog[closedby="any"]').forEach(dialog => {
      let pressedOutside = false;
      dialog.addEventListener('pointerdown', (e) => { pressedOutside = outside(e, dialog); });
      dialog.addEventListener('pointerup', (e) => { if (pressedOutside && outside(e, dialog)) dialog.close(); });
    });
  }

  // ==================== WIRE EVENTS & BOOTSTRAP ====================
  function bindEvents() {
    // Auth tab switching
    document.querySelectorAll('[data-auth-tab]').forEach(tab => {
      tab.addEventListener('click', () => {
        const isLogin = tab.dataset.authTab === 'login';
        $('tab-auth-login').setAttribute('aria-selected', String(isLogin));
        $('tab-auth-reg').setAttribute('aria-selected', String(!isLogin));
        $('form-duel-login').classList.toggle('hidden', !isLogin);
        $('form-duel-register').classList.toggle('hidden', isLogin);
      });
    });

    $('btn-auth-switch-account').addEventListener('click', () => {
      clearSession();
      $('auth-student-notice').classList.add('hidden');
    });

    $('form-duel-login').addEventListener('submit', async (e) => {
      e.preventDefault();
      $('auth-error').classList.add('hidden');
      try {
        const res = await api('/quiz/api/auth/login', {
          method: 'POST',
          json: { identifier: $('dl-identifier').value.trim(), password: $('dl-password').value }
        });
        setSession(res.token, res.user);
        await enterDuelApp();
      } catch (err) {
        $('auth-error').textContent = err.message;
        $('auth-error').classList.remove('hidden');
      }
    });

    $('form-duel-register').addEventListener('submit', async (e) => {
      e.preventDefault();
      $('auth-error').classList.add('hidden');
      try {
        const res = await api('/quiz/api/auth/register', {
          method: 'POST',
          json: {
            fullName: $('dr-name').value.trim(),
            phone: $('dr-phone').value.trim(),
            email: $('dr-email').value.trim(),
            password: $('dr-password').value,
            confirmPassword: $('dr-confirm').value,
            educationLevel: 'UMUM'
          }
        });
        setSession(res.token, res.user);
        await enterDuelApp();
      } catch (err) {
        $('auth-error').textContent = err.message;
        $('auth-error').classList.remove('hidden');
      }
    });

    // Top bar & primary nav
    $('btn-sfx-toggle').addEventListener('click', () => {
      sfxEnabled = !sfxEnabled;
      localStorage.setItem(SFX_KEY, sfxEnabled ? 'on' : 'off');
      updateSfxButton();
      if (sfxEnabled) playSfx('emote');
    });
    $('btn-open-avatar-top').addEventListener('click', openAvatarModal);
    $('btn-hero-avatar').addEventListener('click', openAvatarModal);
    $('btn-duel-logout').addEventListener('click', handleUnauthorized);

    $('btn-copy-code-hero').addEventListener('click', async () => {
      const code = currentUser?.friendCode || '';
      if (!code) return;
      try { await navigator.clipboard.writeText(code); showToast(`Kode teman ${code} disalin!`); }
      catch { showToast(`Kode teman kamu: ${code}`, 'info'); }
    });

    document.querySelectorAll('.primary-nav .nav-pill').forEach(btn => {
      btn.addEventListener('click', () => {
        const v = btn.dataset.view;
        activeMatchId = null;
        showView(v);
        if (v === 'lobby') loadLobby();
        else if (v === 'hof') loadHallOfFame();
        else if (v === 'friends') loadFriendsView();
      });
    });

    // Lobby actions
    $('btn-refresh-lobby').addEventListener('click', () => loadLobby());
    $('btn-quick-match').addEventListener('click', () => startChallenge({ opponentType: 'random', mode: $('challenge-mode-select').value }));
    $('btn-play-bot').addEventListener('click', () => startChallenge({ opponentType: 'bot', mode: $('challenge-mode-select').value }));
    $('btn-challenge-code').addEventListener('click', () => {
      const code = ($('quick-friend-code').value || '').trim();
      if (!code) { showToast('Masukkan kode teman (misal QP-XXXXXX).', 'error'); return; }
      startChallenge({ opponentType: 'friend', friendCode: code, mode: $('challenge-mode-select').value });
    });
    $('btn-leave-queue').addEventListener('click', async () => {
      try {
        await api('/quiz/api/duel/matchmaking', { method: 'DELETE' });
        showToast('Keluar dari antrean matchmaking.', 'info');
        loadLobby(true);
      } catch (err) { showToast(err.message, 'error'); }
    });

    $('duel-lobby-view').addEventListener('click', (e) => {
      const btn = e.target.closest('button[data-act]');
      if (!btn) return;
      const id = Number(btn.dataset.id);
      if (btn.dataset.act === 'accept') acceptMatch(id);
      else if (btn.dataset.act === 'decline') declineMatch(id);
      else if (btn.dataset.act === 'open-match') openMatch(id);
    });

    // Match view actions
    $('btn-back-lobby').addEventListener('click', () => {
      if (hub && activeMatchId) hub.invoke('LeaveMatch', activeMatchId).catch(() => {});
      activeMatchId = null;
      showView('lobby');
      loadLobby(true);
    });
    $('btn-match-refresh').addEventListener('click', () => { if (activeMatchId) openMatch(activeMatchId); });
    $('btn-match-forfeit').addEventListener('click', async () => {
      if (!activeMatchId || !confirm('Yakin ingin menyerah pada duel ini?')) return;
      try {
        await api(`/quiz/api/duel/${activeMatchId}/forfeit`, { method: 'POST' });
        showToast('Kamu memilih menyerah. Pertandingan selesai.', 'info');
        await openMatch(activeMatchId);
      } catch (err) { showToast(err.message, 'error'); }
    });
    $('btn-match-rematch').addEventListener('click', async () => {
      if (!activeMatchId) return;
      try {
        const res = await api(`/quiz/api/duel/${activeMatchId}/rematch`, { method: 'POST' });
        showToast(res.message || 'Tantangan Rematch dikirim!');
        if (res.matchId) await openMatch(res.matchId);
      } catch (err) { showToast(err.message, 'error'); }
    });

    document.querySelectorAll('.emote-btn').forEach(btn => {
      btn.addEventListener('click', async () => {
        if (!activeMatchId || !hub || hub.state !== 'connected') {
          showToast('Emote membutuhkan koneksi Live Real-Time.', 'info');
          return;
        }
        try {
          await hub.invoke('SendQuickEmote', activeMatchId, btn.dataset.emote);
        } catch (err) { showToast(err.message, 'error'); }
      });
    });

    // Play view actions
    $('play-powerup-deck').addEventListener('click', (e) => {
      const btn = e.target.closest('.pu-btn');
      if (btn && !btn.disabled) activatePowerup(btn.dataset.pu);
    });
    $('btn-next-question').addEventListener('click', () => {
      if (!playState) return;
      if (playState.index + 1 < playState.questions.length) {
        playState.index++;
        renderCurrentQuestion();
      } else {
        openMatch(playState.matchId);
      }
    });

    // Hall of Fame tabs & period filters
    document.querySelectorAll('[data-hof-cat]').forEach(tab => {
      tab.addEventListener('click', () => {
        hofCategory = tab.dataset.hofCat;
        document.querySelectorAll('[data-hof-cat]').forEach(t => t.setAttribute('aria-selected', String(t === tab)));
        tab.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        loadHallOfFame();
      });
    });
    document.querySelectorAll('.hof-period-btn').forEach(btn => {
      btn.addEventListener('click', () => {
        hofPeriod = btn.dataset.period;
        document.querySelectorAll('.hof-period-btn').forEach(b => {
          b.className = `btn ${b === btn ? 'btn-primary' : 'btn-outline'} btn-sm hof-period-btn`;
        });
        loadHallOfFame();
      });
    });
    $('hof-season-type').addEventListener('change', loadHallOfFame);

    // Friends view actions
    $('btn-friend-search').addEventListener('click', searchFriends);
    $('friend-search-input').addEventListener('keydown', (e) => { if (e.key === 'Enter') searchFriends(); });
    $('btn-friends-refresh').addEventListener('click', () => loadFriendsView());

    $('duel-friends-view').addEventListener('click', async (e) => {
      const addBtn = e.target.closest('[data-add-friend]');
      if (addBtn) {
        try {
          await api('/quiz/api/social/friends/request', { method: 'POST', json: { targetUserId: Number(addBtn.dataset.addFriend) } });
          showToast('Permintaan pertemanan terkirim!');
          searchFriends();
          loadFriendsView(true);
        } catch (err) { showToast(err.message, 'error'); }
        return;
      }
      const frBtn = e.target.closest('[data-fr-act]');
      if (frBtn) {
        const fid = Number(frBtn.dataset.fid);
        const act = frBtn.dataset.frAct;
        try {
          if (act === 'accept') await api(`/quiz/api/social/friends/${fid}/accept`, { method: 'POST' });
          else if (act === 'decline') await api(`/quiz/api/social/friends/${fid}/decline`, { method: 'POST' });
          else if (act === 'remove') await api(`/quiz/api/social/friends/${fid}`, { method: 'DELETE' });
          showToast('Daftar teman diperbarui.');
          loadFriendsView(true);
        } catch (err) { showToast(err.message, 'error'); }
        return;
      }
      const chalBtn = e.target.closest('[data-duel-friend]');
      if (chalBtn) {
        startChallenge({
          opponentType: 'friend',
          targetUserId: Number(chalBtn.dataset.duelFriend),
          mode: chalBtn.dataset.mode || 'classic'
        });
      }
    });

    // Avatar Builder modal events
    document.querySelectorAll('[data-av-tab]').forEach(tab => {
      tab.addEventListener('click', () => {
        avatarActiveTab = tab.dataset.avTab;
        document.querySelectorAll('[data-av-tab]').forEach(t => t.setAttribute('aria-selected', String(t === tab)));
        tab.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        renderAvatarBuilder();
      });
    });

    $('avatar-layer-options').addEventListener('click', (e) => {
      const presetBtn = e.target.closest('[data-av-preset]');
      if (presetBtn && avatarCatalog) {
        const found = (avatarCatalog.presets || []).find(p => p.id === presetBtn.dataset.avPreset);
        if (found) {
          avatarDraftId = found.id;
          avatarDraft = Object.assign({}, found.config);
          if (!avatarCatalog.unlockedFrames.includes(avatarDraft.frame)) avatarDraft.frame = 'bronze';
          playSfx('emote');
          renderAvatarBuilder();
        }
        return;
      }
      const swBtn = e.target.closest('[data-av-field]');
      if (swBtn && avatarDraft) {
        if (swBtn.dataset.locked === '1') {
          showToast(`🔒 ${swBtn.title}`, 'info');
          return;
        }
        avatarDraftId = 'custom';
        avatarDraft[swBtn.dataset.avField] = swBtn.dataset.avVal;
        renderAvatarBuilder();
      }
    });

    $('btn-avatar-random').addEventListener('click', randomizeAvatar);
    $('btn-save-avatar').addEventListener('click', saveAvatar);
    $('btn-cancel-avatar').addEventListener('click', () => $('duel-avatar-modal').close());
    $('btn-close-avatar-x').addEventListener('click', () => $('duel-avatar-modal').close());
  }

  async function enterDuelApp() {
    try {
      const data = await api('/quiz/api/duel/lobby');
      lobbyData = data;
      currentUser = data.me;
      $('duel-auth-view').classList.add('hidden');
      $('duel-app-shell').classList.remove('hidden');
      showView('lobby');
      renderLobby(data);
      connectRealtime();
    } catch (err) {
      if (err.code === 'DUEL_NOT_ALLOWED') {
        showAuthScreen(true);
      } else {
        showAuthScreen(false);
        if (err.message) {
          $('auth-error').textContent = err.message;
          $('auth-error').classList.remove('hidden');
        }
      }
    }
  }

  async function boot() {
    updateSfxButton();
    installDialogLightDismissFallback();
    bindEvents();

    try {
      const cfg = await fetch('/quiz/api/config/public').then(r => r.json());
      if (cfg && cfg.appName) {
        document.title = `Duel Otak — ${cfg.appName}`;
        $('auth-app-title').textContent = `Arena Duel Otak — ${cfg.appName}`;
        $('header-brand').textContent = `⚔️ Duel Otak • ${cfg.appName}`;
      }
    } catch { /* ignore */ }

    if (getToken()) {
      await enterDuelApp();
    } else {
      showAuthScreen(false);
    }
  }

  boot();
})();
