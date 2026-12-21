/* Canvas pseudo-3D renderer for the browser playable preview.
   It mirrors the camera, tile/jump/note rules and the original art used by the Unity project. */
(function () {
  'use strict';
  const W = 1920, H = 1080;
  const IMG = window.IMG = {};
  const ASSET_NAMES = ['logo', 'fish_portrait', 'mouse_blue', 'mouse_red', 'note_blue', 'note_red', 'tile_top', 'jump_pad',
    'glow_soft', 'spark', 'ring', 'fish_idle_0', 'fish_idle_1', 'fish_run_0', 'fish_run_1', 'fish_run_2', 'fish_run_3',
    'fish_jump', 'fish_swing_blue', 'fish_swing_red', 'fish_fail',
    'fish_back_idle_0', 'fish_back_idle_1', 'fish_back_run_0', 'fish_back_run_1', 'fish_back_run_2', 'fish_back_run_3',
    'fish_back_run_4', 'fish_back_run_5', 'fish_back_run_6', 'fish_back_run_7',
    'fish_back_jump', 'fish_back_swing_blue', 'fish_back_swing_red', 'fish_back_fail',
    'blade_blue', 'blade_red', 'sky_panorama', 'ui_circle', 'ui_circle_outline'];
  const ART_BASE = '../Assets/Resources/Art/';
  window.assetsReady = new Promise((resolve) => {
    let left = ASSET_NAMES.length;
    ASSET_NAMES.forEach((n) => {
      const im = new Image();
      im.onload = im.onerror = () => { if (--left <= 0) resolve(); };
      im.src = ART_BASE + n + '.png';
      IMG[n] = im;
    });
  });

  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  const smooth = (u) => { u = clamp(u, 0, 1); return u * u * (3 - 2 * u); };
  const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
  const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
  const norm = (a) => { const l = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / l, a[1] / l, a[2] / l]; };

  function makeCamera(pos, look, fovDeg) {
    const forward = norm(sub(look, pos));
    const right = norm(cross([0, 1, 0], forward));
    const up = cross(forward, right);
    return { pos, right, up, forward, fov: fovDeg, f: (H / 2) / Math.tan(fovDeg * Math.PI / 360) };
  }
  function project(cam, p) {
    const dx = p[0] - cam.pos[0], dy = p[1] - cam.pos[1], dz = p[2] - cam.pos[2];
    const zv = dx * cam.forward[0] + dy * cam.forward[1] + dz * cam.forward[2];
    if (zv <= 0.14) return null;
    const xv = dx * cam.right[0] + dy * cam.right[1] + dz * cam.right[2];
    const yv = dx * cam.up[0] + dy * cam.up[1] + dz * cam.up[2];
    const s = cam.f / zv;
    return { x: W / 2 + xv * s, y: H / 2 - yv * s, s, z: zv };
  }
  const COL = {
    cyan: '#3EDCFF', blue: '#4D6BFE', red: '#FF4C70', gold: '#FFD35C', violet: '#9B7BFF', orange: '#FF9C4D', pink: '#FF82CC', hotpink: '#FF5BAE', white: '#F4F7FF'
  };

  function drawSky(ctx, t) {
    ctx.save();
    const drift = Math.sin(t * 0.03) * 18;
    if (IMG.sky_panorama.complete) ctx.drawImage(IMG.sky_panorama, -200 + drift, -36, 2290, 1145);
    else { ctx.fillStyle = '#070A1C'; ctx.fillRect(0, 0, W, H); }
    const g = ctx.createLinearGradient(0, H * 0.42, 0, H);
    g.addColorStop(0, 'rgba(4,7,25,0)'); g.addColorStop(0.55, 'rgba(4,7,25,.45)'); g.addColorStop(1, 'rgba(4,7,22,.92)');
    ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
    ctx.restore();
  }

  function tileColors(kind, pad) {
    if (pad) return { topA: '#3A321D', topB: '#1C1C23', edge: 'rgba(255,213,92,.86)', side: '#151624', inner: 'rgba(255,220,120,.20)' };
    if (kind === 'D') return { topA: '#482A1A', topB: '#1E1720', edge: 'rgba(255,156,77,.82)', side: '#24131A', inner: 'rgba(255,170,95,.16)' };
    if (kind === 'U') return { topA: '#30245E', topB: '#15163A', edge: 'rgba(155,123,255,.86)', side: '#181633', inner: 'rgba(185,158,255,.17)' };
    return { topA: '#1B316F', topB: '#0C1A44', edge: 'rgba(118,180,255,.76)', side: '#081130', inner: 'rgba(169,210,255,.16)' };
  }

  function drawTile(ctx, cam, x, zc, kind, pad, opt) {
    opt = opt || {};
    const sc = opt.scale === undefined ? 1 : opt.scale;
    const yOff = opt.yOff || 0;
    const jx = opt.jx || 0;
    if (sc <= 0.02) return;
    const hx = 0.955 * sc, hz = 0.955 * sc;
    const nL = project(cam, [x - hx + jx, yOff, zc - hz]);
    const nR = project(cam, [x + hx + jx, yOff, zc - hz]);
    const fR = project(cam, [x + hx + jx, yOff, zc + hz]);
    const fL = project(cam, [x - hx + jx, yOff, zc + hz]);
    if (!nL || !nR || !fR || !fL) return;
    const cc = tileColors(kind, pad);
    ctx.save();
    ctx.globalAlpha = opt.alpha === undefined ? 1 : opt.alpha;
    // front face
    const bL = project(cam, [x - hx + jx, yOff - 0.58 * sc, zc - hz]);
    const bR = project(cam, [x + hx + jx, yOff - 0.58 * sc, zc - hz]);
    if (bL && bR) {
      ctx.beginPath(); ctx.moveTo(nL.x, nL.y); ctx.lineTo(nR.x, nR.y); ctx.lineTo(bR.x, bR.y); ctx.lineTo(bL.x, bL.y); ctx.closePath();
      ctx.fillStyle = cc.side; ctx.fill();
      ctx.strokeStyle = 'rgba(82,122,219,.30)'; ctx.lineWidth = 1.2; ctx.stroke();
    }
    // top face
    const grad = ctx.createLinearGradient(0, (fL.y + fR.y) / 2, 0, (nL.y + nR.y) / 2);
    grad.addColorStop(0, cc.topB); grad.addColorStop(1, cc.topA);
    ctx.beginPath(); ctx.moveTo(nL.x, nL.y); ctx.lineTo(nR.x, nR.y); ctx.lineTo(fR.x, fR.y); ctx.lineTo(fL.x, fL.y); ctx.closePath();
    ctx.fillStyle = grad; ctx.fill();
    const scAvg = (nL.s + fR.s) * 0.5;
    ctx.lineWidth = Math.max(1.2, Math.min(2.8, 1.2 + scAvg * 0.012)); ctx.strokeStyle = cc.edge; ctx.stroke();
    // inset line + centre diamond
    const cx = (nL.x + nR.x + fR.x + fL.x) / 4, cy = (nL.y + nR.y + fR.y + fL.y) / 4;
    const inset = (p) => ({ x: lerp(cx, p.x, 0.86), y: lerp(cy, p.y, 0.86) });
    const i0 = inset(nL), i1 = inset(nR), i2 = inset(fR), i3 = inset(fL);
    ctx.beginPath(); ctx.moveTo(i0.x, i0.y); ctx.lineTo(i1.x, i1.y); ctx.lineTo(i2.x, i2.y); ctx.lineTo(i3.x, i3.y); ctx.closePath();
    ctx.lineWidth = 1.2; ctx.strokeStyle = cc.inner; ctx.stroke();
    const mid = (a, b) => ({ x: lerp(cx, (a.x + b.x) / 2, 0.34), y: lerp(cy, (a.y + b.y) / 2, 0.34) });
    const dN = mid(nL, nR), dR = mid(nR, fR), dF = mid(fR, fL), dL = mid(fL, nL);
    ctx.beginPath(); ctx.moveTo(dN.x, dN.y); ctx.lineTo(dR.x, dR.y); ctx.lineTo(dF.x, dF.y); ctx.lineTo(dL.x, dL.y); ctx.closePath();
    ctx.strokeStyle = cc.inner; ctx.lineWidth = 1.1; ctx.stroke();
    if (pad) {
      for (let k = 0; k < 3; k++) {
        const z0 = zc + 0.10 + k * 0.28 - 0.30;
        const pts = [[x + jx, yOff, z0 + 0.30], [x + jx + 0.42, yOff, z0], [x + jx + 0.21, yOff, z0],
          [x + jx, yOff, z0 + 0.12], [x + jx - 0.21, yOff, z0], [x + jx - 0.42, yOff, z0]];
        const pr = pts.map((p) => project(cam, p));
        if (pr.every(Boolean)) {
          ctx.beginPath(); ctx.moveTo(pr[0].x, pr[0].y); for (let q = 1; q < pr.length; q++) ctx.lineTo(pr[q].x, pr[q].y); ctx.closePath();
          ctx.fillStyle = 'rgba(255,220,112,' + (0.86 - k * 0.2) + ')'; ctx.fill();
        }
      }
    }
    ctx.restore();
  }

  function drawPylon(ctx, cam, x, z, color, t) {
    const a = project(cam, [x, 0.1, z]), b = project(cam, [x, 1.62 + Math.sin(t * 2.1 + x) * 0.05, z]);
    if (!a || !b) return;
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    ctx.lineCap = 'round';
    ctx.shadowColor = color; ctx.shadowBlur = 26;
    ctx.strokeStyle = color; ctx.globalAlpha = 0.8;
    ctx.lineWidth = Math.max(2, 0.10 * a.s);
    ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
    ctx.shadowBlur = 8; ctx.strokeStyle = '#fff'; ctx.globalAlpha = 0.8; ctx.lineWidth = Math.max(1, 0.035 * a.s);
    ctx.beginPath(); ctx.moveTo(lerp(a.x, b.x, 0.15), lerp(a.y, b.y, 0.15)); ctx.lineTo(lerp(a.x, b.x, 0.86), lerp(a.y, b.y, 0.86)); ctx.stroke();
    const gl = ctx.createRadialGradient(b.x, b.y, 0, b.x, b.y, Math.max(8, 0.9 * b.s));
    gl.addColorStop(0, color); gl.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.globalAlpha = 0.42; ctx.fillStyle = gl; ctx.beginPath(); ctx.arc(b.x, b.y, Math.max(8, 0.9 * b.s), 0, Math.PI * 2); ctx.fill();
    ctx.restore();
  }

  function drawFinishGate(ctx, cam, finishZ, t) {
    if (finishZ - cam.pos[2] > 70 || finishZ - cam.pos[2] < 0.9) return;
    const left = project(cam, [-4.85, 2.6, finishZ]), right = project(cam, [4.85, 2.6, finishZ]);
    const topL = project(cam, [-4.85, 5.15, finishZ]), topR = project(cam, [4.85, 5.15, finishZ]);
    if (!left || !right || !topL || !topR) return;
    ctx.save();
    const grad = ctx.createLinearGradient(left.x, 0, right.x, 0);
    grad.addColorStop(0, 'rgba(62,220,255,.22)'); grad.addColorStop(.5, 'rgba(124,120,255,.09)'); grad.addColorStop(1, 'rgba(255,76,112,.22)');
    ctx.globalCompositeOperation = 'lighter';
    ctx.fillStyle = grad;
    ctx.fillRect(left.x, topL.y, right.x - left.x, left.y - topL.y);
    for (const [p, c] of [[left, COL.cyan], [right, COL.red]]) {
      ctx.shadowColor = c; ctx.shadowBlur = 26; ctx.strokeStyle = c; ctx.lineWidth = Math.max(3, 0.24 * p.s);
      ctx.beginPath(); ctx.moveTo(p.x, p.y); ctx.lineTo(p.x, p.y - (p.y - (p === left ? topL.y : topR.y)) + 0); ctx.stroke();
    }
    ctx.shadowColor = COL.cyan; ctx.shadowBlur = 24; ctx.strokeStyle = '#BDF5FF'; ctx.lineWidth = Math.max(3, 0.24 * topL.s);
    ctx.beginPath(); ctx.moveTo(topL.x, topL.y); ctx.lineTo(topR.x, topR.y); ctx.stroke();
    ctx.restore();
  }

  function blit(ctx, img, cx, cy, w, h, rot, alpha) {
    if (!img || !img.complete || w <= 0 || h <= 0) return;
    ctx.save(); ctx.globalAlpha *= alpha === undefined ? 1 : alpha;
    ctx.translate(cx, cy); if (rot) ctx.rotate(rot);
    ctx.drawImage(img, -w / 2, -h / 2, w, h);
    ctx.restore();
  }

  // =====================================================================
  // Hero + blades
  // =====================================================================

  const HERO_BASE_H = 2.62;
  function drawHero(ctx, cam, x, y, z, scaleXY, pose, attackL, attackR, stageTime, fallRot, shadowY, trail, backView) {
    // shadow at ground
    const sh = project(cam, [x, 0.03, z]);
    if (sh) {
      const hgt = Math.max(0, y);
      const f = clamp(1 - hgt / 5, 0, 1);
      ctx.save();
      ctx.fillStyle = 'rgba(0,0,7,' + (0.20 + 0.26 * f) + ')';
      ctx.beginPath(); ctx.ellipse(sh.x, sh.y, (0.72 + 0.35 * f) * sh.s, (0.18 + 0.16 * f) * sh.s, 0, 0, Math.PI * 2); ctx.fill();
      ctx.restore();
    }
    const centerY = y + 1.20 * scaleXY;
    const pc = project(cam, [x, centerY, z]);
    if (!pc) return;
    const spH = 2.62 * scaleXY * pc.s;
    // Gameplay camera is behind the runner -> use the rear-view cutout.
    // The main menu is a front-facing showcase (idle), not a run cycle.
    const prefix = backView ? 'fish_back_' : 'fish_';
    let spriteName = prefix + ((stageTime % 4.1) > 3.92 ? 'idle_1' : 'idle_0');
    if (pose === 'fail') spriteName = prefix + 'fail';
    else if (pose === 'jump') spriteName = prefix + 'jump';
    else if (pose === 'swing_blue') spriteName = prefix + 'swing_blue';
    else if (pose === 'swing_red') spriteName = prefix + 'swing_red';
    else if (pose === 'run') spriteName = prefix + 'run_' + (Math.floor(stageTime * 16) & 7);
    const swing = pose === 'swing_blue' ? -0.10 : (pose === 'swing_red' ? 0.10 : 0);
    const bobPx = (pose === 'run' ? Math.abs(Math.sin(stageTime * 17.27)) * 0.035 : (pose === 'idle' ? Math.sin(stageTime * 2.2) * 0.028 : 0)) * pc.s;
    // The rear cutout includes a hanging tail and is bottom-aligned to the canvas;
    // lower it 20 sprite px so the shoes reach the same ground line as the front view.
    const bodyDrop = backView ? 20 * spH / 512 : 0;

    // ---------- sabers: drawn BEFORE the girl so grips/hilts are occluded by her body ----------
    // 挥砍向前：起手时剑在身侧，攻击峰值的剑尖朝远处的 +Z 前方伸出并因此透视缩短；
    // 不再把剑往身后/下方甩。光剑拖尾也随之指出打击方向。
    const restL = 24 + Math.sin(stageTime * 2.2) * 2.2;
    const restR = -24 - Math.sin(stageTime * 2.2 + 0.8) * 2.2;
    let angL = restL, angR = restR;
    if (pose === 'jump') { angL = 34; angR = -34; }
    if (pose === 'fail') { angL = 62 + Math.sin(stageTime * 15) * 12; angR = -62 + Math.cos(stageTime * 14) * 12; }
    const attDur = 0.23;
    function swingP(t) {
      if (t === null || t === undefined || t < 0) return 0;
      const u = clamp(t / attDur, 0, 1);
      return u < 0.38 ? smooth(u / 0.38) : 1 - smooth((u - 0.38) / 0.62);
    }
    const bladeLen = 1.14 * scaleXY;   // hand -> glowing tip; matches Unity's shortened blade
    function drawBlade(side, ang, timer) {
      const sign = side === 0 ? -1 : 1;
      const handW = [x + sign * 0.40 * scaleXY, centerY - (backView ? 0.569 : 0.465) * scaleXY, z];
      const hand = project(cam, handW);
      if (!hand) return;
      const rad = ang * Math.PI / 180;
      const p = swingP(timer);
      const restTipW = [handW[0] - Math.sin(rad) * bladeLen, handW[1] + Math.cos(rad) * bladeLen, z];
      // 峰值：剑尖朝正前方(+Z)送出，同时从两侧向中间收拢——从背后看到的是向前挥砍。
      const fwdTipW = [handW[0] - sign * bladeLen * 0.20, handW[1] + bladeLen * 0.28, z + bladeLen * 0.92];
      const tipW = [lerp(restTipW[0], fwdTipW[0], p), lerp(restTipW[1], fwdTipW[1], p), lerp(restTipW[2], fwdTipW[2], p)];
      const tip = project(cam, tipW);
      if (!tip) return;
      const dx = tip.x - hand.x, dy = tip.y - hand.y;
      const lenPx = Math.hypot(dx, dy);
      const col = side === 0 ? COL.cyan : COL.red;
      // Trail ribbon
      if (trail && timer !== null && timer !== undefined && timer >= 0) {
        const arr = trail[side];
        const now = performance.now() / 1000;
        arr.push({ x: tip.x, y: tip.y, t: now });
        while (arr.length && now - arr[0].t > 0.19) arr.shift();
      }
      if (trail) {
        const arr = trail[side];
        for (let i = 1; i < arr.length; i++) {
          const a = arr[i - 1], b = arr[i];
          const age = clamp(1 - (performance.now() / 1000 - b.t) / 0.19, 0, 1);
          ctx.save(); ctx.globalCompositeOperation = 'lighter'; ctx.lineCap = 'round';
          // hand.s is already "pixels per world unit" (~60); multiplying by 13 again made a 400px-wide
          // additive stroke that rendered as a giant light ball.  Keep the ribbon blade-thin.
          ctx.strokeStyle = col; ctx.globalAlpha = age * 0.55; ctx.lineWidth = Math.max(1.5, 0.10 * hand.s * age);
          ctx.shadowColor = col; ctx.shadowBlur = 16;
          ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke(); ctx.restore();
        }
      }
      ctx.save();
      ctx.translate(hand.x, hand.y);
      ctx.rotate(Math.atan2(dy, dx) + Math.PI / 2);
      const imgName = side === 0 ? 'blade_blue' : 'blade_red';
      const img = IMG[imgName];
      // 透视：用投影后的剑尖距离决定画面长度（向前伸时自动缩短）。
      const drawH = Math.max(10, lenPx / 0.89);
      const drawW = drawH * 0.20;
      // 只画从剑尖到握点的部分（裁掉图片底部 11% 的手柄），再叠加在人物之前绘制 => 手柄被身体遮挡。
      ctx.shadowColor = col; ctx.shadowBlur = 22;
      ctx.drawImage(img, 0, 0, img.width, img.height * 0.89, -drawW / 2, -drawH * 0.89, drawW, drawH);
      ctx.restore();
    }
    ctx.save();
    ctx.translate(pc.x + swing * 0.55 * pc.s, pc.y - bobPx + bodyDrop);
    if (fallRot) ctx.rotate(fallRot);
    blit(ctx, IMG[spriteName], 0, 0, spH, spH, 0);
    ctx.restore();

    // 剑刃画在人物之上，但图片只取到握点（裁掉底部 11% 的手柄）：看不到浮在身体外的柄，
    // 同时保证向前挥砍时剑尖仍清楚地从人物两侧伸出/向远处刺出。
    drawBlade(0, angL, attackL);
    drawBlade(1, angR, attackR);
  }

  // =====================================================================
  // Menu attract scene
  // =====================================================================
  let menuCamPos = [1.15, 3.35, -7.3], menuCamLook = [-2.05, 1.8, 2.1];
  const menuNotes = [[-1, 1.8, 6, 0], [3, 2.25, 8.5, 1], [-3, 2.6, 12, 1], [1, 2.2, 13.5, 0], [-1, 3.1, 17.5, 0], [3, 1.75, 19, 1], [-3, 2.15, 23, 0], [1, 2.7, 25, 1]];

  function drawNote(ctx, cam, x, y, z, color, sizeMul, alpha) {
    const p = project(cam, [x, y, z]);
    if (!p) return;
    const size = Math.max(10, 1.48 * p.s * (sizeMul || 1));
    const col = color === 0 ? COL.cyan : COL.red;
    ctx.save();
    ctx.globalAlpha = alpha === undefined ? 1 : alpha;
    ctx.globalCompositeOperation = 'lighter';
    const gl = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, size * 1.25);
    gl.addColorStop(0, col); gl.addColorStop(0.36, color === 0 ? 'rgba(62,150,255,.55)' : 'rgba(255,70,110,.55)'); gl.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = gl; ctx.beginPath(); ctx.arc(p.x, p.y, size * 1.25, 0, Math.PI * 2); ctx.fill();
    ctx.restore();
    blit(ctx, IMG[color === 0 ? 'note_blue' : 'note_red'], p.x, p.y, size, size, 0, alpha === undefined ? 1 : alpha);
  }

  function drawMenu(ctx, t) {
    drawSky(ctx, t);
    const pos = [menuCamPos[0] + Math.sin(t * 0.27) * 0.28, menuCamPos[1] + Math.sin(t * 0.4) * 0.12, menuCamPos[2] + Math.sin(t * 0.2) * 0.16];
    const look = [menuCamLook[0] + Math.sin(t * 0.23 + 0.6) * 0.15, menuCamLook[1] + Math.sin(t * 0.31) * 0.08, menuCamLook[2]];
    const cam = makeCamera(pos, look, 42);
    // runway
    for (let r = 15; r >= 0; r--) {
      let mask = 15;
      if (r === 7) mask = 14; if (r === 8) mask = 13; if (r === 9) mask = 7; if (r === 11) mask = 14;
      for (let lane = 3; lane >= 0; lane--) {
        if (!(mask & (1 << lane))) continue;
        const pad = (r === 4 && lane === 2) || (r === 12 && lane === 1);
        const kind = (r === 6 && lane === 3) ? 'U' : ((r === 10 && lane === 0) ? 'D' : 'S');
        drawTile(ctx, cam, (lane - 1.5) * 2, r * 2 + 1, kind, pad);
      }
    }
    // side pylons
    for (let r = 18; r >= 0; r -= 3) {
      drawPylon(ctx, cam, -5.35, r * 2 + 1, COL.cyan, t);
      drawPylon(ctx, cam, 5.35, r * 2 + 1, COL.hotpink, t);
    }
    // floating crystals
    for (let i = menuNotes.length - 1; i >= 0; i--) {
      const n = menuNotes[i];
      drawNote(ctx, cam, n[0], n[1] + Math.sin(t * 2.1 + i * 0.97) * 0.13, n[2], n[3], 1 + 0.04 * Math.sin(t * 3 + i), 1);
    }
    // hero
    drawHero(ctx, cam, 1.0, 0, 2.0, 1.16, 'idle', -1, -1, t, 0, 0, null, false);

    // warm hero spotlight ring
    const sp = project(cam, [1.0, 0.035, 2.0]);
    if (sp) {
      ctx.save(); ctx.globalCompositeOperation = 'lighter';
      const g = ctx.createRadialGradient(sp.x, sp.y, 0, sp.x, sp.y, 2.2 * sp.s);
      g.addColorStop(0, 'rgba(255,213,92,.14)'); g.addColorStop(1, 'rgba(255,213,92,0)');
      ctx.fillStyle = g; ctx.beginPath(); ctx.ellipse(sp.x, sp.y, 2.2 * sp.s, 0.8 * sp.s, 0, 0, Math.PI * 2); ctx.fill();
      ctx.strokeStyle = 'rgba(255,213,92,.35)'; ctx.lineWidth = 2; ctx.beginPath(); ctx.ellipse(sp.x, sp.y, 1.9 * sp.s, 0.66 * sp.s, 0, 0, Math.PI * 2); ctx.stroke();
      ctx.restore();
    }
    // floating light motes
    ctx.save(); ctx.globalCompositeOperation = 'lighter';
    for (let i = 0; i < 22; i++) {
      const mx = ((i * 197 + Math.sin(t * 0.4 + i) * 40) % 1500) - 120;
      const my = 220 + ((i * 83 + Math.cos(t * 0.5 + i * 0.7) * 28) % 620);
      const rr = 3 + (i % 4) * 3;
      const g = ctx.createRadialGradient(mx, my, 0, mx, my, rr * 4);
      g.addColorStop(0, i % 2 ? 'rgba(62,220,255,.42)' : 'rgba(255,130,204,.34)'); g.addColorStop(1, 'rgba(0,0,0,0)');
      ctx.fillStyle = g; ctx.beginPath(); ctx.arc(mx, my, rr * 4, 0, Math.PI * 2); ctx.fill();
    }
    ctx.restore();
  }

  // =====================================================================
  // Gameplay scene
  // =====================================================================
  function drawHoldBar(ctx, cam, g, nv) {
    const x = (nv.data.lane - 5) * 2, h = nv.data.height || 1.32;
    const b0 = nv.data.beat, b1 = b0 + nv.data.lengthBeats;
    const nowBeat = g.beat;
    const passed = nv.state === 'holding' ? clamp(nowBeat, b0, b1) : b0;
    const col = nv.data.color === 0 ? '62,220,255' : '255,76,112';
    const base = nv.data.color === 0 ? COL.cyan : COL.red;
    ctx.save(); ctx.globalCompositeOperation = 'lighter'; ctx.lineCap = 'round';
    const pts = [];
    for (let i = 0; i <= 18; i++) {
      const b = passed + (b1 - passed) * i / 18;
      const p = project(cam, [x, h, g.zOfBeat(b)]);
      if (p) pts.push(p);
    }
    if (pts.length > 1) {
      const mid = pts[Math.floor(pts.length / 2)];
      const w = Math.max(5, 0.46 * mid.s);
      ctx.shadowColor = base; ctx.shadowBlur = 20;
      ctx.strokeStyle = 'rgba(' + col + ',.38)'; ctx.lineWidth = w * 1.7;
      ctx.beginPath(); ctx.moveTo(pts[0].x, pts[0].y); for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y); ctx.stroke();
      ctx.strokeStyle = 'rgba(' + col + ',.9)'; ctx.lineWidth = w;
      ctx.beginPath(); ctx.moveTo(pts[0].x, pts[0].y); for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y); ctx.stroke();
      ctx.shadowBlur = 0; ctx.strokeStyle = 'rgba(255,255,255,.72)'; ctx.lineWidth = Math.max(1.5, w * 0.18);
      ctx.beginPath(); ctx.moveTo(pts[0].x, pts[0].y); for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y); ctx.stroke();
    }
    ctx.restore();
    // 尾端水晶（长条起点）与亮边
    const hp = project(cam, [x, h, g.zOfBeat(b0)]);
    if (hp) drawNote(ctx, cam, x, h, g.zOfBeat(b0), nv.data.color, 1.02, nv.state === 'holding' ? 0.55 : 1);
    // 终点微光标记
    const ep = project(cam, [x, h, g.zOfBeat(b1)]);
    if (ep) {
      ctx.save(); ctx.globalCompositeOperation = 'lighter'; ctx.globalAlpha = 0.8;
      const gr = ctx.createRadialGradient(ep.x, ep.y, 0, ep.x, ep.y, Math.max(6, 0.42 * ep.s));
      gr.addColorStop(0, base); gr.addColorStop(1, 'rgba(0,0,0,0)'); ctx.fillStyle = gr;
      ctx.beginPath(); ctx.arc(ep.x, ep.y, Math.max(6, 0.42 * ep.s), 0, Math.PI * 2); ctx.fill(); ctx.restore();
    }
  }
  function drawShards(ctx, cam, g) {
    if (!g.shards || !g.shards.length) return;
    ctx.save();
    for (const s of g.shards) {
      const pr = project(cam, [s.x, s.y, s.z]); if (!pr) continue;
      const a = clamp(s.life / s.maxLife, 0, 1), sz = Math.max(2, s.size * pr.s);
      ctx.save(); ctx.translate(pr.x, pr.y); ctx.rotate(s.rot); ctx.globalAlpha = a;
      ctx.fillStyle = s.color; ctx.shadowColor = s.color; ctx.shadowBlur = 12;
      ctx.beginPath(); ctx.moveTo(0, -sz); ctx.lineTo(sz * 0.86, sz * 0.42); ctx.lineTo(-sz * 0.2, sz * 0.28); ctx.lineTo(-sz * 0.72, sz * 0.78); ctx.closePath(); ctx.fill();
      ctx.strokeStyle = 'rgba(255,255,255,.85)'; ctx.lineWidth = Math.max(1, sz * 0.09); ctx.beginPath(); ctx.moveTo(0, -sz); ctx.lineTo(0, sz * 0.35); ctx.stroke();
      ctx.restore();
    }
    ctx.restore();
  }
  function drawSlashFX(ctx, cam, g) {
    if (!g.slashes || !g.slashes.length) return;
    for (const s of g.slashes) {
      const p = project(cam, [s.x, s.y, s.z]); if (!p) continue;
      const u = clamp(s.t / s.dur, 0, 1), a = 1 - u, dir = s.side === 0 ? -1 : 1;
      const rad = Math.max(12, p.s * 1.08 * (0.86 + 0.22 * u));
      ctx.save(); ctx.translate(p.x, p.y); ctx.rotate(dir * 0.46);
      ctx.globalCompositeOperation = 'lighter'; ctx.globalAlpha = a * (s.strength || 1); ctx.lineCap = 'round';
      const col = s.side === 0 ? COL.cyan : COL.red;
      ctx.shadowColor = col; ctx.shadowBlur = 26;
      ctx.strokeStyle = col; ctx.lineWidth = Math.max(2, rad * 0.16); ctx.beginPath();
      if (dir > 0) ctx.arc(0, 0, rad, -1.22, 0.25 + 0.45 * u); else ctx.arc(0, 0, rad, Math.PI - 0.25 - 0.45 * u, Math.PI + 1.22);
      ctx.stroke();
      ctx.shadowBlur = 6; ctx.strokeStyle = 'rgba(255,255,255,.95)'; ctx.lineWidth = Math.max(1, rad * 0.045); ctx.beginPath();
      if (dir > 0) ctx.arc(0, 0, rad * 1.025, -1.12, 0.16 + 0.45 * u); else ctx.arc(0, 0, rad * 1.025, Math.PI - 0.16 - 0.45 * u, Math.PI + 1.12);
      ctx.stroke();
      ctx.restore();
    }
  }
  function drawGame(ctx, g) {
    drawSky(ctx, g.stageTime);
    const cam = makeCamera(g.camPos, g.camLook, g.camFov);
    const rowStep = g.chart.rowStepBeats;
    const chart = g.chart;
    const beat = g.beat;
    const curRow = Math.floor(beat / rowStep + 0.0001);
    const rowStart = Math.max(0, curRow - 3);
    const rowEnd = Math.min(chart.rows.length - 1, curRow + 25);

    // speed streaks (subtle, only while running)
    if (g.running && !g.finished && !g.falling) {
      ctx.save(); ctx.globalCompositeOperation = 'lighter';
      for (let i = 0; i < 14; i++) {
        const ph = ((g.stageTime * (0.42 + (i % 5) * 0.09) + i * 0.37) % 1);
        const side = i % 2 ? 1 : -1;
        const sx = 960 + side * (480 + i * 37) + Math.sin(i * 3.3) * 90;
        const sy = 350 + ((i * 73) % 420);
        const len = 40 + ph * 150;
        const grad = ctx.createLinearGradient(sx, sy, sx + side * 30, sy + len);
        grad.addColorStop(0, 'rgba(130,190,255,0)'); grad.addColorStop(0.5, 'rgba(130,200,255,' + (0.12 * Math.sin(ph * Math.PI)) + ')'); grad.addColorStop(1, 'rgba(130,190,255,0)');
        ctx.strokeStyle = grad; ctx.lineWidth = 1.6; ctx.beginPath(); ctx.moveTo(sx, sy); ctx.lineTo(sx + side * 26, sy + len); ctx.stroke();
      }
      ctx.restore();
    }

    const laneLo = 3 - (chart.leftExtra || 0), laneHi = 7 + (chart.rightExtra || 0), rmu = g.runMul || 1;
    // 出发地砖：从第一帧（倒计时尚未开始）起，身后就有实心灯带一直延伸到倒计时起点，不再做入场掉落。
    if (g.showIntroDeck && chart === g.chart) {
      for (let r = -10; r <= -1; r++) for (let lane = laneHi; lane >= laneLo; lane--)
        drawTile(ctx, cam, (lane - 5) * 2, (r * 2 + 1) * rmu, 'S', false, { alpha: 0.96 });
      const dp = project(cam, [g.playerX, 0.04, -2.2 * rmu]);
      if (dp) {
        ctx.save(); ctx.globalCompositeOperation = 'lighter';
        const gr = ctx.createRadialGradient(dp.x, dp.y, 0, dp.x, dp.y, dp.s * 2.6);
        gr.addColorStop(0, 'rgba(110,235,255,.34)'); gr.addColorStop(0.55, 'rgba(90,120,255,.13)'); gr.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = gr; ctx.beginPath(); ctx.ellipse(dp.x, dp.y, dp.s * 2.8, dp.s * 0.96, 0, 0, Math.PI * 2); ctx.fill(); ctx.restore();
      }
    }
    // tiles: far → near, with drop/fly and disappear animations
    for (let r = rowEnd; r >= rowStart; r--) {
      const row = chart.rows[r];
      if (!row || row.mask === 0) continue;
      const fx = (row.fx || 'SSSSSSSSSSS').padEnd(11, 'S');
      for (let lane = laneHi; lane >= laneLo; lane--) {
        if (!(row.mask & (1 << lane))) continue;
        const kind = fx[lane] === 'D' ? 'D' : (fx[lane] === 'U' ? 'U' : 'S');
        const pad = g.padSet.has(r * 11 + lane);
        let yOff = 0, sc = 1, jx = 0, alpha = 1, drawIt = true;
        if (kind !== 'S') {
          const trigBeat = r * rowStep + (kind === 'D' ? 0.76 : 0.55) * rowStep;
          const dec = g.fxTime.get(r * 11 + lane);
          const elapsed = dec === undefined ? -1 : g.stageTime - dec;
          if (elapsed >= 0) {
            if (kind === 'D') {
              if (elapsed < 0.15) { jx = Math.sin(elapsed * 78 + r + lane) * 0.085; }
              else {
                const tt = elapsed - 0.15;
                yOff = 1.05 * tt - 12 * tt * tt; jx = Math.sin(tt * 13 + lane) * 0.25 * Math.min(1, tt); sc = Math.max(0.02, 1 - tt * 0.18); alpha = clamp(1 - tt * 1.25, 0, 1);
                if (yOff < -8 || tt > 0.9) drawIt = false;
              }
            } else {
              if (elapsed < 0.11) { jx = Math.sin(elapsed * 30) * 0.03; }
              else {
                const tt = elapsed - 0.11;
                yOff = 2.4 * tt + 7.25 * tt * tt; sc = Math.max(0.02, 1 - Math.max(0, tt - 0.38) * 1.35); alpha = clamp(1 - Math.max(0, tt - 0.4) * 0.65, 0, 1);
                if (tt > 0.95) drawIt = false;
              }
            }
          }
        }
        if (drawIt) drawTile(ctx, cam, (lane - 5) * 2, (r * 2 + 1) * rmu, kind, pad, { yOff, scale: sc, jx, alpha });
      }
    }
    // pylons and finish gate
    for (let r = Math.floor((rowEnd + 6) / 8) * 8; r >= 0; r -= 8) {
      if (r > rowEnd + 8) continue;
      drawPylon(ctx, cam, (laneLo - 5) * 2 - 1.35, (r * 2 + 1) * rmu, COL.cyan, g.stageTime);
      drawPylon(ctx, cam, (laneHi - 5) * 2 + 1.35, (r * 2 + 1) * rmu, COL.hotpink, g.stageTime);
    }
    drawFinishGate(ctx, cam, g.zOfBeat(chart.lengthBeats) + 2.0 * rmu, g.stageTime);

    // air beams
    ctx.save(); ctx.globalCompositeOperation = 'lighter';
    for (const nv of g.notes) {
      if (nv.state !== 'pending' || nv.data.height < 1.9) continue;
      const bt = nv.data.beat * g.spb;
      if (bt < g.chartTime - 0.5 || bt > g.chartTime + 4.5) continue;
      const x = (nv.data.lane - 5) * 2;
      const a = project(cam, [x, 0.1, g.zOfBeat(nv.data.beat)]), b = project(cam, [x, nv.data.height, g.zOfBeat(nv.data.beat)]);
      if (a && b) {
        const grad = ctx.createLinearGradient(0, a.y, 0, b.y);
        const c = nv.data.color === 0 ? '62,220,255' : '255,76,112';
        grad.addColorStop(0, 'rgba(' + c + ',0)'); grad.addColorStop(0.6, 'rgba(' + c + ',.16)'); grad.addColorStop(1, 'rgba(' + c + ',0)');
        ctx.strokeStyle = grad; ctx.lineWidth = Math.max(1.5, 0.045 * a.s); ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
      }
    }
    ctx.restore();

    // notes (pending + missed fading)
    const visibleNotes = g.notes.slice().sort((a, b) => b.data.beat - a.data.beat);
    for (const nv of visibleNotes) {
      if (nv.state === 'hit' || nv.state === 'bad') continue;
      const z = g.zOfBeat(nv.data.beat);
      if (z > cam.pos[2] + 70 * rmu || g.zOfBeat(nv.data.beat + (nv.data.lengthBeats || 0)) < cam.pos[2] + 0.6) { if (nv.state !== 'holding') continue; }
      if (nv.data.hold) {
        if (nv.state === 'pending' || nv.state === 'holding') drawHoldBar(ctx, cam, g, nv);
        else if (nv.state === 'missed' && g.stageTime - nv.stateTime < 0.24) {
          const u = clamp((g.stageTime - nv.stateTime) / 0.24, 0, 1);
          drawNote(ctx, cam, (nv.data.lane - 5) * 2, nv.data.height - u * 0.3, z, nv.data.color, 1 - u * 0.6, 1 - u);
        }
        continue;
      }
      if (nv.state === 'pending') {
        const bob = Math.sin(g.stageTime * 2.6 + nv.phase) * 0.075;
        const pulse = 1 + 0.045 * Math.sin(g.stageTime * 4 + nv.phase);
        drawNote(ctx, cam, (nv.data.lane - 5) * 2, nv.data.height + bob, z, nv.data.color, pulse, 1);
      } else if (nv.state === 'missed' && g.stageTime - nv.stateTime < 0.3) {
        const u = clamp((g.stageTime - nv.stateTime) / 0.3, 0, 1);
        drawNote(ctx, cam, (nv.data.lane - 5) * 2, nv.data.height - u * 0.4, z, nv.data.color, 1 - u * 0.7, 1 - u);
      }
    }
    drawShards(ctx, cam, g);

    // particles (additive)
    if (g.particles.length) {
      ctx.save(); ctx.globalCompositeOperation = 'lighter';
      for (const p of g.particles) {
        const pr = project(cam, [p.x, p.y, p.z]);
        if (!pr) continue;
        ctx.globalAlpha = clamp(p.life / p.maxLife, 0, 1) * 0.9;
        ctx.fillStyle = p.color;
        ctx.beginPath(); ctx.arc(pr.x, pr.y, Math.max(1.5, p.size * pr.s), 0, Math.PI * 2); ctx.fill();
      }
      ctx.restore();
    }

    // hero (pose / attack states)
    let pose = 'run';
    if (g.falling) pose = 'fail';
    else if (!g.running) pose = 'idle';
    else if (g.inAir) pose = 'jump';
    if (g.attack[0] >= 0 && g.attack[0] < 0.17) pose = 'swing_blue';
    else if (g.attack[1] >= 0 && g.attack[1] < 0.17) pose = 'swing_red';
    const fallDir = g.fallVx < 0 ? 1 : (g.fallVx > 0 ? -1 : 1);
    const fallRot = g.falling ? clamp(g.fallTime * 1.35, 0, 1) * (-0.56 * fallDir) + Math.sin(g.stageTime * 13) * 0.06 : 0;
    drawHero(ctx, cam, g.playerX, g.playerY + (g.introY || 0), g.z, 1.0, pose,
      g.attack[0], g.attack[1], g.stageTime, fallRot, 0, g.trails, true);
  }

  window.World = { W, H, drawMenu, drawGame, makeCamera, project, drawNote, drawHero, drawTile, drawSky, COL };
})();
