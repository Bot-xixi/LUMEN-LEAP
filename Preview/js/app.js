/* 鲸跃光轨 — browser playable preview / QA harness.
   Shares the original art, WAV soundtrack and chart JSON with the Unity project. */
(function () {
  'use strict';
  const $ = (s, r) => (r || document).querySelector(s);
  const $$ = (s, r) => Array.from((r || document).querySelectorAll(s));
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  const esc = (s) => String(s === undefined || s === null ? '' : s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const fmtNum = (n) => Number(n || 0).toLocaleString('en-US');
  const fmtTime = (sec) => { sec = Math.max(0, sec || 0); const s = Math.floor(sec); return String(Math.floor(s / 60)).padStart(2, '0') + ':' + String(s % 60).padStart(2, '0'); };
  const pct = (v) => (v * 100).toFixed(1) + '%';
  const ART = '../Assets/Resources/Art/';
  const AUDIO = '../Assets/Resources/Audio/';
  const BUILTIN = window.LUMEN_BUILTIN_CHARTS || [];
  const BUILTIN_IDS = ['neon-warmup', 'lumen-leap', 'overclock-nebula'];
  // v2 judgment windows (seconds). Adjacent-lane ("near third") windows are derived in judgeWindowsAt().
  const BAD = 0.180, GOOD = 0.160, GREAT = 0.100, PERFECT = 0.060;
  const TIERS = ['perfect', 'great', 'good', 'bad'];
  const TIER_WEIGHT = { perfect: 1, great: 0.8, good: 0.65, bad: 0, miss: 0 };
  const FULL_SCORE = 1000000, COMBO_SCORE_MAX = 50000, ACC_SCORE_MAX = 950000;
  const CENTER_LANE = 5, MAX_LANES = 11, LANE_DEFAULT_LEFT = 3, LANE_DEFAULT_RIGHT = 7;
  const LANE_W = 2.0, ROW_DEPTH = 2.0, JUMP_HEIGHT = 2.7, BASE_MOVE = 10.0;
  const COL = { cyan: '#3EDCFF', blue: '#4D6BFE', red: '#FF4C70', gold: '#FFD35C', violet: '#9B7BFF', orange: '#FF9C4D', pink: '#FF82CC', hotpink: '#FF5BAE', green: '#58E6B2', text: '#F4F7FF', muted: '#91A4D6', dim: '#56648F' };
  const DIFFS = [['轻松', 'easy', '#3EDCFF'], ['标准', 'normal', '#6F7DFF'], ['困难', 'hard', '#FF5B8D'], ['自定义', 'custom', '#FFD35C']];

  // ---------------------------------------------------------------------
  // infrastructure
  // ---------------------------------------------------------------------
  const uiRoot = document.getElementById('ui');
  uiRoot.innerHTML = '<div id="screen"></div><div id="overlay"></div><div id="toast" class="toast"></div>';
  const screenEl = $('#screen'), overlayEl = $('#overlay'), toastEl = $('#toast');
  const stage = document.getElementById('stage');
  const worldCanvas = document.getElementById('world');
  const wctx = worldCanvas.getContext('2d');
  let toastTimer = 0;

  function fitStage() {
    const sw = window.innerWidth, sh = window.innerHeight;
    const k = Math.min(sw / 1920, sh / 1080);
    stage.style.transform = 'translate(' + ((sw - 1920 * k) / 2) + 'px,' + ((sh - 1080 * k) / 2) + 'px) scale(' + k + ')';
  }
  window.addEventListener('resize', fitStage);
  fitStage();

  function showToast(text) {
    toastEl.textContent = text;
    toastEl.classList.add('show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => toastEl.classList.remove('show'), 2300);
  }

  function loadStore(key, fallback) {
    try { const v = localStorage.getItem(key); return v ? JSON.parse(v) : fallback; } catch (e) { return fallback; }
  }
  function saveStore(key, value) {
    try { localStorage.setItem(key, JSON.stringify(value)); } catch (e) { /* file:// private mode etc. */ }
  }
  function deepCopy(o) { return JSON.parse(JSON.stringify(o)); }

  const DEFAULT_SETTINGS = { sensitivity: 1.2, runSpeed: 1.0, master: 0.88, music: 0.84, sfx: 0.86, offsetMs: 0,
    keyLeft1: 'KeyA', keyLeft2: 'ArrowLeft', keyRight1: 'KeyD', keyRight2: 'ArrowRight',
    controlMode: 0, slashBlue: 'KeyQ', slashRed: 'KeyE' };
  const leftExtraOf = (c) => clamp(Math.floor(Number(c && c.leftExtra) || 0), 0, 3);
  const rightExtraOf = (c) => clamp(Math.floor(Number(c && c.rightExtra) || 0), 0, 3);
  const laneMinOf = (c) => LANE_DEFAULT_LEFT - leftExtraOf(c);
  const laneMaxOf = (c) => LANE_DEFAULT_RIGHT + rightExtraOf(c);
  const laneCountOf = (c) => laneMaxOf(c) - laneMinOf(c) + 1;
  function activeMaskOf(c) { let m = 0; for (let l = laneMinOf(c); l <= laneMaxOf(c); l++) m |= (1 << l); return m; }
  const defaultFx = () => 'SSSSSSSSSSS';
  function defaultRowFor(c) { return { mask: activeMaskOf(c), fx: defaultFx() }; }
  // Legacy 4-lane charts are upgraded to the 11-column internal format (default 5 active lanes).
  // old lanes 0..3 -> new lanes 3..6, new lane 7 is filled solid; notes/pads shift by +3.
  function upgradeChart(c) {
    if (c.format === 2) return;
    c.leftExtra = 0; c.rightExtra = 0; c.holds = c.holds || [];
    for (const row of c.rows || []) {
      const om = typeof row.mask === 'number' ? row.mask : 15;
      const of = String(row.fx || 'SSSS').padEnd(4, 'S');
      const nf = defaultFx().split(''); let nm = 0;
      for (let l = 0; l < 4; l++) if (om & (1 << l)) { nm |= (1 << (l + 3)); nf[l + 3] = of[l]; }
      nm |= (1 << 7); // new fifth default column: solid safe tile
      row.mask = nm; row.fx = nf.join('');
    }
    for (const n of c.notes || []) n.lane = (n.lane | 0) + 3;
    for (const p of c.pads || []) p.lane = (p.lane | 0) + 3;
    // Tutorial holds in the opening rest (first pitched notes start at beat 8 in all built-ins).
    c.holds = (c.holds || []).concat([
      { beat: 1.0, lane: CENTER_LANE, color: 0, lengthBeats: 2.0, height: 1.32 },
      { beat: 4.0, lane: CENTER_LANE, color: 1, lengthBeats: 2.0, height: 1.32 }
    ]);
    c.format = 2;
  }
  function normalizeChart(c) {
    if (!c) return null;
    c.rows = c.rows || []; c.notes = c.notes || []; c.pads = c.pads || []; c.holds = c.holds || [];
    c.rowStepBeats = c.rowStepBeats || 0.5; c.jumpAirBeats = c.jumpAirBeats || 2.0;
    c.bpm = c.bpm || 120; c.sourceBpm = c.sourceBpm || c.bpm; c.lengthBeats = c.lengthBeats || 32;
    c.colorHex = c.colorHex || '#3EDCFF'; c.stars = c.stars || 3; c.seed = c.seed || 1;
    c.artist = c.artist || 'Lumen Leap Studio'; c.subtitle = c.subtitle || 'UNTITLED TRACK';
    c.difficulty = c.difficulty || '自定义'; c.difficultyKey = c.difficultyKey || 'custom';
    if (c.format !== 2) upgradeChart(c);
    c.leftExtra = leftExtraOf(c); c.rightExtra = rightExtraOf(c);
    ensureRows(c);
    return c;
  }
  function ensureRows(c) {
    const need = Math.ceil(c.lengthBeats / c.rowStepBeats) + 12;
    while (c.rows.length < need) c.rows.push(defaultRowFor(c));
    const am = activeMaskOf(c);
    for (const row of c.rows) { if (typeof row.mask !== 'number') row.mask = am; let fx = row.fx || defaultFx(); while (fx.length < 11) fx += 'S'; row.fx = fx.slice(0, 11); }
  }
  const zOfBeat = (c, beat) => beat * ROW_DEPTH / c.rowStepBeats;
  const rowOfBeat = (c, beat) => Math.floor(beat / c.rowStepBeats + 0.0001);
  const beatOfRow = (c, row) => row * c.rowStepBeats;
  const fxAt = (c, row) => (c.rows[row] && c.rows[row].fx ? c.rows[row].fx : defaultFx()).padEnd(11, 'S');
  const maskAt = (c, row) => (c.rows[row] ? c.rows[row].mask : activeMaskOf(c));
  const hasTile = (c, row, lane) => lane >= laneMinOf(c) && lane <= laneMaxOf(c) && !!(maskAt(c, row) & (1 << lane));
  function padAt(c, row, lane) {
    const b = beatOfRow(c, row);
    return (c.pads || []).some((p) => p.lane === lane && Math.abs(p.beat - b) < 0.001);
  }
  function isAirBeat(c, beat) {
    for (const p of c.pads || []) {
      const start = p.beat + c.rowStepBeats * 0.5, end = start + c.jumpAirBeats;
      if (beat > start - 0.0001 && beat < end - 0.0001) return true;
    }
    return false;
  }
  const noteHeightForBeat = (c, beat) => isAirBeat(c, beat) ? 2.45 : 1.32;
  function sanitizeId(id) { return String(id || 'chart').replace(/[^a-zA-Z0-9_\-]/g, '_'); }

  const app = {
    state: 'boot', charts: [], selectedId: 'lumen-leap', custom: {}, settings: Object.assign({}, DEFAULT_SETTINGS, loadStore('ll_preview_settings', {})),
    songPage: 0, overlayReturn: 'menu', game: null, lastConfig: null, editor: null, audioCtx: null, previewAudio: null, previewName: '', devNoAudio: false,
    result: null, selectedTool: 0, lastFrameTime: 0, stageTime: 0, menuTime: 0, audioUnlocked: false, testStartBeat: 0, appWindow: false,
    keyRebindSlot: -1
  };
  app.selectedId = loadStore('ll_preview_selected', 'lumen-leap');
  app.custom = loadStore('ll_preview_custom', {}) || {};
  window.__preview = { app };

  function rebuildChartList() {
    const map = {}, order = [];
    const byId = {}; for (const c of BUILTIN) byId[c.id] = c;
    for (const id of BUILTIN_IDS) {
      const c = byId[id]; if (!c) continue;
      const copy = normalizeChart(deepCopy(c)); copy._builtin = true; map[copy.id] = copy; order.push(copy.id);
    }
    for (const c0 of BUILTIN) { if (!map[c0.id]) { const copy = normalizeChart(deepCopy(c0)); copy._builtin = true; map[copy.id] = copy; order.push(copy.id); } }
    for (const id of Object.keys(app.custom)) {
      const c = normalizeChart(deepCopy(app.custom[id])); if (!c) continue; c._builtin = false; c.isBuiltinCustom = BUILTIN_IDS.includes(c.id);
      if (!map[id]) order.push(id);
      map[id] = c;
    }
    app.charts = order.map((id) => map[id]).filter(Boolean);
    if (!app.charts.some((c) => c.id === app.selectedId)) app.selectedId = 'lumen-leap';
  }
  const selectedChart = () => app.charts.find((c) => c.id === app.selectedId) || app.charts[0];
  function saveCustomChart(c) {
    ensureRows(c);
    c.noteCount = c.notes.length + (c.holds || []).length; c.padCount = c.pads.length;
    c._builtin = false;
    app.custom[c.id] = deepCopy(c);
    saveStore('ll_preview_custom', app.custom);
    rebuildChartList();
  }
  function bestOf(id) { return loadStore('ll_preview_best_' + id, null); }
  function recordBest(id, res) {
    if (!res || res.failed || res.isTest) return false;
    const old = bestOf(id);
    if (old && (old.score > res.score || (old.score === res.score && old.accuracy >= res.accuracy))) return false;
    saveStore('ll_preview_best_' + id, { score: res.score, accuracy: res.accuracy, maxCombo: res.maxCombo, rank: res.rank, fullCombo: res.fullCombo, hasRecord: true });
    return true;
  }

  // ---------------------------------------------------------------------
  // audio
  // ---------------------------------------------------------------------
  function applyAudioSettings() {
    const s = app.settings;
    if (app.previewAudio) app.previewAudio.volume = clamp(s.master * s.music * 0.52, 0, 1);
    if (app.game && app.game.audio) app.game.audio.volume = clamp(s.master * s.music * (app.game.falling ? 0.3 : 0.92), 0, 1);
  }
  function playSfx(name, vol) {
    if (app.devNoAudio) return;
    try {
      const a = new Audio(AUDIO + name + '.wav');
      a.volume = clamp(app.settings.master * app.settings.sfx * (vol === undefined ? 1 : vol), 0, 1);
      a.play().catch(() => {});
    } catch (e) { /* ignore */ }
  }
  function stopPreview() { if (app.previewAudio) { try { app.previewAudio.pause(); } catch (e) {} } app.previewAudio = null; app.previewName = ''; }
  function playPreview(chart, restart) {
    if (!chart || !chart.audioName) { stopPreview(); return; }
    if (!restart && app.previewAudio && app.previewName === chart.audioName && !app.previewAudio.paused) return;
    stopPreview();
    try {
      const a = new Audio(AUDIO + chart.audioName + '.wav');
      a.loop = true; a.volume = clamp(app.settings.master * app.settings.music * 0.52, 0, 1); a.preload = 'auto';
      a.currentTime = 8;
      app.previewAudio = a; app.previewName = chart.audioName;
      a.play().catch(() => {});
    } catch (e) { /* ignore */ }
  }
  function ensureAudioCtx() {
    if (!app.audioCtx) {
      const AC = window.AudioContext || window.webkitAudioContext;
      if (AC) { try { app.audioCtx = new AC(); } catch (e) { app.audioCtx = null; } }
    }
    if (app.audioCtx && app.audioCtx.state === 'suspended') { try { app.audioCtx.resume(); } catch (e) {} }
  }
  function unlockAudio() {
    ensureAudioCtx();
    if (app.audioUnlocked) return;
    app.audioUnlocked = true;
    if ((app.state === 'menu' || app.state === 'songs') && app.previewAudio && app.previewAudio.paused) app.previewAudio.play().catch(() => {});
  }
  function tickMetronome(accent) {
    ensureAudioCtx();
    if (!app.audioCtx) return;
    try {
      const t = app.audioCtx.currentTime, o = app.audioCtx.createOscillator(), g = app.audioCtx.createGain();
      o.type = 'sine'; o.frequency.value = accent ? 1080 : 780;
      g.gain.setValueAtTime(0.0001, t); g.gain.exponentialRampToValueAtTime(accent ? 0.45 : 0.26, t + 0.004); g.gain.exponentialRampToValueAtTime(0.0001, t + 0.07);
      o.connect(g); g.connect(app.audioCtx.destination); o.start(t); o.stop(t + 0.09);
    } catch (e) { /* ignore */ }
  }

  // ---------------------------------------------------------------------
  // UI builders
  // ---------------------------------------------------------------------
  function btnHtml(label, x, y, w, h, action, arg, style, fontSize) {
    return `<button class="btn ${style || ''}" style="left:${x}px;top:${y}px;width:${w}px;height:${h}px;${fontSize ? 'font-size:' + fontSize + 'px;' : ''}" data-action="${action}" ${arg !== undefined && arg !== null ? `data-arg="${esc(arg)}"` : ''}>${label}</button>`;
  }
  function badge(text, accent, fs) {
    return `<span style="display:inline-flex;align-items:center;justify-content:center;padding:0 16px;height:36px;border-radius:15px;background:${hexA(accent, 0.20)};border:1.5px solid ${hexA(accent, 0.7)};color:${accent};font-weight:700;font-size:${fs || 20}px;white-space:nowrap">${esc(text)}</span>`;
  }
  function hexA(hex, a) {
    const h = (hex || '#3EDCFF').replace('#', '');
    const n = parseInt(h.length === 3 ? h.split('').map((x) => x + x).join('') : h, 16);
    return `rgba(${(n >> 16) & 255},${(n >> 8) & 255},${n & 255},${a})`;
  }
  function diffAccent(chart) { return chart.colorHex || '#3EDCFF'; }
  function starString(stars) {
    let s = ''; for (let i = 0; i < 5; i++) s += i < stars ? '<span style="color:#FFD35C">★</span>' : '<span style="color:#41517E">★</span>'; return s;
  }

  // ---------------------------------------------------------------------
  // Menu
  // ---------------------------------------------------------------------
  function renderMenu() {
    app.state = 'menu'; app.game = null; closeOverlaysSilently();
    stopGameAudio();
    const c = selectedChart(), accent = diffAccent(c), best = bestOf(c.id);
    const bestHtml = best && best.hasRecord
      ? `<div class="ab muted" style="left:34px;top:186px;font-size:20px">最佳成绩</div>
         <div class="ab mono bold" style="left:144px;top:180px;width:250px;height:44px;font-size:34px;line-height:44px">${fmtNum(best.score)}</div>
         <div class="ab muted" style="left:34px;top:228px;font-size:20px">准确率 ${(best.accuracy * 100).toFixed(1)}%${best.fullCombo ? '  ·  FC' : ''}</div>
         <div class="ab mono bold" style="right:32px;top:182px;font-size:23px;color:${accent};text-align:right">评级 ${esc(best.rank)}</div>`
      : `<div class="ab bold" style="left:34px;top:183px;font-size:27px">尚未留下成绩</div>
         <div class="ab muted" style="left:34px;top:226px;font-size:20px">点击卡片查看所有曲目，去创造第一条光轨。</div>`;
    screenEl.innerHTML = `<div class="screen">
      <div class="shade-left"></div><div class="menu-edge"></div>
      <img class="logo-img" src="${ART}logo.png" alt="鲸跃光轨 LUMEN LEAP">
      <div class="build-tag">ORIGINAL RHYTHM RUNNER&nbsp;&nbsp; / &nbsp;&nbsp;v1.0&nbsp;&nbsp;·&nbsp;&nbsp;${app.appWindow ? 'WINDOW EDITION' : 'BROWSER PREVIEW'}</div>
      ${btnHtml('开始演奏&nbsp;&nbsp;&nbsp;▶', 84, 390, 520, 86, 'play', null, 'primary', 36)}
      ${btnHtml('选择曲目', 84, 492, 252, 68, 'songs', null, '', 27)}
      ${btnHtml('制谱工坊', 352, 492, 252, 68, 'openEditor', null, '', 27)}
      ${btnHtml('玩法说明', 84, 574, 252, 64, 'howto', null, 'ghost', 26)}
      ${btnHtml('设置', 352, 574, 252, 64, 'settings', null, 'ghost', 26)}
      ${btnHtml('退出游戏', 84, 652, 520, 54, 'quit', null, 'ghost', 22)}
      <div class="selected-card outline" data-action="songs" style="border-color:${hexA(accent, 0.62)}">
        <div class="accent-bar" style="background:${accent}"></div>
        <div class="ab kicker">当 前 曲 目 &nbsp; / &nbsp; NOW SELECTED</div>
        <div class="ab title">${esc(c.title)}</div>
        <div class="ab sub" style="color:${accent}">${esc(c.subtitle)} &nbsp;·&nbsp; ${Math.round(c.bpm)} BPM</div>
        <div class="ab" style="left:34px;top:131px">${badge(c.difficulty, accent, 20)}</div>
        <div class="ab artist">${esc(c.artist)}</div>
        <div class="ab sep"></div>${bestHtml}
      </div>
      <div class="hero-tag"><span class="dot" style="background:${COL.cyan};box-shadow:0 0 10px ${COL.cyan}"></span><span class="dot" style="background:${COL.red};box-shadow:0 0 10px ${COL.red}"></span><span style="margin-left:6px">鲸鱼娘 · 左手蓝刃 / 右手红刃</span></div>
      <div class="footer-tip">鼠标左键 / 右键挥刃&nbsp; · &nbsp;键盘 A / D 横移（设置可改键位）</div>
    </div>`;
    app.menuTime = performance.now() / 1000;
    playPreview(c, false);
  }

  // ---------------------------------------------------------------------
  // Song select
  // ---------------------------------------------------------------------
  function renderSongs(page) {
    app.state = 'songs'; closeOverlaysSilently();
    const c = selectedChart();
    const per = 3, pages = Math.max(1, Math.ceil(app.charts.length / per));
    if (page === undefined || page === null) {
      const idx = app.charts.findIndex((x) => x.id === c.id); app.songPage = Math.floor(idx / per);
    } else app.songPage = clamp(page, 0, pages - 1);
    const first = app.songPage * per;
    let cards = '';
    for (let i = 0; i < per; i++) {
      const ci = first + i; if (ci >= app.charts.length) break;
      const ch = app.charts[ci], accent = diffAccent(ch), sel = ch.id === c.id, best = bestOf(ch.id);
      const sec = Math.round(ch.lengthBeats * 60 / ch.bpm);
      const record = best && best.hasRecord
        ? `<div class="ab mono bold rs">${fmtNum(best.score)}</div><div class="ab muted ra">准确率 ${(best.accuracy * 100).toFixed(2)}% &nbsp;·&nbsp; 最大连击 ${best.maxCombo}</div><div class="ab mono bold rr" style="color:${accent}">${esc(best.rank)}</div>`
        : `<div class="ab bold none">尚未留下成绩</div><div class="ab muted none-sub">握住双刃，去写下第一条光轨。</div>`;
      cards += `<div class="song-card ${sel ? 'selected' : ''}" data-action="select" data-arg="${esc(ch.id)}" style="left:${88 + i * 592}px;top:170px;border-color:${sel ? accent : 'rgba(56,83,165,.8)'};box-shadow:${sel ? '0 0 38px ' + hexA(accent, 0.16) : 'none'}">
        <div class="ab mono bold num" style="color:${hexA(accent, 0.20)}">${String(ci + 1).padStart(2, '0')}</div>
        <div class="ab sub" style="color:${accent}">${esc(ch.subtitle)}</div>
        <div class="ab title">${esc(ch.title)}</div>
        <div class="ab artist">${esc(ch.artist)}</div><div class="ab sep"></div>
        <div class="ab bpmv mono">${Math.round(ch.bpm)}</div><div class="ab bpml" style="color:${accent}">B P M</div>
        <div class="ab stars">${starString(ch.stars || 3)}</div>
        <div class="ab" style="left:34px;top:318px">${badge(ch.difficulty, accent, 22)}</div>
        <div class="ab" style="left:168px;top:318px">${badge(`${Math.floor(sec / 60)}:${String(sec % 60).padStart(2, '0')} · ${ch._builtin ? '内置曲目' : '自制谱面'}`, '#91A4D6', 20)}</div>
        <div class="ab desc">${esc(ch.description || '')}</div>
        <div class="ab record"><div class="ab rl">最 佳 成 绩 &nbsp; / &nbsp; B E S T</div>${record}</div>
        <div class="ab footer-meta">光块 ${ch.notes.length} &nbsp;·&nbsp; 跳板 ${ch.pads.length}</div>
        ${sel ? `<div class="pill" style="right:28px;bottom:18px;height:34px;padding:0 14px;color:${accent};background:${hexA(accent, 0.20)};border-color:${hexA(accent, .72)};font-size:18px">当前选择</div>` : '<div class="ab pick">点击选择</div>'}
      </div>`;
    }
    const pager = pages > 1
      ? `${btnHtml('‹', 790, 910, 58, 62, 'songpage', -1, '', 36)}<div class="ab mono muted" style="left:852px;top:924px;width:100px;height:40px;text-align:center;font-size:25px">${app.songPage + 1} / ${pages}</div>${btnHtml('›', 956, 910, 58, 62, 'songpage', 1, '', 36)}`
      : '<div class="ab dim" style="left:1080px;top:920px;width:470px;height:38px;line-height:38px;text-align:center;font-size:19px">点击卡片选择曲目&nbsp; · &nbsp;Enter 开始演奏&nbsp; · &nbsp;Esc 返回</div>';
    screenEl.innerHTML = `<div class="screen"><div class="song-select-dim"></div>
      <div class="ab bold" style="left:88px;top:40px;height:72px;font-size:58px;line-height:72px">选择曲目</div>
      <div class="ab mono" style="left:92px;top:110px;font-size:19px;letter-spacing:.12em;color:${COL.cyan}">C H O O S E&nbsp;&nbsp; Y O U R&nbsp;&nbsp; T R A C K</div>
      <div class="ab muted" style="left:610px;top:76px;width:900px;height:34px;font-size:22px;line-height:34px">每首曲目都有独立的 BPM、奔跑速度与手工谱面。调整灵敏度，找到属于你的节拍。</div>
      <div class="ab mono muted" style="right:90px;top:78px;width:220px;text-align:right;font-size:24px">${String(app.songPage + 1).padStart(2, '0')} / ${String(pages).padStart(2, '0')}</div>
      ${cards}
      ${btnHtml('开始演奏&nbsp;&nbsp;&nbsp;▶', 88, 902, 366, 78, 'play', null, 'primary', 32)}
      ${btnHtml('在制谱工坊中编辑', 472, 902, 286, 78, 'openEditor', null, '', 25)}
      ${btnHtml('返回主菜单', 1602, 906, 230, 70, 'menu', null, 'ghost', 24)}
      ${pager}
    </div>`;
    playPreview(c, false);
  }

  // ---------------------------------------------------------------------
  // Settings / How-to modals
  // ---------------------------------------------------------------------
  const KEY_SLOTS = ['keyLeft1', 'keyLeft2', 'keyRight1', 'keyRight2', 'slashBlue', 'slashRed'];
  const KEY_SLOT_TITLES = ['左移 1', '左移 2', '右移 1', '右移 2', '蓝刃挥砍', '红刃挥砍'];
  function keyLabel(code) {
    if (!code || code === 'None') return '—';
    const named = { ArrowLeft: '←', ArrowRight: '→', ArrowUp: '↑', ArrowDown: '↓', Space: '空格',
      ShiftLeft: '左Shift', ShiftRight: '右Shift', ControlLeft: '左Ctrl', ControlRight: '右Ctrl',
      AltLeft: '左Alt', AltRight: '右Alt', Backspace: '退格', Delete: 'Del', Enter: 'Enter', Tab: 'Tab',
      Semicolon: ';', Quote: "'", Comma: ',', Period: '.', Slash: '/', Backslash: '\\', Minus: '-',
      Equal: '=', BracketLeft: '[', BracketRight: ']', Backquote: '`' };
    if (named[code]) return named[code];
    if (/^Key[A-Z]$/.test(code)) return code.slice(3);
    if (/^Digit[0-9]$/.test(code)) return code.slice(5);
    if (/^Numpad/.test(code)) return '小键盘 ' + code.slice(6);
    return code;
  }
  function keySlotLabel(i) {
    if (app.keyRebindSlot === i) return KEY_SLOT_TITLES[i] + ' · 请按键…';
    return KEY_SLOT_TITLES[i] + ' · ' + keyLabel(app.settings[KEY_SLOTS[i]]);
  }
  function setMoveKey(i, code) {
    const s = app.settings;
    if (i < 0 || i >= KEY_SLOTS.length) return;
    const old = s[KEY_SLOTS[i]];
    if (code && code !== 'None') {
      // swap only inside the same group (0..3 movement, 4..5 slash) so a key is not bound twice in that group
      const g0 = i < 4 ? 0 : 4, g1 = i < 4 ? 3 : 5;
      for (let j = g0; j <= g1; j++) {
        if (j !== i && s[KEY_SLOTS[j]] === code) s[KEY_SLOTS[j]] = old || 'None';
      }
    }
    s[KEY_SLOTS[i]] = code || 'None';
    saveStore('ll_preview_settings', s);
    app.keyRebindSlot = -1;
    renderSettingsOverlay();
  }
  function rangePct(key, v) {
    if (key === 'sensitivity') return (v - 0.5) / (2.4 - 0.5) * 100;
    if (key === 'runSpeed') return (v - 0.6) / (1.6 - 0.6) * 100;
    if (key === 'offsetMs') return (v + 120) / 240 * 100;
    return v * 100;
  }
  function fmtSetting(key, v) {
    if (key === 'sensitivity') return Number(v).toFixed(2) + '×';
    if (key === 'runSpeed') return Number(v).toFixed(2) + '×';
    if (key === 'offsetMs') return (v >= 0 ? '+' : '') + Math.round(v) + ' ms';
    return Math.round(v * 100) + '%';
  }
  function sliderRow(key, label, hint, min, max, step, accent, top) {
    const v = app.settings[key];
    return `<div class="set-label" style="top:${top}px">${label}</div><div class="set-hint" style="top:${top + 39}px">${hint}</div>
      <input class="range" data-key="${key}" type="range" min="${min}" max="${max}" step="${step}" value="${v}" style="top:${top + 8}px;--accent:${accent};--pct:${rangePct(key, v)}%">
      <div class="set-val" data-val-for="${key}" style="top:${top + 2}px;color:${accent}">${fmtSetting(key, v)}</div>`;
  }
  function renderSettingsOverlay() {
    if (app.state !== 'settings' && app.state !== 'howto') app.overlayReturn = app.state;
    app.state = 'settings';
    overlayEl.innerHTML = `<div class="backdrop" data-action="closeOverlay"></div>
      <div class="modal" style="width:1080px;height:1000px">
        <div class="m-accent"></div><div class="m-title">设置</div><div class="m-sub">S E T T I N G S&nbsp;&nbsp; / &nbsp;&nbsp;调整手感与音量</div>
        <button class="x-btn" data-action="closeOverlay">×</button>
        ${sliderRow('sensitivity', '移动灵敏度', '横移速度，默认 1.20×（范围 0.50 – 2.40×）', 0.5, 2.4, 0.01, COL.cyan, 126)}
        ${sliderRow('runSpeed', '奔跑速度', '开场采样：0.60× 慢跑 – 1.60× 疾跑，不改判定窗口', 0.6, 1.6, 0.01, '#6F8CFF', 212)}
        ${sliderRow('master', '主音量', '总输出音量，同时影响音乐与全部音效', 0, 1, 0.01, '#6F8CFF', 298)}
        ${sliderRow('music', '音乐音量', '原曲与菜单试听音乐的音量', 0, 1, 0.01, COL.hotpink, 384)}
        ${sliderRow('sfx', '音效音量', '挥刃、命中、漏击与界面提示音', 0, 1, 0.01, COL.red, 470)}
        ${sliderRow('offsetMs', '判定偏移', '按得太早 → 调低；总是太晚 → 调高（±120 ms）', -120, 120, 5, COL.gold, 556)}
        <div class="set-label" style="top:640px">操作模式</div>
        ${btnHtml('A · 键盘移动 / 鼠标挥刃', 346, 642, 310, 44, 'setControlMode', 0, Number(app.settings.controlMode) === 0 ? 'primary' : '', 19)}
        ${btnHtml('B · 鼠标移动 / 键盘挥刃', 670, 642, 310, 44, 'setControlMode', 1, Number(app.settings.controlMode) === 1 ? 'primary' : '', 19)}
        <div class="set-hint" style="top:691px;width:960px">A 默认：键盘横移 + 鼠标左右键挥刃 ｜ B：鼠标左右移动横移（指针锁定）+ 键盘两键挥刃</div>
        <div class="set-label" style="top:718px;font-size:24px;width:640px">移动键位（键盘模式）</div>
        <div class="ab muted" style="left:520px;top:721px;width:500px;text-align:right;font-size:17px">点击键位后按新键 · Esc 取消 · Backspace 清除 · 重复键互换</div>
        ${KEY_SLOTS.slice(0, 4).map((k, i) => btnHtml(keySlotLabel(i), 58 + i * 234, 754, 224, 46, 'rebindKey', i, app.keyRebindSlot === i ? 'primary' : '', 20)).join('')}
        <div class="set-label" style="top:806px;font-size:24px;width:640px">挥砍键位（鼠标模式：蓝刃 / 红刃）</div>
        ${KEY_SLOTS.slice(4, 6).map((k, j) => btnHtml(keySlotLabel(j + 4), 58 + j * 234, 842, 224, 46, 'rebindKey', j + 4, app.keyRebindSlot === j + 4 ? 'primary' : '', 20)).join('')}
        <div class="modal-sep" style="left:58px;top:898px;width:964px"></div>
        <div class="ab muted" style="left:58px;top:920px;width:480px;height:34px;line-height:34px;font-size:20px">所有修改立即生效并自动保存</div>
        ${btnHtml('恢复默认', 1080 - 260 - 180, 910, 180, 64, 'resetSettings', null, '', 24)}
        ${btnHtml('完成', 1080 - 46 - 200, 906, 200, 72, 'closeOverlay', null, 'primary', 28)}
      </div>`;
  }
  function applySettingChange(key, val) {
    const s = app.settings;
    if (key === 'sensitivity') s.sensitivity = clamp(Number(val), 0.5, 2.4);
    else if (key === 'runSpeed') s.runSpeed = clamp(Number(val), 0.6, 1.6);
    else if (key === 'offsetMs') s.offsetMs = Math.round(Number(val) / 5) * 5;
    else if (key === 'shake') s.shake = Number(val) > 0.5 ? 1 : 0;
    else s[key] = clamp(Number(val), 0, 1);
    saveStore('ll_preview_settings', s);
    applyAudioSettings();
  }
  function renderHowToOverlay() {
    if (app.state !== 'settings' && app.state !== 'howto') app.overlayReturn = app.state;
    app.state = 'howto';
    overlayEl.innerHTML = `<div class="backdrop" data-action="closeOverlay"></div>
      <div class="modal" style="width:1320px;height:912px">
        <div class="m-accent"></div><div class="m-title">玩法说明</div><div class="m-sub">HOW TO PLAY&nbsp;&nbsp; / &nbsp;&nbsp;握住蓝红双刃，成为光轨上的鲸鱼娘</div>
        <button class="x-btn" data-action="closeOverlay">×</button>
        <div class="info-card" style="left:48px;top:122px;width:1224px;height:118px;border:1.5px solid rgba(66,94,171,.7)">
          <img src="${ART}fish_portrait.png" style="position:absolute;left:18px;top:11px;width:96px;height:96px;border-radius:50%">
          <div class="ab bold" style="left:132px;top:12px;width:1040px;height:42px;font-size:31px;line-height:42px">你是「鲸鱼娘」，一位手持双刃的光轨跑者</div>
          <div class="ab muted" style="left:132px;top:56px;width:1050px;height:52px;font-size:22px;line-height:26px">自动向前奔跑，用键盘左右闪避。踩进虚空会失败；光块没有打中只显示 MISS，不会中断演奏。</div>
        </div>
        <div class="ctrl-card" style="left:48px;top:256px;border:1.5px solid ${hexA(COL.cyan, .55)}"><div class="keycap ab" style="left:24px;top:24px;width:54px;height:54px;font-size:30px">A</div><div class="keycap ab" style="left:86px;top:24px;width:54px;height:54px;font-size:30px">D</div><div class="ct">左右移动</div><div class="cs cyan">默认 A / ← 左移 · D / → 右移（设置可改键）</div><div class="cd">默认 5 列地砖，制谱时可向左右各扩 3 列（最多 11 列）。\n最外列没有护栏，滑出会掉入虚空；设置里可调横移灵敏度、奔跑速度与键位。</div></div>
        <div class="ctrl-card" style="left:464px;top:256px;border:1.5px solid ${hexA(COL.cyan, .55)}"><img src="${ART}mouse_blue.png" style="position:absolute;left:24px;top:20px;width:50px;height:66px"><div class="ct cyan">鼠标左键</div><div class="cs" style="left:90px;top:62px;font-size:21px">挥动左手 · 蓝刃</div><div class="cd">长按可接住蓝色长条并连续挥砍。\n用错色光剑击中判定降一级。</div></div>
        <div class="ctrl-card" style="left:880px;top:256px;width:392px;border:1.5px solid ${hexA(COL.red, .55)}"><img src="${ART}mouse_red.png" style="position:absolute;left:24px;top:20px;width:50px;height:66px"><div class="ct red">鼠标右键</div><div class="cs" style="left:90px;top:62px;font-size:21px">挥动右手 · 红刃</div><div class="cd">红色长条要按住右键并留在该列。\n双色和弦时，左右键一起上！</div></div>
        ${howtoInfoCard(48, 442, '判定 · 看准颜色与落点', COL.cyan, `<img src="${ART}note_blue.png" style="position:absolute;left:22px;top:62px;width:64px;height:64px"><img src="${ART}note_red.png" style="position:absolute;left:92px;top:62px;width:64px;height:64px">`, 'Perfect ±60ms、Great ±100ms、Good ±160ms、BAD ±180ms；BAD 也会打碎方块并中断连击。错色降一级。相邻列内侧 1/3 的擦边击打仍有效，但窗口从 ±60/100/160ms 线性收窄到 ±40/80/120ms（更远则无效）。长按长条只记一个音符，松手或移开即 MISS。')}
        ${howtoInfoCard(360, 442, '跳板 · 空中斩击', COL.gold, `<img src="${ART}jump_pad.png" style="position:absolute;left:22px;top:64px;width:76px;height:76px"><div class="ab" style="left:108px;top:86px;font-size:22px;color:${COL.gold}">2 拍腾空</div>`, '黄色箭头砖会自动把鲸鱼娘抛向空中，弧线固定 2 拍。空中光块只会出现在跳板的弧线上，落点必须踩到实心砖。')}
        ${howtoInfoCard(672, 442, '地砖 · 留意脚下', COL.violet, `<img src="${ART}tile_top.png" style="position:absolute;left:22px;top:64px;width:76px;height:76px"><div class="ab bold" style="left:110px;top:66px;font-size:21px;color:${COL.orange}">↓ 掉落砖</div><div class="ab bold" style="left:110px;top:103px;font-size:21px;color:${COL.violet}">↑ 飞天砖</div>`, '没有砖的格子就是虚空，踩到就会失败。掉落砖会坠入深渊，飞天砖会升上星海——它们都是跑过之后才会告别的舞台。')}
        ${howtoInfoCard(984, 442, '制谱工坊 · 写下节拍', COL.hotpink, `<div class="ab bold mono" style="left:22px;top:56px;font-size:80px;line-height:86px;color:${COL.hotpink}">♪</div><div class="ab bold" style="left:104px;top:82px;font-size:22px;color:${COL.hotpink}">菜单 → 制谱工坊</div>`, '内置制谱器：选择笔刷，点击节拍格放置蓝/红块、双色和弦、跳板与四种地砖状态。滚轮翻页、空格试听、F5 试玩、Ctrl+S 保存，也可修改 BPM 与曲名。')}
        ${btnHtml('知道了，出发！', 500, 832, 320, 58, 'closeOverlay', null, 'primary', 26)}
      </div>
      <div class="ab muted" style="left:360px;top:1004px;width:1200px;height:30px;font-size:20px;line-height:30px;text-align:center;z-index:2">小技巧：漏击不用重来，先稳住脚步；跳板只看你触发瞬间是否站在它的那一列。</div>`;
  }
  function howtoInfoCard(x, y, title, color, iconHtml, body) {
    return `<div class="info-card" style="left:${x}px;top:${y}px;width:298px;height:316px;border:1.5px solid ${hexA(color, .58)}">
      <div class="ic-t" style="color:${color}">${title}</div>${iconHtml}<div class="ic-b">${body}</div></div>`;
  }
  function closeOverlaysSilently() { overlayEl.innerHTML = ''; }

  // ---------------------------------------------------------------------
  // Global event bridge (buttons, sliders, keyboard)
  // ---------------------------------------------------------------------
  const ACTIONS = {
    play: () => { unlockAudio(); startGame(selectedChart(), { isTest: false, startBeat: 0, autoplay: hasParam('autoplay') }); },
    songs: () => { unlockAudio(); renderSongs(); },
    menu: () => { unlockAudio(); renderMenu(); },
    select: (arg) => {
      app.selectedId = arg; saveStore('ll_preview_selected', arg);
      if (app.state === 'songs') renderSongs(app.songPage);
      else if (app.state === 'menu') renderMenu();
      playPreview(selectedChart(), true);
    },
    songpage: (arg) => { renderSongs(app.songPage + Number(arg)); },
    settings: () => { unlockAudio(); app.keyRebindSlot = -1; renderSettingsOverlay(); },
    howto: () => { unlockAudio(); renderHowToOverlay(); },
    closeOverlay: () => { closeOverlayAndReturn(); },
    resetSettings: () => { const ret = app.overlayReturn || 'menu'; app.settings = Object.assign({}, DEFAULT_SETTINGS); app.keyRebindSlot = -1; saveStore('ll_preview_settings', app.settings); applyAudioSettings(); renderSettingsOverlay(); app.overlayReturn = ret; },
    rebindKey: (arg) => { const i = Number(arg); if (!(i >= 0 && i < KEY_SLOTS.length)) return; app.keyRebindSlot = i; renderSettingsOverlay(); },
    setControlMode: (arg) => { app.settings.controlMode = Number(arg) ? 1 : 0; app.keyRebindSlot = -1; saveStore('ll_preview_settings', app.settings); renderSettingsOverlay(); },
    openEditor: () => { unlockAudio(); enterEditor(selectedChart()); },
    quit: () => {
      try { window.close(); } catch (e) {}
      if (app.state === 'menu') { renderMenu(); showToast(app.appWindow ? '可直接点击窗口右上角的 × 关闭游戏。' : '浏览器预览无法直接退出标签页，可直接关闭窗口。'); }
    },
    resume: () => resumeGame(),
    retry: () => retryRun(),
    pauseSettings: () => { unlockAudio(); app.keyRebindSlot = -1; renderSettingsOverlay(); },
    pauseSongs: () => { returnToSongsFromRun(); },
    pauseMenu: () => { returnToMenuFromRun(); },
    backEditor: () => { returnToEditorFromRun(); },
    resultRetry: () => retryRun(),
    resultSongs: () => { leaveRunToSongs(); },
    resultMenu: () => { returnToMenuFromRun(); },
    resultEditor: () => { returnToEditorFromRun(); },
    edBack: () => { edBackFromMenu(); },
    edSave: () => { edSave(false); }, edNew: () => { edNew(); }, edUndo: () => { edUndo(); },
    edTest: () => { edStartTest(); }, edTestStart: () => { edSetPlayhead(0); edStartTest(); },
    edPrevChart: () => { edSwitchChart(-1); }, edNextChart: () => { edSwitchChart(1); },
    edBpm: (arg) => { edChangeBpm(Number(arg)); }, edDiff: () => { edCycleDiff(); },
    edPrevBeat: () => { edNudge(-0.5); }, edNextBeat: () => { edNudge(0.5); },
    edPreview: () => { edTogglePreview(); }, edScroll: (arg) => { edScrollRows(Number(arg)); },
    edZoom: (arg) => { edChangeZoom(Number(arg)); }, edToStart: () => { edScrollRows(-10000); }, edToEnd: () => { edScrollRows(10000); },
    edExtendLeft: () => { edExtendSide('left'); }, edExtendRight: () => { edExtendSide('right'); },
    edFirst: () => { edSetPlayhead(0); }, edExport: () => { edExportJson(); }
  };
  uiRoot.addEventListener('click', (e) => {
    const t = e.target.closest('[data-action]');
    if (!t) return;
    const act = t.dataset.action;
    if (ACTIONS[act]) {
      playSfx('ui_click', app.state === 'playing' ? 0 : 0.45);
      try { ACTIONS[act](t.dataset.arg, t, e); }
      catch (err) { console.error(err); }
    }
    else if (act && typeof window['editorAction_' + act] === 'function') { window['editorAction_' + act](t.dataset.arg, t); }
  });
  uiRoot.addEventListener('input', (e) => {
    const el = e.target.closest('.range');
    if (!el) return;
    const key = el.dataset.key; if (!key) return;
    applySettingChange(key, el.value);
    const v = app.settings[key];
    const lab = overlayEl.querySelector(`[data-val-for="${key}"]`);
    if (lab) lab.textContent = fmtSetting(key, v);
    el.style.setProperty('--pct', rangePct(key, v) + '%');
  });
  uiRoot.addEventListener('click', (e) => {
    const tb = e.target.closest('[data-ed="tool"]');
    if (tb && app.editor) { edSelectTool(Number(tb.dataset.i)); }
  });
  window.addEventListener('pointerdown', unlockAudio, { capture: true });
  window.addEventListener('keydown', unlockAudio, { capture: true });
  window.addEventListener('contextmenu', (e) => { if (app.state === 'playing' || app.state === 'editor') e.preventDefault(); });
  window.addEventListener('resize', () => { if (app.state === 'editor' && app.editor) edRefreshLayout(); });

  function hasParam(name) { try { return new URLSearchParams(location.search).has(name); } catch (e) { return false; } }
  function param(name, fallback) { try { const v = new URLSearchParams(location.search).get(name); return v === null ? fallback : v; } catch (e) { return fallback; } }

  // ---------------------------------------------------------------------
  // Master frame loop (menu + gameplay canvas rendering)
  // ---------------------------------------------------------------------
  function frame(now) {
    const dtReal = Math.min(0.08, Math.max(0.001, (now - (app.lastFrameTime || now)) / 1000));
    app.lastFrameTime = now; app.stageTime += dtReal;
    try {
      if (app.state === 'playing' && app.game) {
        const steps = app.turboSteps || 1;
        if (steps > 1) {
          for (let si = 0; si < steps; si++) {
            updateGame(app.game, app.turboDt || 0.04);
            if (app.state !== 'playing' || !app.game) break;
          }
        } else updateGame(app.game, dtReal);
      }
      if (app.state === 'playing' || app.state === 'paused' || app.state === 'settings' || app.state === 'howto') {
        if (app.game) { World.drawGame(wctx, app.game); if (app.state === 'playing') updateHud(app.game); }
        else if (app.state === 'settings' || app.state === 'howto') World.drawMenu(wctx, app.stageTime);
      } else if (app.state === 'menu' || app.state === 'songs') {
        World.drawMenu(wctx, app.stageTime);
      } else if (app.state === 'editor') {
        // editor has its own opaque DOM background; draw the menu sky only as a fallback
        wctx.fillStyle = '#060A1B'; wctx.fillRect(0, 0, 1920, 1080);
        edTick();
      } else if (app.state === 'result') {
        wctx.fillStyle = '#050816'; wctx.fillRect(0, 0, 1920, 1080);
      }
    } catch (err) {
      // avoid a dead animation loop if an asset is still loading; errors are surfaced in console for QA
      console.error(err);
    }
    requestAnimationFrame(frame);
  }

  // =====================================================================
  // GAMEPLAY
  // =====================================================================
  const keysDown = { left: false, right: false };
  const heldMove = new Set();
  let mouseMoveAcc = 0;
  function moveBound(code, side) {
    const s = app.settings;
    return side === 'left' ? (code === s.keyLeft1 || code === s.keyLeft2) : (code === s.keyRight1 || code === s.keyRight2);
  }
  function syncMoveKeys() {
    keysDown.left = Array.from(heldMove).some((c) => moveBound(c, 'left'));
    keysDown.right = Array.from(heldMove).some((c) => moveBound(c, 'right'));
  }
  function resetMoveKeys() { keysDown.left = false; keysDown.right = false; heldMove.clear(); mouseMoveAcc = 0; }
  const mouseHeld = { left: false, right: false };
  let hudCache = {};
  let judgeAudioArmed = true;

  function laneX(lane) { return (lane - CENTER_LANE) * LANE_W; }
  function nearestLane(x, chart) {
    const c = chart || (app.game && app.game.chart) || selectedChart();
    return clamp(Math.round(x / LANE_W + CENTER_LANE), laneMinOf(c), laneMaxOf(c));
  }
  function isOutOfTrackX(x, c) {
    // 所有方向统一：角色中心超出最外列边缘「半格」后坠落（5 列时板沿 ±5，中心到 ±5.5 才掉）。
    const off = LANE_W * 0.5 + LANE_W * 0.5;
    return x < laneX(laneMinOf(c)) - off - 0.0001 || x > laneX(laneMaxOf(c)) + off + 0.0001;
  }
  // 判定窗口随横向偏离矩形轨道退化；越靠近相邻格内侧 1/3 越严格（1/6 处 perfect=50ms）。
  function judgeWindowsAt(dx) {
    const base = [PERFECT, GREAT, GOOD, BAD];
    const deg = [0.040, 0.080, 0.120, 0.180]; // BAD 不随相邻格退化，始终 ±180ms
    const t = clamp((dx - LANE_W * 0.5) / (LANE_W / 3), 0, 1);
    return base.map((b, i) => b + (deg[i] - b) * t);
  }
  function gameAcc(g) {
    const total = Math.max(1, g.totalNotes || 1);
    return (g.perfect * TIER_WEIGHT.perfect + g.great * TIER_WEIGHT.great + g.good * TIER_WEIGHT.good) / total;
  }
  // realtime HUD accuracy: only the notes judged so far are counted in the denominator
  function liveAccOf(g) {
    const judged = g.perfect + g.great + g.good + g.bad + g.miss;
    if (judged <= 0) return 0;
    return (g.perfect + g.great * TIER_WEIGHT.great + g.good * TIER_WEIGHT.good) / judged;
  }
  function computeScore(g) {
    const total = Math.max(1, g.totalNotes || 1);
    const raw = COMBO_SCORE_MAX * Math.max(0, g.maxCombo || 0) / total + ACC_SCORE_MAX * gameAcc(g);
    return clamp(Math.round(raw), 0, FULL_SCORE);
  }
  function stopGameAudio() {
    if (app.game && app.game.audio) { try { app.game.audio.pause(); } catch (e) {} }
    if (app.previewAudio) { try { app.previewAudio.pause(); } catch (e) {} }
    stopPreview();
  }

  function createGame(sourceChart, opts) {
    opts = opts || {};
    const chart = normalizeChart(deepCopy(sourceChart));
    ensureRows(chart);
    chart._builtin = !!sourceChart._builtin;
    const spb = 60 / chart.bpm, rowStep = chart.rowStepBeats, jumpAir = chart.jumpAirBeats;
    const runMul = clamp(Number(app.settings.runSpeed || 1), 0.6, 1.6);
    let startBeat = Math.max(0, Number(opts.startBeat) || 0);
    const startRequested = opts.isTest || startBeat > 0.001;
    let startRow = 0;
    if (startRequested) {
      const wanted = clamp(rowOfBeat(chart, startBeat), 0, chart.rows.length - 1);
      let found = -1;
      for (let off = 0; off <= 12 && found < 0; off++) { const r = wanted - off; if (r >= 0 && maskAt(chart, r) !== 0) found = r; }
      if (found < 0) { for (let r = wanted + 1; r < chart.rows.length; r++) if (maskAt(chart, r) !== 0) { found = r; break; } }
      startRow = found < 0 ? 0 : found;
    }
    let startLane = CENTER_LANE, mask0 = maskAt(chart, startRow);
    for (const l of [5, 4, 6, 3, 7, 2, 8, 1, 9, 0, 10]) {
      if (l >= laneMinOf(chart) && l <= laneMaxOf(chart) && (mask0 & (1 << l))) { startLane = l; break; }
    }
    startBeat = clamp(beatOfRow(chart, startRow), 0, Math.max(0, chart.lengthBeats - rowStep));
    const spbStart = startBeat * spb;
    const g = {
      chart, chartSource: deepCopy(sourceChart), sourceBpm: chart.sourceBpm, isTest: !!opts.isTest, autoplay: !!opts.autoplay,
      dev: !!opts.dev, noAudio: !!opts.noAudio || app.devNoAudio, spb, rowStep, jumpAir, lengthBeats: chart.lengthBeats,
      runMul, speed: ROW_DEPTH / (rowStep * spb), startBeat, startSec: spbStart, runTime: 0, chartTime: spbStart, beat: startBeat,
      stageTime: 0, running: false, finished: false, finishedAt: 0, finishDelay: 0, resultShown: false, falling: false,
      fallTime: 0, fallV: 0, fallVx: 0, failedReason: '', pendingResult: null,
      playerX: laneX(startLane), playerY: 0, z: zOfBeat(chart, startBeat) * runMul, startLane, inAir: false, jumpStartBeat: -999, jumpEndBeat: -999,
      prevBeat: startBeat, triggeredPads: new Set(), padSet: new Set((chart.pads || []).map((p) => Math.round(p.beat / rowStep) * 11 + p.lane)),
      pads: (chart.pads || []).filter((p) => p.beat + rowStep * 0.5 >= startBeat - 0.001).map((p) => deepCopy(p)).sort((a, b) => a.beat - b.beat),
      attack: [-1, -1], trails: [[], []], keys: keysDown, mouseHeld, fxTime: new Map(), particles: [], keyPressedAt: {},
      shards: [], slashes: [], hold: null, introT: 0, introY: 0, introLanded: false, holdSlashNext: 0,
      score: 0, combo: 0, maxCombo: 0, perfect: 0, great: 0, good: 0, bad: 0, miss: 0, totalNotes: 0,
      shake: 0, countdownLast: -1, metronomeLast: Math.floor(startBeat + 0.001), shakeSeed: Math.random() * 10,
      camPos: [0, 6.45, 0], camLook: [0, 1.5, 0], camFov: 57, audio: null, audioMode: 'metro', audioReady: false,
      zOfBeat: (b) => zOfBeat(chart, b) * runMul, isTestMode: false, lastCompletion: 0
    };
    const allNotes = chart.notes.filter((n) => n.beat >= startBeat - 0.35 && n.beat <= chart.lengthBeats + 0.01).map((n) => Object.assign({ hold: false }, n));
    for (const h of chart.holds || []) if (h.beat >= startBeat - 0.35 && h.beat <= chart.lengthBeats + 0.01) allNotes.push(Object.assign({ hold: true, height: 1.32, lengthBeats: clamp(Number(h.lengthBeats) || 1, 0.25, 8) }, h));
    allNotes.sort((a, b) => a.beat - b.beat || a.lane - b.lane || a.color - b.color);
    g.notes = allNotes.map((n, i) => ({ data: deepCopy(n), state: 'pending', stateTime: 0, phase: i * 0.73, mainColor: n.color === 0 ? COL.cyan : COL.red }));
    g.totalNotes = g.notes.length;
    // Initial camera already equals the running camera at beat 0 -> no angle/view transition at GO.
    // pan-only camera: camera x and look x use the same factor, so left/right movement translates the view without rotating it
    g.camPos = [g.playerX * 0.42, 6.95, g.z - 8.7 * runMul]; g.camLook = [g.playerX * 0.42, 1.32, g.z + 8.0 * runMul]; g.camFov = 57 + clamp((g.speed * runMul - 7) * 1.18, -1, 3.8);
    g.skipCountdown = !!opts.skipCountdown || opts.isTest || startBeat > 0.001;
    if (!g.skipCountdown) { g.runTime = 0; g.chartTime = g.startSec; g.beat = g.startBeat; g.running = false; g.countdownLeft = 4 * spb; }
    else { g.running = true; g.runTime = 0; g.chartTime = spbStart; g.beat = startBeat; g.prevBeat = startBeat; }
    g.introY = 0;
    g.showIntroDeck = !g.skipCountdown;
    // audio decision
    g.useSong = false;
    if (!g.noAudio && chart.audioName && Math.abs(chart.bpm - chart.sourceBpm) <= 0.01) {
      g.useSong = true; g.audioMode = 'song';
      try {
        g.audio = new Audio(AUDIO + chart.audioName + '.wav');
        g.audio.preload = 'auto'; g.audio.loop = false;
        g.audio.volume = clamp(app.settings.master * app.settings.music * 0.92, 0, 1);
      } catch (e) { g.audio = null; g.useSong = false; g.audioMode = 'metro'; }
    }
    buildAutoTargets(g);
    return g;
  }

  function buildAutoTargets(g) {
    g.autoTargets = [];
    if (!g.autoplay) return;
    const arr = [];
    for (const nv of g.notes) if (nv.data.height < 1.9 && nv.data.beat >= g.startBeat - 0.001) {
      arr.push({ beat: nv.data.beat, lane: nv.data.lane, kind: nv.data.hold ? 'hold' : 'note' });
      if (nv.data.hold) arr.push({ beat: nv.data.beat + nv.data.lengthBeats, lane: nv.data.lane, kind: 'hold-end' });
    }
    for (const p of g.pads) {
      const center = p.beat + g.rowStep * 0.5;
      if (center < g.startBeat - 0.001) continue;
      arr.push({ beat: center, lane: p.lane, kind: 'pad' });
      arr.push({ beat: center + g.jumpAir, lane: p.lane, kind: 'land' });
    }
    arr.sort((a, b) => a.beat - b.beat);
    for (const t of arr) {
      const last = g.autoTargets[g.autoTargets.length - 1];
      if (!last || Math.abs(last.beat - t.beat) > 0.0005 || last.lane !== t.lane) g.autoTargets.push(t);
    }
    g.autoTargetIndex = 0;
  }

  function startAudioNow(g) {
    g.audioReady = true; g.audioStarted = true;
    if (!g.useSong || !g.audio) return;
    try {
      g.audio.currentTime = g.startSec;
      const p = g.audio.play();
      if (p && p.then) p.then(() => {
        try { if (Math.abs(g.audio.currentTime - g.startSec) > 1.2) g.audio.currentTime = g.startSec; } catch (e) {}
      }).catch(() => {});
    } catch (e) { /* audio blocked, timeline falls back to dt */ }
  }

  function renderHud(g) {
    const c = g.chart, accent = diffAccent(c);
    screenEl.innerHTML = `<div class="hud-root">
      <div class="hud-top-shade"></div>
      <div class="hud-time" id="hudTime" style="left:34px;right:auto;top:20px;width:480px;text-align:left;font-size:40px;font-weight:700;line-height:52px;text-shadow:0 3px 0 rgba(0,0,0,.45)">00:00 / ${fmtTime(c.lengthBeats * g.spb)}</div>
      <div class="hud-identity" style="left:32px;top:auto;bottom:28px;width:430px;height:68px;border-radius:18px;background:rgba(7,12,34,.55)"><img class="portrait" src="${ART}fish_portrait.png" alt="" style="width:52px;height:52px;margin-left:12px"><div class="hi-title" style="left:76px;top:4px;width:340px;height:32px;font-size:25px;line-height:32px">${esc(c.title)}</div><div class="hi-meta" style="left:77px;top:35px;font-size:17px;line-height:24px">${esc(c.difficulty)} &nbsp;·&nbsp; ${Math.round(c.bpm)} BPM &nbsp;·&nbsp; ${esc(c.subtitle)}</div></div>
      <div class="hud-score" style="left:auto;right:28px;top:16px;width:360px;height:98px;text-align:right"><div class="sl" style="left:auto;right:20px;width:auto;top:8px;font-size:16px">S C O R E</div><div class="sv" id="hudScore" style="left:auto;right:20px;width:auto;top:24px;font-size:50px;line-height:62px">0</div></div>
      <div class="hud-combo" id="hudCombo"><div class="cn" id="hudComboNum">0</div><div class="cl" id="hudComboLbl" style="color:${accent}">C O M B O</div></div>
      <div class="hud-acc" id="hudAcc" style="right:36px;top:118px;width:340px;text-align:right;font-size:22px">ACC 0.00%</div>
      <div class="hud-progress" style="right:34px;top:152px;width:340px;height:11px;background:${hexA(accent, 0.14)};border-color:${hexA(accent, 0.55)}"><div class="fill" id="hudFill" style="background:${accent}"></div></div>
      <div class="hud-pausehint" style="right:36px;bottom:70px;top:auto;width:340px;text-align:right;font-size:17px">ESC / P &nbsp;暂停</div>
      <div class="hud-counters" id="hudCounters"></div>
      <div class="judge-pop" id="judgePop"><div class="jw" id="judgeWord">PERFECT</div><div class="jp" id="judgePoints"></div></div>
      <div class="countdown-pop" id="countdownPop">3</div>
      <div class="miss-flash" id="missFlash"></div>
    </div>`;
    hudCache = {};
    if (!g.running) updateHud(g);
  }

  function updateHud(g) {
    const c = g.chart, accent = diffAccent(c);
    const scoreEl = $('#hudScore'); if (!scoreEl) return;
    if (hudCache.score !== g.score) { hudCache.score = g.score; scoreEl.textContent = fmtNum(g.score); }
    if (hudCache.combo !== g.combo) {
      hudCache.combo = g.combo;
      $('#hudComboNum').textContent = g.combo;
      const comboEl = $('#hudCombo'), cn = $('#hudComboNum'), cl = $('#hudComboLbl');
      comboEl.style.opacity = g.combo > 0 ? '1' : '.42';
      if (g.combo >= 25) { cn.style.color = COL.pink; cl.style.color = COL.hotpink; }
      else if (g.combo >= 10) { cn.style.color = COL.gold; cl.style.color = COL.gold; }
      else { cn.style.color = COL.text; cl.style.color = accent; }
    }
    const liveAcc = liveAccOf(g);
    const judgedKey = g.perfect + ':' + g.great + ':' + g.good + ':' + g.bad + ':' + g.miss;
    if (hudCache.judged !== judgedKey) {
      hudCache.judged = judgedKey;
      const accEl = $('#hudAcc'); accEl.textContent = 'ACC ' + pct(liveAcc) + '  ·  连击分 ' + Math.round(COMBO_SCORE_MAX * g.maxCombo / Math.max(1, g.totalNotes)); accEl.style.color = liveAcc < 0.7 ? COL.hotpink : COL.muted;
    }
    const prog = clamp((g.beat - g.startBeat) / Math.max(0.1, g.lengthBeats - g.startBeat), 0, 1);
    if (hudCache.prog !== Math.round(prog * 1000)) {
      hudCache.prog = Math.round(prog * 1000);
      const fill = $('#hudFill'); if (fill) fill.style.width = (prog * 100) + '%';
    }
    const total = c.lengthBeats * g.spb, cur = clamp(g.beat * g.spb, 0, total);
    const tSec = Math.floor(cur * 10);
    if (hudCache.time !== tSec) { hudCache.time = tSec; const te = $('#hudTime'); if (te) te.textContent = fmtTime(cur) + ' / ' + fmtTime(total); }
    if (hudCache.p !== g.perfect || hudCache.gr !== g.great || hudCache.go !== g.good || hudCache.ba !== g.bad || hudCache.m !== g.miss) {
      hudCache.p = g.perfect; hudCache.gr = g.great; hudCache.go = g.good; hudCache.ba = g.bad; hudCache.m = g.miss;
      const el = $('#hudCounters'); if (el) el.innerHTML = `<span style="color:${COL.gold}">PERFECT ${g.perfect}</span>&nbsp;&nbsp;<span style="color:${COL.cyan}">GREAT ${g.great}</span>&nbsp;&nbsp;<span style="color:#C9D6FF">GOOD ${g.good}</span>&nbsp;&nbsp;<span style="color:#FFB86B">BAD ${g.bad}</span>&nbsp;&nbsp;<span style="color:#FF6D88">MISS ${g.miss}</span>`;
    }
  }

  function playPop(el) { if (!el) return; el.classList.remove('play'); void el.offsetWidth; el.classList.add('play'); }

  function showJudgement(g, kind) {
    const pop = $('#judgePop'); if (!pop) return;
    const word = $('#judgeWord'), pts = $('#judgePoints');
    let text, color, fs, sub;
    if (kind === 'perfect') { text = 'PERFECT'; color = COL.gold; fs = 78; sub = '100%  ·  COMBO ' + g.combo; }
    else if (kind === 'great') { text = 'GREAT'; color = COL.cyan; fs = 74; sub = '80%  ·  COMBO ' + g.combo; }
    else if (kind === 'good') { text = 'GOOD'; color = '#DDE7FF'; fs = 68; sub = '65%  ·  COMBO ' + g.combo; }
    else if (kind === 'bad') { text = 'BAD'; color = '#FFB86B'; fs = 68; sub = '0%  ·  连击中断'; }
    else if (kind === 'hold') { text = 'HOLD'; color = COL.cyan; fs = 68; sub = '长按保持 · 不要松手或移开'; }
    else { text = 'MISS'; color = '#FF6D88'; fs = 68; sub = '连击中断 · 继续向前'; }
    word.textContent = text; word.style.color = color; word.style.fontSize = fs + 'px';
    pts.textContent = sub; pts.style.color = (kind === 'miss' || kind === 'bad') ? '#BFCBEA' : '#F6FAFF';
    playPop(pop);
    if (kind === 'miss' || kind === 'bad') playPop($('#missFlash'));
  }
  function showCountdown(g, label) {
    const c = $('#countdownPop'); if (!c) return;
    c.textContent = label; c.style.color = label === 'GO!' ? COL.gold : COL.text;
    c.style.fontSize = (label === 'GO!' ? 210 : 240) + 'px';
    playPop(c);
  }

  function startGame(chart, opts) {
    opts = opts || {};
    unlockAudio();
    stopGameAudio();
    closeOverlaysSilently();
    const g = createGame(chart, opts);
    app.game = g; app.state = 'playing'; hudCache = {};
    if (opts.isTest && app.editor) app.editor.editorVisible = false;
    resetMoveKeys();
    renderHud(g);
    applyAudioSettings();
    if (g.running) startAudioNow(g);
    updateHud(g);
  }

  function advanceClock(g, dt) {
    if (g.audio && g.useSong && g.audioReady && !g.audio.paused && g.audio.readyState >= 2) {
      const t = g.audio.currentTime - g.startSec;
      if (t > g.runTime - 0.35 && t < g.runTime + 0.75) g.runTime = t; else g.runTime += dt;
    } else {
      g.runTime += dt;
    }
    g.chartTime = g.startSec + g.runTime;
    g.beat = g.chartTime / g.spb;
  }

  function spawnShatter(g, x, y, z, color, kind) {
    const col = kind === 'bad' ? '#AEB7D6' : (color === 0 ? COL.cyan : COL.red);
    // 光剑砍中后：晶石裂为 9 片带旋转的碎晶，向外飞散并淡出（约 0.5 秒后消失）
    for (let i = 0; i < 9; i++) {
      const a = Math.random() * Math.PI * 2, sp = 2.4 + Math.random() * 5.5;
      g.shards.push({ x, y, z, vx: Math.cos(a) * sp, vy: 1.8 + Math.random() * 5.2, vz: (Math.random() - 0.2) * 3.2, rot: Math.random() * 6.28, vr: (Math.random() - 0.5) * 15, life: 0.34 + Math.random() * 0.22, maxLife: 0.56, size: 0.14 + Math.random() * 0.16, color: i % 4 === 0 ? '#FFFFFF' : col });
    }
  }
  function triggerSlash(g, side, x, y, z, strength) {
    g.slashes.push({ x, y, z, side, t: 0, dur: 0.23, strength: strength || 1 });
    if (g.slashes.length > 24) g.slashes.shift();
  }
  function spawnMissParticles(g, x, y, z) {
    for (let i = 0; i < 5; i++) g.particles.push({ x, y, z, vx: (Math.random() - 0.5) * 2, vy: Math.random() * 1.2 - 0.5, vz: 0, life: 0.28, maxLife: 0.28, size: 0.11, color: '#9AA8C7' });
  }
  function spawnPadParticles(g, x, y, z) {
    for (let i = 0; i < 12; i++) g.particles.push({ x: x + (Math.random() - 0.5) * 1.2, y: y + 0.1, z, vx: (Math.random() - 0.5) * 1.4, vy: 5 + Math.random() * 5, vz: 0, life: 0.45 + Math.random() * 0.2, maxLife: 0.62, size: 0.1, color: COL.gold });
  }
  function spawnConfetti(g) {
    const cols = [COL.cyan, COL.pink, COL.gold, '#6F8CFF', '#FFFFFF'];
    for (let i = 0; i < 72; i++) {
      const a = Math.random() * Math.PI * 2, sp = 2 + Math.random() * 8;
      g.particles.push({ x: g.playerX + (Math.random() - 0.5) * 5, y: 1 + Math.random() * 3, z: g.z + 1 + Math.random() * 2, vx: Math.cos(a) * sp, vy: 3 + Math.random() * 7, vz: (Math.random() - 0.5) * 2, life: 1.1 + Math.random() * 0.8, maxLife: 1.6, size: 0.1 + Math.random() * 0.12, color: cols[i % cols.length] });
    }
  }

  function registerJudgement(g, kind) {
    if (kind === 'perfect') g.perfect++;
    else if (kind === 'great') g.great++;
    else if (kind === 'good') g.good++;
    else if (kind === 'bad') g.bad++;
    else g.miss++;
    if (TIER_WEIGHT[kind] > 0) { g.combo++; if (g.combo > g.maxCombo) g.maxCombo = g.combo; }
    else g.combo = 0;
    g.score = computeScore(g);
  }
  function judgeCandidate(g, nv, judgeNow, color) {
    if (nv.state !== 'pending') return null;
    if (nv.data.hold && g.hold) return null;
    const airOk = nv.data.hold || nv.data.height < 1.9 || (g.inAir && g.playerY > 0.22);
    if (!airOk) return null;
    const dx = Math.abs(g.playerX - laneX(nv.data.lane));
    if (dx > LANE_W * 0.5 + LANE_W / 3 + 0.0001) return null;
    const dt = judgeNow - nv.data.beat * g.spb, adt = Math.abs(dt);
    const w = judgeWindowsAt(dx);
    let ti = adt <= w[0] ? 0 : adt <= w[1] ? 1 : adt <= w[2] ? 2 : adt <= w[3] ? 3 : -1;
    if (ti < 0) return null;
    const wrongColor = nv.data.color !== color;
    if (wrongColor) ti = Math.min(3, ti + 1); // 错色：判定降一级（bad 仍为 bad）
    return { kind: TIERS[ti], absDt: adt, dt, dx, wrongColor, positional: dx > LANE_W * 0.5 + 0.0001 };
  }
  function hitNote(g, nv, kind) {
    if (nv.state !== 'pending') return;
    nv.state = 'hit'; nv.stateTime = g.stageTime; nv.kind = kind;
    registerJudgement(g, kind);
    spawnShatter(g, laneX(nv.data.lane), nv.data.height, g.zOfBeat(nv.data.beat), nv.data.color, kind);
    playSfx(kind === 'perfect' ? 'sfx_hit_perfect' : (kind === 'great' ? 'sfx_hit_great' : (kind === 'good' ? 'sfx_hit_good' : 'sfx_miss')), kind === 'bad' ? 0.6 : 0.82);
    showJudgement(g, kind);
  }
  function missNote(g, nv) {
    if (nv.state !== 'pending') return;
    nv.state = 'missed'; nv.stateTime = g.stageTime;
    registerJudgement(g, 'miss');
    spawnMissParticles(g, laneX(nv.data.lane), nv.data.height, g.zOfBeat(nv.data.beat));
    playSfx('sfx_miss', 0.7);
    showJudgement(g, 'miss');
  }
  function startHold(g, nv, cand, color) {
    if (g.hold) return;
    nv.state = 'holding'; nv.holdSide = color; nv.holdKind = cand.kind; nv.holdStart = g.stageTime;
    g.hold = { nv, side: color, kind: cand.kind, endBeat: nv.data.beat + nv.data.lengthBeats, slashNext: g.stageTime + 0.19 };
    const x = laneX(nv.data.lane), z = g.zOfBeat(nv.data.beat);
    triggerSlash(g, color, x, nv.data.height, z, 1.05);
    playSfx(color === 0 ? 'sfx_slash_blue' : 'sfx_slash_red', 0.62);
    showJudgement(g, 'hold');
  }
  function failHold(g) {
    const h = g.hold; if (!h) return; g.hold = null;
    const nv = h.nv; if (nv.state === 'holding') { nv.state = 'missed'; nv.stateTime = g.stageTime; }
    registerJudgement(g, 'miss');
    spawnMissParticles(g, laneX(nv.data.lane), nv.data.height, g.zOfBeat(nv.data.beat));
    playSfx('sfx_miss', 0.72);
    showJudgement(g, 'miss');
  }
  function completeHold(g) {
    const h = g.hold; if (!h) return; g.hold = null;
    const nv = h.nv; if (nv.state !== 'holding') return;
    nv.state = 'hit'; nv.stateTime = g.stageTime; nv.kind = h.kind;
    registerJudgement(g, h.kind);
    spawnShatter(g, laneX(nv.data.lane), nv.data.height, g.zOfBeat(h.endBeat), nv.data.color, h.kind);
    playSfx(h.kind === 'perfect' ? 'sfx_hit_perfect' : (h.kind === 'great' ? 'sfx_hit_great' : (h.kind === 'good' ? 'sfx_hit_good' : 'sfx_miss')), h.kind === 'bad' ? 0.6 : 0.82);
    showJudgement(g, h.kind);
  }
  function handleHand(g, color) {
    if (!g || g.finished || g.falling || !g.running) return;
    g.attack[color] = 0; g.trails[color].length = 0;
    playSfx(color === 0 ? 'sfx_slash_blue' : 'sfx_slash_red', 0.55);
    const judgeNow = g.chartTime - app.settings.offsetMs * 0.001;
    let best = null;
    for (const nv of g.notes) {
      const cand = judgeCandidate(g, nv, judgeNow, color); if (!cand) continue;
      const k1 = cand.wrongColor ? 1 : 0, k0 = best ? (best.c.wrongColor ? 1 : 0) : 9;
      if (!best || k1 < k0 || (k1 === k0 && (cand.absDt < best.c.absDt - 1e-5 || (Math.abs(cand.absDt - best.c.absDt) <= 1e-5 && cand.dx < best.c.dx)))) best = { nv, c: cand };
    }
    if (best) {
      if (best.nv.data.hold) startHold(g, best.nv, best.c, color);
      else hitNote(g, best.nv, best.c.kind);
      triggerSlash(g, color, laneX(best.nv.data.lane), best.nv.data.height, g.zOfBeat(best.nv.data.beat), best.c.kind === 'perfect' ? 1.2 : 1.0);
    } else {
      triggerSlash(g, color, g.playerX + (color === 0 ? -0.35 : 0.35), 0.7 + g.playerY, g.z + 2.0, 0.7);
    }
  }

  function beginJump(g, centerBeat) {
    g.inAir = true; g.jumpStartBeat = centerBeat; g.jumpEndBeat = centerBeat + g.jumpAir; g.playerY = 0;
    triggerSlash(g, 0, g.playerX, 0.9, g.z + 1.4, 0.8);
    playSfx('sfx_jump', 0.82);
    spawnPadParticles(g, g.playerX, 0.06, g.z);
  }
  function beginFall(g, reason) {
    if (g.falling || g.finished) return;
    if (g.hold) failHold(g);
    g.falling = true; g.failedReason = reason; g.fallTime = 0; g.fallV = g.inAir ? -1.5 : -1.0; g.fallVx = 0; g.inAir = false;
    playSfx('sfx_fall', 0.9);
    const cp = $('#countdownPop'); if (cp) cp.classList.remove('play');
  }
  function beginFinish(g) {
    if (g.finished || g.falling) return;
    g.finished = true; g.finishedAt = g.stageTime; g.finishDelay = g.isTest ? 0.35 : 0.65; g.resultShown = false;
    playSfx('sfx_start', 0.8); spawnConfetti(g);
    g.pendingResult = buildResult(g, true, false, '');
  }
  function buildResult(g, finished, failed, reason) {
    const acc = gameAcc(g);
    const score = computeScore(g);
    let rank = 'D';
    if (failed) rank = 'F';
    else if (acc >= 0.95) rank = 'S'; else if (acc >= 0.88) rank = 'A'; else if (acc >= 0.78) rank = 'B'; else if (acc >= 0.62) rank = 'C';
    const res = { chart: deepCopy(g.chart), chartId: g.chart.id, failed, finished, isTest: g.isTest, failReason: reason, score, accuracy: acc,
      maxCombo: g.maxCombo, perfect: g.perfect, great: g.great, good: g.good, bad: g.bad, miss: g.miss, totalNotes: g.totalNotes,
      fullCombo: finished && g.maxCombo === g.totalNotes && g.miss === 0 && g.bad === 0, rank, newBest: false };
    if (!failed && !g.isTest) res.newBest = recordBest(g.chart.id, res);
    return res;
  }
  function completeRun(g) {
    if (g.isTest && app.editor) {
      app.result = g.pendingResult; app.lastResult = g.pendingResult; app.state = 'result';
    } else {
      app.result = g.pendingResult; app.lastResult = g.pendingResult; app.state = 'result';
      if (g.audio) { try { g.audio.pause(); } catch (e) {} }
    }
    resetMoveKeys(); mouseHeld.left = mouseHeld.right = false;
    closeOverlaysSilently();
    renderResultScreen(g.pendingResult);
  }

  function updateCamera(g, dt) {
    const km = g.runMul || 1;
    let tx, ty, tz, lx, ly, lz, fov;
    if (!g.running) {
      tx = g.playerX * 0.36 + Math.sin(g.stageTime * 0.45) * 0.8; ty = 6.45 + Math.sin(g.stageTime * 0.6) * 0.18; tz = g.z - 8.25 * km;
      lx = tx; ly = 1.52; lz = g.z + 7.2 * km; fov = 55.5;
    } else {
      tx = g.playerX * 0.42; ty = 6.95 + g.playerY * 0.22; tz = g.z - 8.7 * km; lx = tx; ly = 1.32 + g.playerY * 0.28; lz = g.z + 8.0 * km;
      fov = 57 + clamp((g.speed * km - 7) * 1.18, -1, 3.8) + (g.inAir ? 1.1 : 0) + Math.min(g.combo, 40) * 0.025 + (g.finished ? 2.2 : 0) - (g.falling ? 3.0 : 0);
    }
    const k = 1 - Math.exp(-dt * 7.5);
    g.camPos[0] = lerp(g.camPos[0], tx, k); g.camPos[1] = lerp(g.camPos[1], ty, k * 0.8); g.camPos[2] = lerp(g.camPos[2], tz, 1 - Math.exp(-dt * 16));
    g.camLook[0] = lerp(g.camLook[0], lx, k); g.camLook[1] = lerp(g.camLook[1], ly, k * 0.85); g.camLook[2] = lerp(g.camLook[2], lz, k);
    g.camFov = lerp(g.camFov, fov, 1 - Math.exp(-dt * 4.5));
    // 画面不抖动：相机始终只做平滑跟随，不叠加任何 shake 偏移。
    g.drawCamPos = g.camPos.slice();
    g.drawCamLook = g.camLook;
  }

  function updateGame(g, dt) {
    if (g.running) g.stageTime += dt; // 倒计时期间场景时间冻结：画面完全静止，只有倒计时数字在动
    // particle physics
    for (let i = g.particles.length - 1; i >= 0; i--) {
      const p = g.particles[i]; p.life -= dt; if (p.life <= 0) { g.particles.splice(i, 1); continue; }
      p.vy -= 7.5 * dt; p.x += p.vx * dt; p.y += p.vy * dt; p.z += p.vz * dt;
    }
    for (let i = g.shards.length - 1; i >= 0; i--) {
      const s = g.shards[i]; s.life -= dt; if (s.life <= 0) { g.shards.splice(i, 1); continue; }
      s.vy -= 10.5 * dt; s.x += s.vx * dt; s.y += s.vy * dt; s.z += s.vz * dt; s.rot += s.vr * dt;
      if (s.y < 0.04) { s.y = 0.04; s.vy = Math.abs(s.vy) * 0.32; s.vx *= 0.72; s.vz *= 0.72; }
    }
    for (let i = g.slashes.length - 1; i >= 0; i--) { g.slashes[i].t += dt; if (g.slashes[i].t >= g.slashes[i].dur) g.slashes.splice(i, 1); }
    g.attack[0] = g.attack[0] >= 0 ? g.attack[0] + dt : -1; if (g.attack[0] > 0.23) g.attack[0] = -1;
    g.attack[1] = g.attack[1] >= 0 ? g.attack[1] + dt : -1; if (g.attack[1] > 0.23) g.attack[1] = -1;
    if (g.audio) g.audio.volume = clamp(app.settings.master * app.settings.music * (g.falling ? Math.max(0.15, 0.8 - g.fallTime) : 0.92), 0, 1);

    if (!g.running) {
      // 倒计时：世界/角色/相机全部静止，不跑时钟、不摆动镜头；只消耗倒计时数字。
      g.countdownLeft = Math.max(0, (g.countdownLeft || 0) - dt);
      const remaining = g.countdownLeft / g.spb;
      if (remaining > 0) {
        const phase = clamp(Math.floor(remaining - 0.0001), 0, 3);
        if (phase !== g.countdownLast) {
          g.countdownLast = phase;
          showCountdown(g, phase === 0 ? 'GO!' : String(phase));
          playSfx(phase === 0 ? 'sfx_start' : 'sfx_count', phase === 0 ? 0.7 : 0.62);
        }
      }
      if (g.countdownLeft <= 0) {
        g.countdownLeft = 0; g.runTime = 0; g.chartTime = g.startSec; g.beat = g.startBeat; g.prevBeat = g.startBeat; g.z = g.zOfBeat(g.beat); g.running = true; g.introY = 0; startAudioNow(g);
      }
      return;
    }
    if (g.finished) {
      g.finishDelay -= dt;
      if (g.finishDelay <= 0 && !g.resultShown) { g.resultShown = true; completeRun(g); return; }
      updateCamera(g, dt);
      return;
    }
    if (g.falling) {
      g.fallTime += dt; g.fallV -= 25 * dt; g.playerY += g.fallV * dt;
      if (g.fallVx) { g.playerX += g.fallVx * dt; g.fallVx *= (1 + dt * 2.2); }
      if (g.audio) { g.audio.playbackRate = clamp(1 - g.fallTime * 0.55, 0.55, 1); }
      updateCamera(g, dt);
      if (g.fallTime >= 0.92 && !g.resultShown) { g.resultShown = true; g.pendingResult = buildResult(g, false, true, g.failedReason); completeRun(g); }
      return;
    }

    advanceClock(g, dt);
    g.beat = g.chartTime / g.spb; g.z = g.zOfBeat(g.beat);
    if (g.audioMode === 'metro') {
      const curInt = Math.floor(g.beat + 1e-7);
      while (g.metronomeLast < curInt && g.metronomeLast < g.startBeat + g.lengthBeats + 2) {
        g.metronomeLast++;
        if (g.metronomeLast > g.startBeat - 0.001) tickMetronome(g.metronomeLast % 4 === 0);
      }
    }
    // lateral motion
    const moveSpeed = BASE_MOVE * app.settings.sensitivity;
    if (g.autoplay) {
      while (g.autoTargetIndex < g.autoTargets.length && g.autoTargets[g.autoTargetIndex].beat < g.beat - 0.02) g.autoTargetIndex++;
      const desiredX = g.autoTargetIndex < g.autoTargets.length ? laneX(g.autoTargets[g.autoTargetIndex].lane) : laneX(CENTER_LANE);
      const d = desiredX - g.playerX, step = moveSpeed * dt;
      g.playerX += Math.abs(d) <= step ? d : Math.sign(d) * step;
    } else if (Number(app.settings.controlMode) === 1) {
      // mode B: relative horizontal mouse motion drives the runner
      const md = mouseMoveAcc; mouseMoveAcc = 0;
      g.playerX = clamp(g.playerX + md * 0.01 * app.settings.sensitivity, laneX(laneMinOf(g.chart)) - LANE_W * 1.15, laneX(laneMaxOf(g.chart)) + LANE_W * 1.15);
    } else {
      let axis = 0; if (keysDown.right) axis += 1; if (keysDown.left) axis -= 1;
      g.playerX = clamp(g.playerX + axis * moveSpeed * dt, laneX(laneMinOf(g.chart)) - LANE_W * 1.15, laneX(laneMaxOf(g.chart)) + LANE_W * 1.15);
    }
    let nl = nearestLane(g.playerX, g.chart);

    // jump pads: trigger when crossing the row centre
    if (!g.inAir) {
      for (let i = 0; i < g.pads.length; i++) {
        if (g.triggeredPads.has(i)) continue;
        const p = g.pads[i], center = p.beat + g.rowStep * 0.5;
        if (g.prevBeat < center - 0.0001 && g.beat >= center - 0.0001 && nl === p.lane && Math.abs(g.playerX - laneX(p.lane)) <= LANE_W * 0.52) {
          g.triggeredPads.add(i); beginJump(g, center);
        }
      }
    }
    g.prevBeat = g.beat;

    // jump arc / landing
    if (g.inAir) {
      const u = clamp((g.beat - g.jumpStartBeat) / (g.jumpEndBeat - g.jumpStartBeat), 0, 1);
      g.playerY = JUMP_HEIGHT * 4 * u * (1 - u);
      if (g.beat >= g.jumpEndBeat - 0.0001) {
        g.inAir = false; g.playerY = 0;
        playSfx('sfx_land', 0.65);
        if (isOutOfTrackX(g.playerX, g.chart)) { beginFall(g, '落在虚空之中'); g.fallVx = (g.playerX > laneX(CENTER_LANE) ? 1 : -1) * 3.1; }
        else if (!hasTile(g.chart, rowOfBeat(g.chart, g.beat), nearestLane(g.playerX, g.chart))) beginFall(g, '落在虚空之中');
      }
    } else g.playerY = 0;

    // autoplay hits
    const judgeNow = g.chartTime - app.settings.offsetMs * 0.001;
    if (g.autoplay) {
      for (const nv of g.notes) {
        if (nv.state !== 'pending') continue;
        const nt = nv.data.beat * g.spb;
        if (judgeNow >= nt - 0.006 && judgeNow <= nt + BAD + 0.012) {
          if (nv.data.hold) {
            if (!g.hold && Math.abs(g.playerX - laneX(nv.data.lane)) <= LANE_W * 0.55 + 0.01) handleHand(g, nv.data.color);
          } else {
            const cand = judgeCandidate(g, nv, judgeNow, nv.data.color);
            if (cand) hitNote(g, nv, cand.kind);
          }
        }
      }
    }
    // 长条维护：必须保持按下起始的那只手，且不能离开对应格（最多到相邻格内侧 1/3）；否则 MISS。
    if (g.hold) {
      const h = g.hold, hv = h.nv;
      const down = g.autoplay ? true : (h.side === 0 ? !!g.mouseHeld.left : !!g.mouseHeld.right);
      const dxh = Math.abs(g.playerX - laneX(hv.data.lane));
      if (!down) failHold(g);
      else if (dxh > LANE_W * 0.5 + LANE_W / 3 + 0.0001) failHold(g);
      else if (judgeNow >= h.endBeat * g.spb - 0.001) completeHold(g);
      else if (g.stageTime >= h.slashNext) {
        h.slashNext = g.stageTime + 0.19;
        g.attack[h.side] = 0; g.trails[h.side].length = 0;
        triggerSlash(g, h.side, laneX(hv.data.lane), hv.data.height, g.zOfBeat(hv.data.beat), 0.86);
        playSfx(h.side === 0 ? 'sfx_slash_blue' : 'sfx_slash_red', 0.30);
      }
    }

    // ground support
    if (!g.inAir && !g.falling) {
      const row = rowOfBeat(g.chart, g.beat);
      if (isOutOfTrackX(g.playerX, g.chart)) { beginFall(g, '滑出光轨边缘，坠入虚空'); g.fallVx = (g.playerX > laneX(CENTER_LANE) ? 1 : -1) * 3.4; }
      else if (row >= 0 && !hasTile(g.chart, row, nl)) beginFall(g, '踩空，坠入虚空');
    }

    // FX trigger times (visual only)
    const startRow = Math.floor(g.beat / g.rowStep + 0.0001);
    for (let r = startRow; r >= Math.max(0, startRow - 8); r--) {
      const row = g.chart.rows[r]; if (!row) continue;
      const fx = fxAt(g.chart, r);
      for (let lane = laneMinOf(g.chart); lane <= laneMaxOf(g.chart); lane++) {
        const k = fx[lane]; if (k !== 'D' && k !== 'U') continue;
        const key = r * 11 + lane; if (g.fxTime.has(key)) continue;
        const trigBeat = r * g.rowStep + (k === 'D' ? 0.76 : 0.55) * g.rowStep;
        if (g.beat >= trigBeat) g.fxTime.set(key, g.stageTime);
      }
    }
    // misses
    if (!g.falling) {
      for (const nv of g.notes) if (nv.state === 'pending' && judgeNow > nv.data.beat * g.spb + BAD) missNote(g, nv);
    }
    if (!g.falling && g.beat >= g.lengthBeats && !g.finished) beginFinish(g);
    updateCamera(g, dt);
  }

  // =====================================================================
  // Pause and result
  // =====================================================================
  function pauseGame() {
    const g = app.game; if (!g || app.state !== 'playing' || g.finished || g.falling) return;
    app.state = 'paused'; if (g.audio) { try { g.audio.pause(); } catch (e) {} }
    resetMoveKeys();
    const acc = gameAcc(g);
    const accent = g.isTest ? COL.hotpink : diffAccent(g.chart), test = g.isTest;
    const stat = (cx, label, val) => `<div class="mini-stat" style="left:${390 + cx - 110}px;top:162px;border-color:${hexA(accent, .55)}"><div class="l">${label}</div><div class="v">${val}</div></div>`;
    const buttons = [];
    const centerYTop = (cy, h) => 417 - cy - h / 2;
    buttons.push(btnHtml(test ? '继续试玩' : '继续演奏', 60, centerYTop(96, 72), 660, 72, 'resume', null, 'primary', 30));
    buttons.push(btnHtml(test ? '重新开始试玩' : '重新开始', 60, centerYTop(10, 68), 660, 68, 'retry', null, '', 27));
    buttons.push(btnHtml('设置', 60, centerYTop(-72, 64), 660, 64, 'pauseSettings', null, 'ghost', 26));
    if (test) {
      buttons.push(btnHtml('返回制谱器', 60, centerYTop(-150, 68), 660, 68, 'backEditor', null, 'cyan', 27));
      buttons.push(btnHtml('回到主菜单', 60, centerYTop(-232, 60), 660, 60, 'pauseMenu', null, 'ghost', 24));
    } else {
      buttons.push(btnHtml('返回曲目选择', 60, centerYTop(-150, 64), 660, 64, 'pauseSongs', null, 'ghost', 26));
      buttons.push(btnHtml('回到主菜单', 60, centerYTop(-226, 60), 660, 60, 'pauseMenu', null, 'ghost', 24));
    }
    overlayEl.innerHTML = `<div class="backdrop" style="background:rgba(3,5,16,.72)"></div>
      <div class="modal" style="width:780px;height:834px">
        <div class="ab bold" style="left:0;top:32px;width:780px;font-size:50px;line-height:68px;text-align:center">${test ? '试玩暂停' : '暂 停'}</div>
        <div class="ab mono" style="left:0;top:116px;width:780px;height:34px;font-size:22px;text-align:center;color:${accent}">${test ? 'CHART LAB PLAYTEST &nbsp; · &nbsp; ' : 'PAUSED &nbsp; · &nbsp; '}${esc(g.chart.title)}</div>
        ${stat(-228, '得分&nbsp; SCORE', fmtNum(g.score))}${stat(0, '准确率&nbsp; ACC', (acc * 100).toFixed(1) + '%')}${stat(228, '连击&nbsp; COMBO', g.combo)}
        ${buttons.join('')}
        <div class="ab dim" style="left:0;top:784px;width:780px;height:28px;font-size:19px;text-align:center">ESC 继续&nbsp;&nbsp; · &nbsp;&nbsp;R 重新开始</div>
      </div>`;
  }
  function resumeGame() {
    if (app.state === 'settings' || app.state === 'howto') { closeOverlayAndReturn(); return; }
    if (app.state !== 'paused' || !app.game) return;
    overlayEl.innerHTML = ''; app.state = 'playing';
    if (app.game.audio) { try { const p = app.game.audio.play(); if (p && p.catch) p.catch(() => {}); } catch (e) {} }
  }
  function closeOverlayOnly() {
    app.keyRebindSlot = -1;
    const ret = app.overlayReturn || 'menu'; overlayEl.innerHTML = ''; app.state = ret;
    if (ret === 'menu' || ret === 'songs') playPreview(selectedChart(), false);
  }
  function closeOverlayAndReturn() {
    app.keyRebindSlot = -1;
    const ret = app.overlayReturn || 'menu';
    overlayEl.innerHTML = '';
    if (ret === 'paused' && app.game) { app.state = 'playing'; pauseGame(); return; }
    app.state = ret;
    if (ret === 'menu' || ret === 'songs') playPreview(selectedChart(), false);
  }
  function retryRun() {
    const g = app.game; if (!g) return;
    const opts = { isTest: g.isTest, startBeat: g.startBeat, autoplay: g.autoplay, skipCountdown: g.skipCountdown, dev: g.dev, noAudio: g.noAudio };
    startGame(deepCopy(g.chartSource), opts);
  }
  function returnToMenuFromRun() {
    stopGameAudio(); closeOverlaysSilently(); app.game = null;
    if (!app.state || app.state !== 'settings') app.editor = null;
    app.editor = null; renderMenu();
  }
  function leaveRunToSongs() {
    stopGameAudio(); closeOverlaysSilently(); app.game = null; app.editor = null; renderSongs();
  }
  function returnToSongsFromRun() { leaveRunToSongs(); }
  function returnToEditorFromRun() {
    stopGameAudio(); closeOverlaysSilently(); app.game = null;
    if (!app.editor) { renderMenu(); return; }
    app.state = 'editor'; app.editor.editorVisible = true; renderEditor();
  }

  function renderResultScreen(r) {
    app.state = 'result'; overlayEl.innerHTML = ''; resetMoveKeys();
    const accent = r.failed ? COL.red : diffAccent(r.chart);
    const rankCol = r.rank === 'S' ? COL.gold : r.rank === 'A' ? COL.cyan : r.rank === 'B' ? COL.violet : r.rank === 'C' ? COL.blue : r.rank === 'F' ? COL.red : COL.muted;
    const headline = r.failed ? '坠入虚空' : (r.fullCombo ? '全连通关！' : '演奏完成');
    const subline = r.failed ? (esc(r.failReason) + '。别灰心，再来一次，脚步会更稳。') : (r.fullCombo ? '没有一枚光块从刀尖溜走，这就是双刃的默契。' : '双刃已经记住了节拍，下一遍瞄准更高的准确率。');
    const kicker = r.failed ? 'RUN FAILED  /  本次演奏' : (r.isTest ? 'PLAYTEST COMPLETE  /  试玩完成' : 'STAGE CLEAR  /  演奏完成');
    const pill = r.isTest ? `<div class="pill" style="left:58px;top:714px;width:340px;height:36px;color:${COL.hotpink};background:${hexA(COL.hotpink, .2)};border-color:${hexA(COL.hotpink, .72)};font-size:18px">制谱工坊试玩 · 不计入最佳成绩</div>`
      : (r.newBest ? `<div class="pill" style="left:104px;top:712px;width:248px;height:38px;color:${COL.gold};background:${hexA(COL.gold, .2)};border-color:${hexA(COL.gold, .72)};font-size:20px">NEW BEST · 新纪录</div>`
        : (r.fullCombo ? `<div class="pill" style="left:104px;top:712px;width:248px;height:38px;color:${COL.cyan};background:${hexA(COL.cyan, .2)};border-color:${hexA(COL.cyan, .72)};font-size:20px">FULL COMBO · 全连</div>` : ''));
    const statTile = (x, y, val, label, color, w) => `<div class="stat-tile" style="left:${x}px;top:${y}px;width:${w || 314}px;height:90px;border-color:${hexA(color, .5)}"><div class="stv" style="color:${color}">${val}</div><div class="stl">${label}</div></div>`;
    const msg = r.failed ? `已命中 ${r.perfect + r.great + r.good} 枚光块 · 掉入虚空前连击 ${r.maxCombo} · 再试一次即可把落点记牢。`
      : (r.fullCombo ? (r.perfect === r.totalNotes ? `全连达成！${r.totalNotes} 枚光块全部 Perfect，双刃合一，无懈可击。` : `全连达成！${r.totalNotes} 枚光块全部命中。试着把 Perfect 比例再推高一点。`) : `命中 ${r.perfect + r.great + r.good} / ${r.totalNotes} 枚光块，其中 BAD ${r.bad}、MISS ${r.miss}。BAD 与 MISS 准确率记 0。`);
    const test = r.isTest;
    const buttons = test
      ? btnHtml('返回制谱器', 272, 756, 224, 68, 'resultEditor', null, 'primary', 26) + btnHtml('再试一次', 512, 756, 222, 68, 'resultRetry', null, '', 25) + btnHtml('主菜单', 758, 760, 200, 62, 'resultMenu', null, 'ghost', 23)
      : btnHtml('再来一次', 272, 756, 224, 68, 'resultRetry', null, 'primary', 27) + btnHtml('选择曲目', 512, 756, 222, 68, 'resultSongs', null, '', 26) + btnHtml('主菜单', 758, 760, 200, 62, 'resultMenu', null, 'ghost', 23);
    screenEl.innerHTML = `<div class="screen"><div class="backdrop" style="background:rgba(3,5,16,.88)"></div>
      <div class="modal pop-in" style="width:1200px;height:858px;border-color:${hexA(accent, .8)}">
        <div class="ab" style="left:-20px;top:95px;width:496px;height:496px;background:radial-gradient(circle, ${hexA(rankCol, .16)}, rgba(0,0,0,0) 66%);pointer-events:none"></div>
        <div class="ab" style="left:82px;top:205px;width:292px;height:292px;border-radius:50%;background:radial-gradient(circle at 42% 33%, ${hexA(rankCol, .30)}, rgba(7,12,30,.98) 64%);border:8px solid ${rankCol};box-shadow:0 0 60px ${hexA(rankCol, .22)}, inset 0 0 0 10px rgba(5,9,25,.72), inset 0 0 0 13px ${hexA(rankCol, .32)}"></div>
        <div class="ab mono bold" style="left:82px;top:215px;width:292px;height:272px;font-size:206px;line-height:270px;text-align:center;color:${rankCol};text-shadow:0 7px 0 rgba(0,0,0,.45)">${r.rank}</div>
        <div class="ab mono muted" style="left:58px;top:511px;width:340px;height:30px;font-size:20px;text-align:center">${r.failed ? '本次评级  /  RANK' : '评级  /  RANK'}</div>
        <div class="ab bold" style="left:38px;top:560px;width:380px;height:48px;font-size:34px;line-height:48px;text-align:center;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(r.chart.title)}</div>
        <div class="ab mono muted" style="left:38px;top:613px;width:380px;height:30px;font-size:18px;text-align:center;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(r.chart.subtitle)} &nbsp;·&nbsp; ${esc(r.chart.artist)}</div>
        <div class="pill" style="left:114px;top:656px;width:228px;height:38px;color:${accent};background:${hexA(accent, .2)};border-color:${hexA(accent, .72)};font-size:20px">${esc(r.chart.difficulty)} &nbsp;·&nbsp; ${Math.round(r.chart.bpm)} BPM</div>
        ${pill}
        <div class="modal-sep" style="left:420px;top:48px;width:2px;height:760px"></div>
        <div class="ab mono bold" style="left:470px;top:34px;width:660px;height:28px;font-size:19px;line-height:28px;color:${accent}">${kicker}</div>
        <div class="ab bold" style="left:468px;top:58px;width:600px;height:68px;font-size:50px;line-height:68px">${headline}</div>
        <div class="ab muted" style="left:470px;top:128px;width:680px;height:30px;font-size:21px;line-height:30px;color:${r.failed ? '#FFB8C6' : COL.muted}">${subline}</div>
        <div class="ab mono muted" style="left:470px;top:174px;width:480px;height:26px;font-size:18px;line-height:26px;letter-spacing:.08em">总 得 分 &nbsp; / &nbsp; S C O R E</div>
        <div class="ab mono bold" style="left:466px;top:190px;width:500px;height:98px;font-size:80px;line-height:98px;text-shadow:0 5px 0 rgba(0,0,0,.45)">${fmtNum(r.score)}</div>
        <div class="ab bold" style="right:40px;top:216px;width:300px;height:42px;font-size:28px;line-height:42px;text-align:right;color:${accent}">准确率&nbsp; ${(r.accuracy * 100).toFixed(2)}%</div>
        <div class="ab muted mono" style="right:40px;top:260px;width:300px;height:30px;font-size:21px;line-height:30px;text-align:right">最大连击&nbsp; ${r.maxCombo}</div>
        ${statTile(466, 318, r.perfect, 'PERFECT · 100%', COL.gold, 214)}
        ${statTile(692, 318, r.great, 'GREAT · 80%', COL.cyan, 214)}
        ${statTile(918, 318, r.good, 'GOOD · 65%', '#DDE7FF', 214)}
        ${statTile(466, 418, r.bad, 'BAD · 0%', '#FFB86B', 214)}
        ${statTile(692, 418, r.miss, 'MISS · 0%', '#FF6D88', 214)}
        ${statTile(918, 418, r.totalNotes, '音符总数 / NOTES', COL.muted, 214)}
        ${statTile(466, 518, r.maxCombo, '最大连击 / MAX COMBO', COL.muted, 330)}
        ${statTile(806, 518, Math.round(50000 * r.maxCombo / Math.max(1, r.totalNotes)) + ' / 50,000', '连击分 · 其余 950,000 为准度分', accent, 330)}
        <div class="ab" style="left:466px;top:656px;width:686px;height:66px;border-radius:16px;background:rgba(7,12,29,.8);border:1.5px solid ${hexA(accent, .55)}"></div>
        <div class="ab" style="left:484px;top:670px;width:650px;height:38px;font-size:21px;line-height:38px;color:#CDDBF7;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${msg}</div>
        ${buttons}
      </div>
    </div>`;
  }
  function devMockResult(failed) {
    const c = selectedChart(); const g = createGame(c, { isTest: false, startBeat: 0, skipCountdown: true, autoplay: false, noAudio: true });
    g.totalNotes = g.notes.length || 100; g.perfect = failed ? 23 : 121; g.great = failed ? 15 : 31; g.good = failed ? 8 : 10; g.bad = failed ? 4 : 2; g.miss = failed ? 52 : 4; g.maxCombo = failed ? 27 : 86; g.score = computeScore(g);
    const res = buildResult(g, !failed, failed, failed ? '踩空，坠入虚空' : ''); res.isTest = hasParam('test'); res.newBest = !failed && !res.isTest; res.fullCombo = false; res.rank = failed ? 'F' : (res.isTest ? 'A' : 'S');
    if (!failed) res.accuracy = res.rank === 'S' ? 0.962 : 0.891;
    app.result = res; renderResultScreen(res);
  }

  // =====================================================================
  // Gameplay keyboard / mouse
  // =====================================================================
  window.addEventListener('mousedown', (e) => {
    if (app.state !== 'playing' || !app.game) return;
    if (e.target && e.target.closest && e.target.closest('.modal')) return;
    if (Number(app.settings.controlMode) === 1) return; // mode B: mouse buttons never slash
    if (e.button === 0) { e.preventDefault(); app.game.mouseHeld.left = true; handleHand(app.game, 0); }
    else if (e.button === 2) { e.preventDefault(); app.game.mouseHeld.right = true; handleHand(app.game, 1); }
  });
  window.addEventListener('mouseup', (e) => {
    if (app.game && app.game.mouseHeld) {
      if (Number(app.settings.controlMode) === 1) return;
      if (e.button === 0) app.game.mouseHeld.left = false;
      else if (e.button === 2) app.game.mouseHeld.right = false;
    }
  });
  window.addEventListener('mousemove', (ev) => {
    if (app.state === 'playing' && app.game && Number(app.settings.controlMode) === 1) mouseMoveAcc += (ev.movementX || 0);
  });

  // =====================================================================
  // CHART LAB (built-in chart editor)
  // =====================================================================
  const ED_TOOLS = [
    ['◆ 蓝块\n左手 · 蓝刃', '蓝刃光块', '在格子中放置一枚蓝色光块，用鼠标左键斩击。', COL.cyan],
    ['◆ 红块\n右手 · 红刃', '红刃光块', '在格子中放置一枚红色光块，用鼠标右键斩击。', COL.red],
    ['◇ 双色和弦\n蓝 + 红', '双色和弦', '同一格内放置蓝红两枚光块，需要左右键一起挥动。', COL.hotpink],
    ['× 擦除\n清光块/跳板', '擦除', '左键清除该格的光块与跳板，地砖保持不变。', COL.muted],
    ['▲ 跳板\n腾空 2 拍', '跳板', '放置/移除跳板。会自动把落点（后 4 行）补成实心砖。', COL.gold],
    ['■ 实心砖\n保留地砖', '实心砖', '把该格变为实心砖，可正常站立。', COL.cyan],
    ['□ 虚空\n踩空失败', '虚空', '清空该格地砖并移除其上的光块与跳板；踩到即失败。', '#6C82BC'],
    ['↓ 掉落砖\n会坠入深渊', '掉落砖', '变成掉落砖：跑过之后会摇晃并坠入深渊。', COL.orange],
    ['↑ 飞天砖\n会升上星海', '飞天砖', '变成飞天砖：跑过之后会旋转升入星海。', COL.violet],
    ['▮ 蓝长条\n长按 · 1拍', '蓝色长条（HOLD）', '放置 1 拍长的蓝色长条：按住左键并留在该列直到尾端；松手或移开会 MISS。只记 1 个音符。', COL.cyan],
    ['▮ 红长条\n长按 · 1拍', '红色长条（HOLD）', '放置 1 拍长的红色长条：按住右键并留在该列直到尾端；松手或移开会 MISS。只记 1 个音符。', COL.red]
  ];
  const ED_ROW_HEIGHTS = [48, 54, 62, 72];

  function createBlankChart() {
    const c = { id: 'custom-' + Date.now().toString(36), title: '未命名曲目', subtitle: 'UNTITLED TRACK', artist: '我的原创谱面', difficulty: '自定义', difficultyKey: 'custom',
      colorHex: '#3EDCFF', audioName: '', description: '在制谱工坊里写下的全新光轨。', bpm: 120, sourceBpm: 120, lengthBeats: 64,
      rowStepBeats: 0.5, jumpAirBeats: 2, stars: 3, seed: 1, noteCount: 0, padCount: 0, rows: [], notes: [], pads: [], holds: [], leftExtra: 0, rightExtra: 0, format: 2, _builtin: false };
    ensureRows(c);
    return c;
  }
  function enterEditor(chart) {
    stopPreview(); stopGameAudio(); closeOverlaysSilently(); resetMoveKeys();
    let c;
    if (chart) { c = normalizeChart(deepCopy(chart)); c._builtin = !!chart._builtin; }
    else c = createBlankChart();
    ensureRows(c);
    app.game = null;
    app.editor = { chart: c, originalId: c.id, builtin: !!c._builtin, dirty: false, undo: [], tool: 0, playheadBeat: 0, viewRowStart: 0, zoomIndex: 2, rowH: 62, visibleRows: 14,
      previewing: false, previewMetro: false, previewStartBeat: 0, previewStartTime: 0, previewAudio: null, metroLast: 0, status: '选择笔刷，点击格子开始写谱；右键清除光块或跳板。', statusColor: COL.muted, editorVisible: true };
    app.editor.playheadBeat = 0;
    app.state = 'editor';
    recalcHeightsEditor(c); ensureGroundTilesEditor(c);
    renderEditor();
  }
  function recalcHeightsEditor(c) { for (const n of c.notes) n.height = noteHeightForBeat(c, n.beat); }
  function ensureGroundTilesEditor(c) {
    for (const n of c.notes) if (n.height < 1.9) { const r = rowOfBeat(c, n.beat); if (r >= 0 && r < c.rows.length) c.rows[r].mask |= (1 << n.lane); }
    for (const h of c.holds || []) {
      h.height = 1.32;
      const r0 = rowOfBeat(c, h.beat), r1 = rowOfBeat(c, h.beat + (h.lengthBeats || 1) - 0.0001);
      for (let r = Math.max(0, r0); r <= r1 && r < c.rows.length; r++) { c.rows[r].mask |= (1 << h.lane); edSetFx(r, h.lane, 'S'); }
    }
  }
  function edSetStatus(text, color) { const e = app.editor; if (!e) return; e.status = text; e.statusColor = color || COL.muted; const el = $('#edStatus'); if (el) { el.textContent = text; el.style.color = e.statusColor; } }
  function edAccent() { return diffAccent(app.editor.chart); }
  function edMaxViewStart() { const e = app.editor; return Math.max(0, e.chart.rows.length - e.visibleRows); }
  function edCenterY(cy, h) { return 417 - cy - h / 2; }

  function renderEditor() {
    const e = app.editor; if (!e) return;
    const c = e.chart, accent = edAccent();
    // stop any previous preview audio before rebuilding
    if (e.previewAudio) { try { e.previewAudio.pause(); } catch (err) {} e.previewAudio = null; }
    e.previewing = false;
    screenEl.innerHTML = `<div class="editor">
      <div class="ed-top">
        <div class="ab" style="left:24px;top:22px;width:6px;height:52px;border-radius:4px;background:${COL.cyan}"></div>
        <div class="ab bold" style="left:40px;top:12px;width:190px;height:44px;font-size:34px;line-height:44px">制谱工坊</div>
        <div class="ab mono" style="left:42px;top:56px;font-size:16px;letter-spacing:.12em;color:${COL.cyan}">C H A R T&nbsp;&nbsp; L A B</div>
        <button class="btn" style="left:228px;top:24px;width:42px;height:48px;font-size:30px;border-radius:14px" data-action="edPrevChart">‹</button>
        <div id="edNavTitle" class="ab bold" style="left:276px;top:23px;width:206px;height:50px;font-size:24px;line-height:50px;text-align:center;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(c.title)}</div>
        <button class="btn" style="left:488px;top:24px;width:42px;height:48px;font-size:30px;border-radius:14px" data-action="edNextChart">›</button>
        <div class="ab mono muted" style="left:550px;top:10px;font-size:14px;letter-spacing:.08em">B P M &nbsp;·&nbsp; 曲 速</div>
        <button class="btn ghost" style="left:550px;top:40px;width:46px;height:42px;font-size:19px;border-radius:12px" data-action="edBpm" data-arg="-5">−5</button>
        <button class="btn ghost" style="left:600px;top:40px;width:44px;height:42px;font-size:20px;border-radius:12px" data-action="edBpm" data-arg="-1">−1</button>
        <div id="edBpmVal" class="ab mono bold gold" style="left:646px;top:36px;width:66px;height:48px;font-size:31px;line-height:48px;text-align:center">${Math.round(c.bpm)}</div>
        <button class="btn ghost" style="left:714px;top:40px;width:44px;height:42px;font-size:20px;border-radius:12px" data-action="edBpm" data-arg="1">+1</button>
        <button class="btn ghost" style="left:762px;top:40px;width:46px;height:42px;font-size:19px;border-radius:12px" data-action="edBpm" data-arg="5">+5</button>
        <button id="edDiffBtn" class="btn" style="left:840px;top:26px;width:136px;height:46px;font-size:23px;border-radius:14px" data-action="edDiff">${esc(c.difficulty)}</button>
        <div id="edCountsTop" class="ab muted" style="left:994px;top:32px;width:200px;height:34px;line-height:34px;font-size:18px"></div>
        <button class="btn ghost" style="left:1200px;top:33px;width:78px;height:38px;font-size:16px;border-radius:11px" data-action="edExtendLeft" title="在左侧扩展一列，最多到左侧 3 列（总计最多 11 列）">左扩 ${leftExtraOf(c)}/3</button>
        <button class="btn ghost" style="left:1284px;top:33px;width:88px;height:38px;font-size:16px;border-radius:11px" data-action="edExtendRight" title="在右侧扩展一列，最多到右侧 3 列（总计最多 11 列）">右扩 ${rightExtraOf(c)}/3</button>
        <button class="btn ghost" style="left:1812px;top:26px;width:84px;height:46px;font-size:22px;border-radius:14px" data-action="edBack">返回</button>
        <button class="btn primary" style="left:1666px;top:24px;width:138px;height:48px;font-size:23px;border-radius:14px" data-action="edTest">▶ 试玩&nbsp; F5</button>
        <button class="btn" style="left:1576px;top:26px;width:80px;height:46px;font-size:22px;border-radius:14px" data-action="edNew">新建</button>
        <button class="btn" style="left:1484px;top:26px;width:84px;height:46px;font-size:22px;border-radius:14px" data-action="edSave">保存</button>
        <button class="btn" style="left:1390px;top:26px;width:86px;height:46px;font-size:22px;border-radius:14px" data-action="edUndo">撤销</button>
      </div>

      <div class="ed-panel" style="left:24px;width:320px">
        <div class="ed-sec" style="top:14px">曲 目 信 息</div>
        <div class="ed-caption" style="left:20px;top:48px">曲名</div>
        <input id="edTitle" class="ed-input" style="left:20px;top:72px;width:280px;height:48px;font-size:24px" value="${esc(c.title)}" maxlength="24">
        <div class="ed-caption" style="left:20px;top:132px">作者 / 谱师</div>
        <input id="edArtist" class="ed-input" style="left:20px;top:156px;width:280px;height:44px;font-size:19px" value="${esc(c.artist)}" maxlength="40">
        <div class="ab" style="left:16px;top:216px;width:288px;height:132px;border-radius:16px;background:rgba(7,12,30,.85);border:1.5px solid rgba(56,79,143,.6)"></div>
        <div id="edInfoStats" class="ab muted" style="left:28px;top:228px;width:264px;height:110px;font-size:19px;line-height:27px;white-space:pre-line"></div>
        <div class="modal-sep" style="left:18px;top:366px;width:284px"></div>
        <div class="ed-sec" style="top:380px">滚 动 视 图</div>
        <button class="btn" style="left:20px;top:412px;width:134px;height:42px;font-size:20px;border-radius:13px" data-action="edScroll" data-arg="-4">▲ 上移 4 行</button>
        <button class="btn" style="left:166px;top:412px;width:134px;height:42px;font-size:20px;border-radius:13px" data-action="edScroll" data-arg="4">▼ 下移 4 行</button>
        <button class="btn ghost" style="left:20px;top:462px;width:134px;height:38px;font-size:20px;border-radius:12px" data-action="edToStart">⏮ 首 拍</button>
        <button class="btn ghost" style="left:166px;top:462px;width:134px;height:38px;font-size:20px;border-radius:12px" data-action="edToEnd">末 拍 ⏭</button>
        <button class="btn" style="left:20px;top:510px;width:134px;height:42px;font-size:20px;border-radius:13px" data-action="edZoom" data-arg="-1">− 缩小网格</button>
        <button class="btn" style="left:166px;top:510px;width:134px;height:42px;font-size:20px;border-radius:13px" data-action="edZoom" data-arg="1">+ 放大网格</button>
        <div id="edZoomInfo" class="ab dim" style="left:20px;top:558px;width:280px;height:24px;font-size:16px;line-height:24px;text-align:center"></div>
        <div class="modal-sep" style="left:18px;top:594px;width:284px"></div>
        <div class="ed-sec" style="top:608px">试 听 与 拍 位</div>
        <button class="btn" style="left:20px;top:640px;width:134px;height:42px;font-size:20px;border-radius:13px" data-action="edPrevBeat">◀ 上一拍</button>
        <button class="btn" style="left:166px;top:640px;width:134px;height:42px;font-size:20px;border-radius:13px" data-action="edNextBeat">下一拍 ▶</button>
        <button class="btn cyan" style="left:20px;top:690px;width:280px;height:46px;font-size:21px;border-radius:14px" data-action="edPreview">▶ 试听 / 停止&nbsp; (空格)</button>
        <div id="edPosInfo" class="ab" style="left:20px;top:748px;width:280px;height:28px;font-size:19px;line-height:28px;text-align:center"></div>
        <div class="modal-sep" style="left:18px;top:786px;width:284px"></div>
        <div class="ed-sec" style="top:800px">操 作 速 查</div>
        <div class="ab muted" style="left:20px;top:834px;width:286px;height:94px;font-size:17px;line-height:25px">左键落笔&nbsp; · &nbsp;右键清除<br>滚轮翻页&nbsp; · &nbsp;空格试听 / 停止<br>F5 试玩&nbsp; · &nbsp;Ctrl+S 保存&nbsp; · &nbsp;Ctrl+Z 撤销</div>
      </div>

      <div class="ed-panel" style="left:360px;width:1120px">
        <div class="ab bold" style="left:18px;top:6px;height:28px;font-size:24px;line-height:28px">节拍网格</div>
        <div class="ab muted" style="left:142px;top:10px;height:24px;font-size:16px;line-height:24px">每格半拍 · 点击编辑 · 右键清除</div>
        <div class="ab mono muted" style="right:18px;top:10px;width:760px;height:24px;font-size:16px;line-height:24px;text-align:right"><span style="color:${COL.cyan}">◆ 蓝刃</span>&nbsp;&nbsp;&nbsp;<span style="color:${COL.red}">◆ 红刃</span>&nbsp;&nbsp;&nbsp;<span style="color:${COL.gold}">▲ 跳板</span>&nbsp;&nbsp;&nbsp;<span style="color:#8896BE">× 虚空</span>&nbsp;&nbsp;&nbsp;<span style="color:${COL.orange}">↓ 掉落</span>&nbsp;&nbsp;&nbsp;<span style="color:${COL.violet}">↑ 飞天</span></div>
        ${Array.from({ length: laneCountOf(c) }, (_, i) => `<div class="ab muted bold" style="left:${82 + i * (1024 / laneCountOf(c))}px;top:34px;width:${1024 / laneCountOf(c)}px;height:20px;font-size:16px;line-height:20px;text-align:center">轨道 ${i + 1}${laneMinOf(c) + i === 3 ? ' ●中' : ''}</div>`).join('')}
        <div id="edGridContent" class="grid-content" style="left:12px;top:56px;width:1094px"></div>
      </div>

      <div class="ed-panel" style="left:1496px;width:400px">
        <div class="ed-sec" style="top:14px;font-size:23px;letter-spacing:.12em">笔 刷</div>
        <div class="ab muted" style="right:18px;top:18px;font-size:16px">左键落笔 · 右键清除</div>
        ${ED_TOOLS.map((t, i) => `<button class="ed-tool" data-ed="tool" data-i="${i}" style="left:${18 + (i % 3) * 122}px;top:${56 + Math.floor(i / 3) * 60}px;height:56px;font-size:17px">${t[0]}</button>`).join('')}
        <div class="ab" style="left:16px;top:298px;width:368px;height:82px;border-radius:16px;background:rgba(7,12,30,.85);border:1.5px solid rgba(61,87,158,.65)"></div>
        <div id="edToolTitle" class="ab bold" style="left:30px;top:306px;width:340px;height:30px;font-size:22px;line-height:30px"></div>
        <div id="edToolDesc" class="ab muted" style="left:30px;top:336px;width:340px;height:38px;font-size:17px;line-height:19px"></div>
        <div class="modal-sep" style="left:18px;top:394px;width:364px"></div>
        <div class="ed-sec" style="top:408px">试 玩 与 测 试</div>
        <button class="btn primary" style="left:18px;top:442px;width:364px;height:60px;font-size:26px;border-radius:16px" data-action="edTest">▶ 从当前位置试玩&nbsp; F5</button>
        <button class="btn" style="left:18px;top:514px;width:174px;height:46px;font-size:21px;border-radius:14px" data-action="edTestStart">从头试玩</button>
        <button class="btn ghost" style="left:204px;top:514px;width:178px;height:46px;font-size:21px;border-radius:14px" data-action="edFirst">回到首拍</button>
        <div class="modal-sep" style="left:18px;top:578px;width:364px"></div>
        <div class="ed-sec" style="top:592px">保 存 与 状 态</div>
        <div id="edStatus" class="ab muted" style="left:18px;top:624px;width:364px;height:130px;font-size:20px;line-height:26px;white-space:pre-line;overflow:hidden"></div>
        <div class="ab dim" style="left:18px;top:766px;width:364px;height:40px;font-size:15px;line-height:19px">提示：试玩、切换曲目或返回时会自动保存未保存的修改到浏览器本地自定义谱面。可点击「导出」下载 JSON 放进 Unity 工程。</div>
        <button class="btn ghost" style="left:281px;top:724px;width:100px;height:30px;font-size:15px;border-radius:10px;padding:0" data-action="edExport">导出 JSON</button>
        <div class="modal-sep" style="left:18px;top:810px;width:364px"></div>
        <div class="ed-sec" style="top:822px;font-size:18px">快 捷 键</div>
        <div class="ab muted" style="left:18px;top:852px;width:364px;height:80px;font-size:17px;line-height:26px">滚轮 / ▲▼：滚动网格<br>空格：试听 · F5：试玩 · Ctrl+S：保存<br>Ctrl+Z：撤销 · Esc：返回主菜单</div>
      </div>
    </div>`;
    // restore status and listeners after the big rebuild
    const titleEl = $('#edTitle'), artistEl = $('#edArtist'), gridEl = $('#edGridContent');
    titleEl.addEventListener('change', () => { const v = titleEl.value.trim(); if (!v) { titleEl.value = c.title; return; } if (v === c.title) return; edPushUndo(); c.title = v; e.dirty = true; edRefreshHeader(); edSetStatus('曲名已改为「' + v + '」，记得保存。', COL.cyan); });
    artistEl.addEventListener('change', () => { let v = artistEl.value.trim(); if (!v) { v = '我的原创谱面'; artistEl.value = v; } if (v === c.artist) return; edPushUndo(); c.artist = v; e.dirty = true; edSetStatus('作者已改为「' + v + '」。', COL.cyan); });
    gridEl.addEventListener('wheel', (ev) => { ev.preventDefault(); edStopPreview(false); edScrollRows(ev.deltaY > 0 ? 3 : -3); }, { passive: false });
    gridEl.addEventListener('click', (ev) => {
      const cell = ev.target.closest('.grid-cell'); if (!cell) return;
      edApplyTool(Number(cell.dataset.row), Number(cell.dataset.lane), false);
    });
    gridEl.addEventListener('contextmenu', (ev) => {
      ev.preventDefault(); const cell = ev.target.closest('.grid-cell'); if (!cell) return;
      edApplyTool(Number(cell.dataset.row), Number(cell.dataset.lane), true);
    });
    edApplyToolStyles(); edRefreshHeader(); edDrawGrid(); edUpdatePlayhead();
    edSetStatus(e.status, e.statusColor);
  }

  function edSelectTool(i) {
    const e = app.editor; if (!e) return;
    e.tool = clamp(i, 0, ED_TOOLS.length - 1); edApplyToolStyles();
    edSetStatus('已选择笔刷：' + ED_TOOLS[e.tool][1] + '。点击节拍格落笔，右键清除光块/跳板。', ED_TOOLS[e.tool][3]);
  }
  function edApplyToolStyles() {
    const e = app.editor; if (!e) return;
    $$('.ed-tool').forEach((b) => {
      const i = Number(b.dataset.i), sel = i === e.tool, a = ED_TOOLS[i][3];
      b.style.background = sel ? hexA(a, 0.44) : '#16204A';
      b.style.borderColor = sel ? a : 'rgba(61,86,151,.8)';
      b.style.color = sel ? '#FFFFFF' : 'rgba(244,247,255,.9)';
      b.style.boxShadow = sel ? `0 0 20px ${hexA(a, .18)}` : 'none';
    });
    const t = $('#edToolTitle'), d = $('#edToolDesc');
    if (t) { t.textContent = ED_TOOLS[e.tool][1]; t.style.color = ED_TOOLS[e.tool][3]; }
    if (d) d.textContent = ED_TOOLS[e.tool][2];
  }
  function edRefreshHeader() {
    const e = app.editor; if (!e) return;
    const c = e.chart, accent = diffAccent(c);
    const set = (id, txt) => { const el = $('#' + id); if (el) el.textContent = txt; };
    const nav = $('#edNavTitle'); if (nav) nav.textContent = c.title;
    set('edBpmVal', Math.round(c.bpm));
    const db = $('#edDiffBtn'); if (db) { db.textContent = c.difficulty; db.style.background = hexA(accent, 0.30); db.style.borderColor = accent; }
    const notes = c.notes.length, pads = c.pads.length;
    set('edCountsTop', `光块 ${notes + (c.holds || []).length} · 跳板 ${pads} · ${laneCountOf(c)} 列`);
    let drop = 0, fly = 0, gaps = 0, gapRows = 0;
    const rows = Math.min(c.rows.length, Math.ceil(c.lengthBeats / c.rowStepBeats));
    for (let r = 0; r < rows; r++) {
      const m = maskAt(c, r), fx = fxAt(c, r); let gap = false;
      for (let l = laneMinOf(c); l <= laneMaxOf(c); l++) { if (!(m & (1 << l))) { gaps++; gap = true; } else if (fx[l] === 'D') drop++; else if (fx[l] === 'U') fly++; }
      if (gap) gapRows++;
    }
    set('edInfoStats', `${Math.round(c.bpm)} BPM  ·  ${c.difficulty}  ·  ${(c.lengthBeats * 60 / Math.max(1, c.bpm)).toFixed(1)} 秒\n光块 ${notes} + 长条 ${(c.holds || []).length} · 跳板 ${pads}\n${laneCountOf(c)} 列（左扩 ${leftExtraOf(c)} / 右扩 ${rightExtraOf(c)}，上限 11）\n掉落 ${drop} · 飞天 ${fly} · 空心格 ${gaps}`);
    e.visibleRows = Math.max(4, Math.floor(868 / e.rowH));
    set('edZoomInfo', `网格行高 ${Math.round(e.rowH)} px  ·  显示 ${e.visibleRows} 行`);
    edUpdatePosLabel();
  }
  function edUpdatePosLabel() {
    const e = app.editor; if (!e) return; const c = e.chart;
    const row = clamp(Math.floor(e.playheadBeat / c.rowStepBeats + 0.0001), 0, c.rows.length - 1);
    const el = $('#edPosInfo'); if (el) el.textContent = `当前位置  第 ${(row * c.rowStepBeats).toFixed(1)} 拍  ·  行 ${row}${e.previewing ? '  ·  试听中' : ''}`;
  }
  function edDrawGrid() {
    const e = app.editor; if (!e) return; const c = e.chart, rowH = e.rowH;
    e.visibleRows = Math.max(4, Math.floor(868 / rowH));
    e.viewRowStart = clamp(e.viewRowStart, 0, edMaxViewStart());
    const gridH = e.visibleRows * rowH;
    const content = $('#edGridContent'); if (!content) return;
    content.style.height = gridH + 'px';
    let html = `<div class="grid-ruler" style="height:${gridH}px">`;
    for (let vr = 0; vr < e.visibleRows; vr++) {
      const row = e.viewRowStart + vr; if (row >= c.rows.length) break;
      if (row % 2 === 0) html += `<div class="ab" style="left:0;top:${vr * rowH}px;width:60px;height:${rowH}px;line-height:${rowH}px">${Math.round(row * c.rowStepBeats)}</div>`;
    }
    html += '</div>';
    const lmin = laneMinOf(c), lmax = laneMaxOf(c), cols = laneCountOf(c), colW = 1024 / cols;
    for (let vr = 0; vr < e.visibleRows; vr++) {
      const row = e.viewRowStart + vr; if (row >= c.rows.length) break;
      const y = vr * rowH, mask = maskAt(c, row), fx = fxAt(c, row);
      if (row % 2 === 0) html += `<div class="ab" style="left:70px;top:${y}px;width:1024px;height:2px;background:rgba(84,122,219,.42);z-index:1;pointer-events:none"></div>`;
      for (let lane = lmin; lane <= lmax; lane++) {
        const present = !!(mask & (1 << lane)), f = fx[lane], pad = padAt(c, row, lane);
        let fill, border;
        if (!present) { fill = 'rgba(6,8,20,.98)'; border = 'rgba(163,64,97,.55)'; }
        else if (f === 'D') { fill = 'rgba(56,32,19,.96)'; border = 'rgba(255,156,77,.62)'; }
        else if (f === 'U') { fill = 'rgba(41,29,82,.96)'; border = 'rgba(155,123,255,.66)'; }
        else if (pad) { fill = 'rgba(51,43,19,.96)'; border = 'rgba(255,213,92,.72)'; }
        else { fill = 'rgba(19,29,64,.95)'; border = 'rgba(72,102,179,.6)'; }
        const beatLo = row * c.rowStepBeats - 0.0001, beatHi = (row + 1) * c.rowStepBeats - 0.0001;
        const cellNotes = c.notes.filter((n) => n.lane === lane && n.beat >= beatLo && n.beat < beatHi).sort((a, b) => a.color - b.color).slice(0, 2);
        const cellHolds = (c.holds || []).filter((h) => h.lane === lane && h.beat >= beatLo && h.beat < beatHi);
        const sz = clamp(rowH - 24, 24, 38), chord = cellNotes.length >= 2;
        let inner = '';
        if (!present) inner += `<div class="ab" style="left:0;top:0;width:100%;height:100%;display:flex;align-items:center;justify-content:center;font-size:19px;font-weight:700;color:rgba(209,122,148,.62)">×  虚空</div>`;
        else {
          if (f === 'D') inner += `<span class="badge" style="color:${COL.orange}">↓ 掉落</span>`;
          else if (f === 'U') inner += `<span class="badge" style="color:${COL.violet}">↑ 飞天</span>`;
          if (pad) inner += `<span class="padb">▲ 跳板</span>`;
        }
        cellNotes.forEach((n, ni) => {
          let lx;
          if (chord) lx = `calc(50% - ${sz / 2 + (ni === 0 ? 21 : -21)}px)`; else lx = `calc(50% - ${sz / 2}px)`;
          inner += `<img src="${ART}${n.color === 0 ? 'note_blue' : 'note_red'}.png" style="left:${lx};top:calc(50% - ${sz / 2 - 3}px);width:${sz}px;height:${sz}px;z-index:2">`;
          if (ni === 0 && n.height >= 1.9) inner += `<span class="ab mono bold" style="left:7px;bottom:2px;font-size:12px;color:${COL.cyan};z-index:2">AIR</span>`;
        });
        cellHolds.forEach((h) => {
          const hc = h.color === 0 ? COL.cyan : COL.red;
          inner += `<div style="position:absolute;left:50%;top:24%;width:20px;height:${Math.max(18, rowH - 16)}px;transform:translateX(-50%);background:${hexA(hc, .55)};border:1.5px solid ${hc};border-radius:9px;z-index:3;box-shadow:0 0 10px ${hexA(hc, .35)}"></div><span class="ab mono bold" style="left:5px;bottom:2px;font-size:12px;color:${hc};z-index:4">长条 ${(h.lengthBeats || 1)}拍</span>`;
        });
        html += `<div class="grid-cell" data-row="${row}" data-lane="${lane}" style="left:${70 + (lane - lmin) * colW + 3}px;top:${y + 2}px;width:${colW - 6}px;height:${rowH - 4}px;background:${fill};border-color:${border};z-index:2">${inner}</div>`;
      }
    }
    html += `<div class="ed-grid-playhead" id="edPlayhead" style="top:0"></div>`;
    content.innerHTML = html;
    edUpdatePlayhead();
  }
  function edUpdatePlayhead() {
    const e = app.editor; if (!e) return; const c = e.chart, el = $('#edPlayhead'); if (!el) return;
    const y = (e.playheadBeat / c.rowStepBeats - e.viewRowStart) * e.rowH;
    const vis = y >= -2 && y <= e.visibleRows * e.rowH + 2;
    el.style.display = vis ? 'block' : 'none';
    if (vis) { el.style.top = y + 'px'; el.style.width = '1094px'; el.style.background = e.previewing ? COL.gold : COL.cyan; }
    edUpdatePosLabel();
  }
  function edPushUndo() { const e = app.editor; e.undo.push(JSON.stringify(e.chart)); if (e.undo.length > 60) e.undo.shift(); }
  function edPopUndo() { const e = app.editor; if (e.undo.length) e.undo.pop(); }
  function edUndo() {
    const e = app.editor; if (!e) return;
    if (!e.undo.length) { edSetStatus('没有可撤销的操作。', COL.dim); return; }
    const json = e.undo.pop(); edStopPreview(false);
    try {
      const restored = normalizeChart(JSON.parse(json)); restored._builtin = e.chart._builtin;
      e.chart = restored; e.dirty = true; e.playheadBeat = clamp(e.playheadBeat, 0, Math.max(0, restored.lengthBeats - restored.rowStepBeats));
      renderEditor(); edSetStatus('已撤销上一步操作。', COL.cyan);
    } catch (err) { edSetStatus('撤销失败：' + err.message, COL.red); }
  }
  function edAfterEdit(message, color) {
    const e = app.editor, c = e.chart;
    edStopPreview(false); ensureRows(c); recalcHeightsEditor(c); ensureGroundTilesEditor(c); e.dirty = true;
    edRefreshHeader(); edDrawGrid(); edUpdatePlayhead(); edSetStatus(message, color || COL.muted);
  }
  function edRemoveNotesInCell(row, lane) {
    const c = app.editor.chart, lo = row * c.rowStepBeats - 0.0001, hi = (row + 1) * c.rowStepBeats - 0.0001;
    const before = c.notes.length; c.notes = c.notes.filter((n) => !(n.lane === lane && n.beat >= lo && n.beat < hi));
    const bh = (c.holds || []).length; c.holds = (c.holds || []).filter((h) => !(h.lane === lane && h.beat >= lo && h.beat < hi));
    return c.notes.length !== before || c.holds.length !== bh;
  }
  function edRemovePadAt(row, lane) {
    const c = app.editor.chart, b = row * c.rowStepBeats, before = c.pads.length;
    c.pads = c.pads.filter((p) => !(p.lane === lane && Math.abs(p.beat - b) < 0.0001));
    return c.pads.length !== before;
  }
  function edEnsureSolid(row, lane) {
    const c = app.editor.chart; if (row < 0 || row >= c.rows.length) return;
    if (!(c.rows[row].mask & (1 << lane))) { c.rows[row].mask |= (1 << lane); edSetFx(row, lane, 'S'); } else c.rows[row].mask |= (1 << lane);
  }
  function edSetFx(row, lane, ch) { const c = app.editor.chart; if (row < 0 || row >= c.rows.length) return; const a = fxAt(c, row).split(''); a[lane] = ch; c.rows[row].fx = a.join(''); }
  function edApplyTool(row, lane, rightButton) {
    const e = app.editor, c = e.chart; if (!e || row < 0 || row >= c.rows.length) return;
    edStopPreview(false); edPushUndo();
    const beat = row * c.rowStepBeats, tool = rightButton ? 3 : e.tool;
    let msg = '', msgCol = COL.muted, changed = true;
    if (tool === 3) {
      const a = edRemoveNotesInCell(row, lane), b = edRemovePadAt(row, lane); changed = a || b;
      msg = changed ? `已清除第 ${beat.toFixed(1)} 拍 / 轨道 ${lane + 1} 的光块、长条与跳板。` : '该格没有可清除的光块、长条或跳板。';
      if (!changed) msgCol = COL.dim;
    } else if (tool === 0 || tool === 1 || tool === 2) {
      edEnsureSolid(row, lane); edRemoveNotesInCell(row, lane);
      const h = noteHeightForBeat(c, beat);
      if (tool === 0 || tool === 2) c.notes.push({ beat, lane, color: 0, height: h });
      if (tool === 1 || tool === 2) c.notes.push({ beat, lane, color: 1, height: h });
      msgCol = tool === 0 ? COL.cyan : (tool === 1 ? COL.red : COL.hotpink);
      msg = (tool === 2 ? '已放置双色和弦' : (tool === 0 ? '已放置蓝色光块' : '已放置红色光块')) + ` · 第 ${beat.toFixed(1)} 拍 · 轨道 ${lane + 1}${h > 1.9 ? '（空中）' : '（地面）'}。`;
    } else if (tool === 4) {
      if (edRemovePadAt(row, lane)) { msg = `已移除第 ${beat.toFixed(1)} 拍 / 轨道 ${lane + 1} 的跳板。`; msgCol = COL.gold; }
      else {
        while (c.rows.length <= row + 4) c.rows.push(defaultRowFor(c));
        edEnsureSolid(row, lane); edEnsureSolid(row + 4, lane);
        c.pads.push({ beat, lane });
        msg = `已在第 ${beat.toFixed(1)} 拍 / 轨道 ${lane + 1} 放置跳板，落点在第 ${row + 4} 行（已自动补实）。`; msgCol = COL.gold;
      }
    } else if (tool === 5) { edEnsureSolid(row, lane); msg = `已把第 ${beat.toFixed(1)} 拍 / 轨道 ${lane + 1} 设为实心砖。`; msgCol = COL.cyan; }
    else if (tool === 6) {
      c.rows[row].mask &= ~(1 << lane); edSetFx(row, lane, 'S'); edRemoveNotesInCell(row, lane); edRemovePadAt(row, lane);
      msg = `已把第 ${beat.toFixed(1)} 拍 / 轨道 ${lane + 1} 设为虚空（并清除了该格光块/跳板）。`;
    } else if (tool === 7) { edEnsureSolid(row, lane); edSetFx(row, lane, 'D'); msg = '已设为掉落砖：跑过之后摇晃并坠入深渊。'; msgCol = COL.orange; }
    else if (tool === 8) { edEnsureSolid(row, lane); edSetFx(row, lane, 'U'); msg = '已设为飞天砖：跑过之后旋转升入星海。'; msgCol = COL.violet; }
    else if (tool === 9 || tool === 10) {
      const color = tool === 10 ? 1 : 0, len = 1.0;
      edRemoveNotesInCell(row, lane);
      const r1 = Math.min(c.rows.length - 1, row + Math.round(len / c.rowStepBeats) - 1);
      for (let r = row; r <= r1; r++) edEnsureSolid(r, lane);
      c.holds = c.holds || [];
      c.holds.push({ beat, lane, color, lengthBeats: len, height: 1.32 });
      msgCol = color === 0 ? COL.cyan : COL.red;
      msg = `已放置${color === 0 ? '蓝' : '红'}色长条：第 ${beat.toFixed(1)} 拍起，${len} 拍（${r1 - row + 1} 格）；按住${color === 0 ? '左' : '右'}键并留在本列，松手或移开会 MISS。`;
    }
    e.playheadBeat = beat;
    if (!changed) { edPopUndo(); edSetStatus(msg, msgCol); edUpdatePlayhead(); return; }
    edAfterEdit(msg, msgCol);
  }
  function edChangeBpm(delta) {
    const e = app.editor, c = e.chart; const nb = clamp(Math.round(c.bpm) + delta, 40, 300); if (nb === Math.round(c.bpm)) return;
    edStopPreview(false); edPushUndo(); c.bpm = nb; e.dirty = true; edRefreshHeader(); edDrawGrid();
    const usesSong = Math.abs(c.bpm - c.sourceBpm) <= 0.01 && c.audioName;
    edSetStatus(`BPM 已设为 ${nb}。${usesSong ? '试听/试玩将使用原曲。' : '与原曲速度不同，试听与试玩会改用节拍器。'}`, COL.gold);
  }
  function edExtendSide(side) {
    const e = app.editor, c = e.chart; if (!e) return;
    const cur = side === 'left' ? leftExtraOf(c) : rightExtraOf(c);
    if (cur >= 3) { edSetStatus(side === 'left' ? '左侧已扩展到上限 3 列（总计最多 11 列）。' : '右侧已扩展到上限 3 列（总计最多 11 列）。', COL.gold); return; }
    edStopPreview(false); edPushUndo();
    if (side === 'left') c.leftExtra = cur + 1; else c.rightExtra = cur + 1;
    ensureRows(c);
    const am = activeMaskOf(c), newLane = side === 'left' ? laneMinOf(c) : laneMaxOf(c);
    for (const row of c.rows) { row.mask &= am; row.mask |= (1 << newLane); const a = fxAt(c, row).split(''); a[newLane] = 'S'; row.fx = a.join(''); }
    e.viewRowStart = clamp(e.viewRowStart, 0, edMaxViewStart()); e.dirty = true;
    renderEditor(); edSetStatus(`已在${side === 'left' ? '左' : '右'}侧扩展 1 列：当前 ${laneCountOf(c)} 列（左扩 ${leftExtraOf(c)}/3，右扩 ${rightExtraOf(c)}/3）。注意最外列之外没有护栏，滑出去会坠入虚空。`, COL.cyan);
  }
  function edCycleDiff() {
    const e = app.editor, c = e.chart; let idx = DIFFS.findIndex((d) => d[0] === c.difficulty || d[1] === c.difficultyKey); if (idx < 0) idx = 3;
    idx = (idx + 1) % DIFFS.length; edPushUndo(); c.difficulty = DIFFS[idx][0]; c.difficultyKey = DIFFS[idx][1]; c.colorHex = DIFFS[idx][2]; e.dirty = true;
    edRefreshHeader(); edDrawGrid(); edSetStatus(`难度已改为「${c.difficulty}」，主题色随之更新。`, COL.cyan);
  }
  function edSave(silent) {
    const e = app.editor, c = e.chart; ensureRows(c); recalcHeightsEditor(c); ensureGroundTilesEditor(c); c.noteCount = c.notes.length + (c.holds || []).length; c.padCount = c.pads.length;
    saveCustomChart(c); e.dirty = false; e.builtin = false; c._builtin = false;
    const msg = `已保存到自定义谱面：${sanitizeId(c.id)}.json\n选曲界面会优先使用这份自定义版本（浏览器本地保存；可用「导出 JSON」搬进 Unity）。`;
    if (!silent) edSetStatus(msg, COL.green); else e.status = msg;
    edRefreshHeader();
  }
  function edNew() {
    const e = app.editor; if (!e) return; if (e.dirty) edSave(true); edStopPreview(false);
    enterEditor(null); edSetStatus('已新建空白谱面。默认 120 BPM、64 拍，可用上方按钮调整 BPM 与难度；保存后出现在选曲界面。', COL.muted);
  }
  function edSwitchChart(dir) {
    const e = app.editor; if (e.dirty) edSave(true); edStopPreview(false);
    let idx = app.charts.findIndex((c) => c.id === e.chart.id); if (idx < 0) idx = 0;
    idx = (idx + dir + app.charts.length) % app.charts.length; const c = app.charts[idx];
    enterEditor(c); edSetStatus(`已打开「${c.title}」${c._builtin ? '（内置谱面；保存后会存为你的自定义版本）' : '（自定义谱面）'}。`, COL.muted);
  }
  function edBackFromMenu() {
    const e = app.editor; if (!e) { renderMenu(); return; }
    if (e.dirty) { edSave(true); app.selectedId = e.chart.id; saveStore('ll_preview_selected', app.selectedId); }
    if (e.previewAudio) { try { e.previewAudio.pause(); } catch (err) {} }
    stopPreview(); app.editor = null; renderMenu();
  }
  function edScrollRows(delta) {
    const e = app.editor; if (!e) return; if (e.previewing) return;
    const n = clamp(e.viewRowStart + delta, 0, edMaxViewStart()); if (n === e.viewRowStart) return;
    e.viewRowStart = n; edDrawGrid();
  }
  function edSetPlayhead(b) {
    const e = app.editor, c = e.chart, step = c.rowStepBeats;
    edStopPreview(false); e.playheadBeat = clamp(Math.round(b / step) * step, 0, Math.max(0, c.lengthBeats - step));
    edEnsurePlayheadInView(); edUpdatePlayhead();
  }
  function edNudge(dBeat) {
    const e = app.editor, c = e.chart, step = c.rowStepBeats;
    edStopPreview(false); e.playheadBeat = clamp((Math.round(e.playheadBeat / step) + Math.round(dBeat / step)) * step, 0, Math.max(0, c.lengthBeats - step));
    edEnsurePlayheadInView(); edUpdatePlayhead();
  }
  function edEnsurePlayheadInView() {
    const e = app.editor, c = e.chart; const row = Math.floor(e.playheadBeat / c.rowStepBeats + 0.0001);
    if (row < e.viewRowStart + 1 || row > e.viewRowStart + e.visibleRows - 2) { e.viewRowStart = clamp(row - Math.floor(e.visibleRows / 3), 0, edMaxViewStart()); edDrawGrid(); }
  }
  function edChangeZoom(delta) {
    const e = app.editor; if (e.previewing) edStopPreview(false); const ni = clamp(e.zoomIndex + delta, 0, ED_ROW_HEIGHTS.length - 1); if (ni === e.zoomIndex) return;
    e.zoomIndex = ni; e.rowH = ED_ROW_HEIGHTS[ni]; e.visibleRows = Math.max(4, Math.floor(868 / e.rowH));
    const pr = Math.floor(e.playheadBeat / e.chart.rowStepBeats); e.viewRowStart = clamp(pr - Math.floor(e.visibleRows / 3), 0, edMaxViewStart());
    edDrawGrid(); edRefreshHeader();
  }
  function edRefreshLayout() { if (app.editor && app.state === 'editor' && !app.editor.previewing) { const e = app.editor; e.visibleRows = Math.max(4, Math.floor(868 / e.rowH)); e.viewRowStart = clamp(e.viewRowStart, 0, edMaxViewStart()); edDrawGrid(); } }

  // ----- editor preview (song or metronome) -----
  function edStopPreview(resetToStart, naturalEnd) {
    const e = app.editor; if (!e) return;
    if (e.previewAudio) { try { e.previewAudio.pause(); } catch (err) {} e.previewAudio = null; }
    const was = e.previewing; e.previewing = false;
    if (was) {
      if (resetToStart || naturalEnd) e.playheadBeat = e.previewStartBeat;
      edUpdatePlayhead();
      if (naturalEnd) edSetStatus('试听到达曲目结尾，已回到开始位置。', COL.muted);
    }
  }
  function edTogglePreview() {
    const e = app.editor; if (!e) return;
    if (e.previewing) { edStopPreview(false); return; }
    const c = e.chart, spb = 60 / c.bpm, step = c.rowStepBeats;
    const startBeat = clamp(Math.round(e.playheadBeat / step) * step, 0, Math.max(0, c.lengthBeats - step));
    e.playheadBeat = startBeat; e.previewStartBeat = startBeat; e.metroLast = Math.floor(startBeat);
    const useSong = c.audioName && Math.abs(c.bpm - c.sourceBpm) <= 0.01;
    if (useSong) {
      try {
        const a = new Audio(AUDIO + c.audioName + '.wav'); a.preload = 'auto'; a.volume = clamp(app.settings.master * app.settings.music * 0.86, 0, 1);
        a.currentTime = startBeat * spb; e.previewAudio = a; e.previewMetro = false;
        const p = a.play(); if (p && p.then) p.then(() => { try { if (Math.abs(a.currentTime - startBeat * spb) > 0.8) a.currentTime = startBeat * spb; } catch (err) {} }).catch(() => { endPreviewEarly(); });
      } catch (err) { edSetStatus('试听音频无法播放：' + err.message, COL.red); return; }
    } else { e.previewMetro = true; e.previewStartTime = performance.now() / 1000; ensureAudioCtx(); }
    e.previewing = true; playSfx('sfx_click', 0.4);
    edEnsurePlayheadInView(); edUpdatePlayhead();
    edSetStatus(`正在试听 · 第 ${startBeat.toFixed(1)} 拍${e.previewMetro ? '（节拍器）' : '（原曲）'}。滚轮或空格停止。`, COL.gold);
  }
  function endPreviewEarly() { const e = app.editor; if (e && e.previewing) { edStopPreview(true, false); edSetStatus('试听音频无法启动，已停止试听。', COL.muted); } }
  function edTick() {
    const e = app.editor; if (!e || !e.previewing) return;
    const c = e.chart, spb = 60 / c.bpm; let beat, ended = false;
    if (e.previewMetro) {
      beat = e.previewStartBeat + (performance.now() / 1000 - e.previewStartTime) / spb;
      const curInt = Math.floor(beat + 1e-7);
      while (e.metroLast < curInt) { e.metroLast++; if (e.metroLast > e.previewStartBeat - 0.001) tickMetronome(e.metroLast % 4 === 0); }
      if (beat >= c.lengthBeats) ended = true;
    } else {
      if (!e.previewAudio || e.previewAudio.paused) { ended = true; beat = e.previewStartBeat; }
      else { beat = e.previewAudio.currentTime / spb; if (beat >= c.lengthBeats) ended = true; }
    }
    e.playheadBeat = clamp(beat, 0, c.lengthBeats);
    const playRow = Math.floor(e.playheadBeat / c.rowStepBeats + 0.0001);
    if (playRow < e.viewRowStart + 1 || playRow > e.viewRowStart + e.visibleRows - 3) {
      e.viewRowStart = clamp(playRow - 2, 0, edMaxViewStart()); edDrawGrid();
    }
    edUpdatePlayhead();
    if (ended) edStopPreview(true, true);
  }
  function edStartTest(fromStart) {
    const e = app.editor; if (!e) return; const c = e.chart;
    edStopPreview(false);
    if (!c.notes || c.notes.length === 0) { edSetStatus('谱面里还没有光块。先选择蓝块/红块笔刷，在网格上放置至少一枚光块再试玩。', COL.gold); return; }
    const step = c.rowStepBeats; const sb = clamp(Math.floor(e.playheadBeat / step) * step, 0, Math.max(0, c.lengthBeats - step));
    if (e.dirty) edSave(true);
    const testChart = deepCopy(c); testChart._builtin = false;
    playSfx('sfx_start', 0.6);
    e.editorVisible = false;
    startGame(testChart, { isTest: true, startBeat: sb, autoplay: hasParam('autoplay'), skipCountdown: true, noAudio: hasParam('noaudio') });
  }
  function edExportJson() {
    const e = app.editor; if (!e) return; const c = deepCopy(e.chart); ensureRows(c); c.noteCount = c.notes.length + (c.holds || []).length; c.padCount = c.pads.length;
    try {
      const blob = new Blob([JSON.stringify(c, null, 1)], { type: 'application/json' }); const url = URL.createObjectURL(blob);
      const a = document.createElement('a'); a.href = url; a.download = sanitizeId(c.id) + '.json'; document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 2000);
      edSetStatus('已导出 ' + sanitizeId(c.id) + '.json。将它放进 Unity 工程的 Assets/Resources/Charts/ 即可作为内置谱面。', COL.green);
    } catch (err) { edSetStatus('导出失败：' + err.message, COL.red); }
  }

  // =====================================================================
  // Global keyboard
  // =====================================================================
  window.addEventListener('keydown', (ev) => {
    const el = ev.target;
    const typing = el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.isContentEditable);
    const key = ev.key, lower = (key || '').toLowerCase();
    const ctrl = ev.ctrlKey || ev.metaKey;
    // settings key capture: intercept before any state hotkeys
    if (app.state === 'settings' && app.keyRebindSlot >= 0) {
      ev.preventDefault();
      const code = ev.code || key;
      if (key === 'Escape') { app.keyRebindSlot = -1; renderSettingsOverlay(); return; }
      if (/^(Shift|Control|Alt|Meta)(Left|Right)$/.test(code) || code === 'CapsLock') return;
      if (code === 'Backspace' || code === 'Delete') { setMoveKey(app.keyRebindSlot, 'None'); return; }
      setMoveKey(app.keyRebindSlot, code);
      return;
    }
    // gameplay movement keys
    if (app.state === 'playing' && app.game) {
      const code = ev.code || key;
      const g = app.game;
      if (Number(app.settings.controlMode) === 1) {
        // mode B: keyboard keys slash the blue / red sabers; mouse movement handles lateral motion
        if (code === app.settings.slashBlue) { g.mouseHeld.left = true; ev.preventDefault(); handleHand(g, 0); return; }
        if (code === app.settings.slashRed) { g.mouseHeld.right = true; ev.preventDefault(); handleHand(g, 1); return; }
      } else {
        if (moveBound(code, 'left')) { heldMove.add(code); syncMoveKeys(); ev.preventDefault(); return; }
        if (moveBound(code, 'right')) { heldMove.add(code); syncMoveKeys(); ev.preventDefault(); return; }
      }
      if (key === 'Escape' || lower === 'p') { ev.preventDefault(); pauseGame(); return; }
      return;
    }
    if (app.state === 'editor' && app.editor) {
      if (key === 'Escape') {
        if (typing) { el.blur(); return; }
        ev.preventDefault(); edBackFromMenu(); return;
      }
      if (ctrl && lower === 's') { ev.preventDefault(); edSave(false); return; }
      if (typing) return;
      if (ctrl && lower === 'z') { ev.preventDefault(); edUndo(); return; }
      if (key === ' ') { ev.preventDefault(); edTogglePreview(); return; }
      if (key === 'F5') { ev.preventDefault(); edStartTest(); return; }
      if (key === 'PageUp') { ev.preventDefault(); edScrollRows(-app.editor.visibleRows); return; }
      if (key === 'PageDown') { ev.preventDefault(); edScrollRows(app.editor.visibleRows); return; }
      if (key === 'ArrowUp') { ev.preventDefault(); edNudge(app.editor.chart.rowStepBeats); return; }
      if (key === 'ArrowDown') { ev.preventDefault(); edNudge(-app.editor.chart.rowStepBeats); return; }
      if (/^[1-9]$/.test(key)) { edSelectTool(Number(key) - 1); return; }
      return;
    }
    if (app.state === 'paused') {
      if (key === 'Escape') { ev.preventDefault(); resumeGame(); return; }
      if (lower === 'r' && !typing) { ev.preventDefault(); retryRun(); return; }
      return;
    }
    if (app.state === 'settings' || app.state === 'howto') {
      if (key === 'Escape') { ev.preventDefault(); closeOverlayAndReturn(); }
      return;
    }
    if (app.state === 'menu' || app.state === 'songs') {
      if (key === 'Enter') { ev.preventDefault(); ACTIONS.play(); return; }
      if (key === 'Escape' && app.state === 'songs') { ev.preventDefault(); renderMenu(); return; }
      return;
    }
    if (app.state === 'result') {
      if (key === 'Enter') { ev.preventDefault(); retryRun(); return; }
      if (key === 'Escape') { ev.preventDefault(); if (app.lastResult && app.lastResult.isTest && app.editor) returnToEditorFromRun(); else leaveRunToSongs(); return; }
    }
  });
  window.addEventListener('keyup', (ev) => {
    const code = ev.code || ev.key;
    if (heldMove.delete(code)) syncMoveKeys();
    if (app.game && app.game.mouseHeld && Number(app.settings.controlMode) === 1) {
      if (code === app.settings.slashBlue) app.game.mouseHeld.left = false;
      if (code === app.settings.slashRed) app.game.mouseHeld.right = false;
    }
  });
  window.addEventListener('blur', () => { resetMoveKeys(); mouseHeld.left = mouseHeld.right = false; });

  // expose test hooks for the QA harness (headless Edge / CDP)
  Object.assign(window.__preview, {
    renderMenu, renderSongs, startGame, pauseGame, resumeGame, retryRun, enterEditor, edDrawGrid, edApplyTool, edTogglePreview,
    edStartTest, edSave, edBackFromMenu, edTick, renderSettingsOverlay, renderHowToOverlay, devMockResult, selectedChart, updateHud,
  });
  Object.defineProperties(window.__preview, {
    state: { get() { return app.state; } }, game: { get() { return app.game; } }, lastResult: { get() { return app.lastResult; } }
  });
  window.__preview.step = function (dt, count) {
    const g = app.game; if (!g) return null;
    const n = count || 1, h = dt || 0.01;
    for (let i = 0; i < n; i++) { updateGame(g, h); if (app.state !== 'playing' || app.game !== g) break; }
    return { state: app.state, beat: g.beat, score: g.score, p: g.perfect, gr: g.great, go: g.good, m: g.miss, falling: g.falling, finished: g.finished };
  };

  // ---------------------------------------------------------------------
  // Boot
  // ---------------------------------------------------------------------
  async function boot() {
    app.appWindow = param('appwin', '0') === '1';
    app.turboSteps = clamp(Math.floor(Number(param('turbo', '1')) || 1), 1, 30);
    app.turboDt = clamp(Number(param('dt', '0.04')) || 0.04, 0.01, 0.05);
    rebuildChartList();
    await window.assetsReady;
    World.drawMenu(wctx, 0);
    requestAnimationFrame(frame);
    const chartParam = param('chart', null);
    if (chartParam && app.charts.some((c) => c.id === chartParam)) app.selectedId = chartParam;
    const sc = param('screen', 'menu');
    if (sc === 'songs') renderSongs();
    else if (sc === 'howto') { renderMenu(); renderHowToOverlay(); }
    else if (sc === 'settings') { renderMenu(); renderSettingsOverlay(); }
    else if (sc === 'editor') { app.devNoAudio = hasParam('noaudio'); enterEditor(param('blank', null) !== null ? null : selectedChart()); }
    else if (sc === 'game') {
      app.devNoAudio = hasParam('noaudio');
      const sb = Number(param('startBeat', '0')) || 0;
      startGame(selectedChart(), { isTest: hasParam('test'), startBeat: sb, autoplay: hasParam('autoplay'), skipCountdown: sb > 0 || hasParam('test'), dev: true });
    } else if (sc === 'result') { devMockResult(param('failed', '0') === '1'); }
    else if (sc === 'pause') { startGame(selectedChart(), { isTest: false, startBeat: 24, autoplay: true, skipCountdown: true, dev: true }); pauseGame(); }
    else renderMenu();
  }
  boot();

})();
