/* ============================================================
   萌站工坊 · 导出网站脚本
   功能：装饰动效（花瓣 / 星光）、区块入场动画、预览 iframe 的滚动位置记忆
   纯原生 JS，无任何外部依赖
   ============================================================ */
(function () {
  'use strict';

  var doc = document.documentElement;
  doc.classList.add('js-anim');

  var inFrame = false;
  try {
    inFrame = window.self !== window.top;
  } catch (e) {
    inFrame = true;
  }

  var reduceMotion = false;
  try {
    reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  } catch (e) {
    reduceMotion = false;
  }

/* @moesite:part:fx-particles:start */
  /* ---------- 粒子填充：飘落花瓣 / 闪烁星光 ---------- */
  function fxParticleOpts(el) {
    if (!el || !el.getAttribute) return {};
    return {
      count: el.getAttribute('data-fx-count') || '',
      speed: el.getAttribute('data-fx-speed') || '',
      color: el.getAttribute('data-fx-color') || '',
    };
  }

  function fillParticles(layer, mode, opts) {
    if (!layer) return;
    opts = opts || {};
    var defCount = mode === 'stars' ? 26 : 14;
    var count = parseInt(opts.count, 10);
    if (isNaN(count) || count < 1) count = defCount;
    count = Math.max(1, Math.min(120, count));
    var speed = parseFloat(opts.speed);
    if (!isFinite(speed) || speed <= 0) speed = 1;
    speed = Math.max(0.2, Math.min(4, speed));
    var color = (opts.color || '').trim();
    var frag = document.createDocumentFragment();
    for (var i = 0; i < count; i++) {
      var el = document.createElement('span');
      if (mode === 'stars') {
        el.className = 'fx-star' + (i % 3 === 0 ? ' alt' : '');
        el.style.left = (Math.random() * 100).toFixed(2) + '%';
        el.style.top = (Math.random() * 100).toFixed(2) + '%';
        el.style.setProperty('--s', (6 + Math.random() * 12).toFixed(1) + 'px');
        el.style.setProperty('--d', ((2.6 + Math.random() * 3.4) / speed).toFixed(2) + 's');
        el.style.setProperty('--dl', (-Math.random() * 5).toFixed(2) + 's');
        if (color) el.style.background = 'linear-gradient(135deg, #ffffff, ' + color + ')';
      } else {
        el.className = 'fx-petal';
        el.style.left = (Math.random() * 100).toFixed(2) + '%';
        el.style.setProperty('--s', (9 + Math.random() * 11).toFixed(1) + 'px');
        el.style.setProperty('--d', ((9 + Math.random() * 10) / speed).toFixed(2) + 's');
        el.style.setProperty('--dl', (-Math.random() * 16).toFixed(2) + 's');
        el.style.setProperty('--drift', (-80 + Math.random() * 180).toFixed(0) + 'px');
        el.style.opacity = (0.4 + Math.random() * 0.45).toFixed(2);
        if (color) el.style.background = color;
      }
      frag.appendChild(el);
    }
    layer.appendChild(frag);
  }
/* @moesite:part:fx-particles:end */

/* @moesite:part:fx-deco:start */
  /* ---------- 站点装饰层：飘落花瓣 / 闪烁星光 ---------- */
  function buildFx() {
    var layer = document.getElementById('fx-layer');
    if (!layer) return;
    var mode = layer.getAttribute('data-fx') || 'none';
    if (mode === 'none' || reduceMotion) return;
    fillParticles(layer, mode);
  }
/* @moesite:part:fx-deco:end */

/* @moesite:part:fx-setup:start */
  /* ---------- 效果库区块特效 ---------- */
  function setupEffects() {
    var els = document.querySelectorAll('[data-fx-effect]');
    for (var i = 0; i < els.length; i++) {
      var el = els[i];
      var kind = el.getAttribute('data-fx-effect');
      if (kind === 'typewriter') {
        var textEl = el.querySelector('.fx-type-text');
        if (!textEl) continue;
        var s = textEl.textContent || '';
        var units = 0;
        for (var c = 0; c < s.length; c++) {
          units += s.charCodeAt(c) > 255 ? 2 : 1;
        }
        textEl.style.setProperty('--fx-units', String(Math.max(1, units)));
        el.classList.add('is-typing');
      } else if (kind === 'custom') {
        var cfg = fxParseConfig(el.getAttribute('data-fx-config') || '');
        if (cfg) {
          if (el.getAttribute('data-fx-bg') === '1') fxBgStart(el, cfg);
          else fxCustomRun(el, cfg, null, true);
        }
      } else if (kind === 'petals' || kind === 'stars') {
        if (!reduceMotion) fillParticles(el, kind, fxParticleOpts(el));
      } else if (kind === 'cursor-glow') {
        if (reduceMotion) continue;
        (function (glow) {
          var gs = parseInt(glow.getAttribute('data-fx-size') || '', 10);
          if (gs >= 12 && gs <= 200) {
            glow.style.width = gs + 'px';
            glow.style.height = gs + 'px';
            glow.style.margin = -gs / 2 + 'px 0 0 ' + -gs / 2 + 'px';
          }
          var gc = (glow.getAttribute('data-fx-color') || '').trim();
          if (gc) glow.style.background = 'radial-gradient(circle, ' + gc + ' 0%, transparent 70%)';
          glow.classList.add('is-on');
          var raf = 0;
          var tx = 0;
          var ty = 0;
          document.addEventListener(
            'pointermove',
            function (ev) {
              tx = ev.clientX;
              ty = ev.clientY;
              if (raf) return;
              raf = window.requestAnimationFrame(function () {
                raf = 0;
                glow.style.transform = 'translate3d(' + tx + 'px,' + ty + 'px,0)';
              });
            },
            { passive: true }
          );
        })(el);
      }
    }
  }
/* @moesite:part:fx-setup:end */

/* @moesite:part:fx-runtime:start */
  /* ---------- 按钮交互：可视化点击逻辑 / 点击动画 ---------- */
  function fxFind(sel) {
    if (!sel) return null;
    try {
      return document.querySelector(sel);
    } catch (e) {
      return null;
    }
  }

  function fxShowToast(msg) {
    try {
      var t = document.createElement('div');
      t.className = 'fx-toast';
      t.textContent = msg || '';
      document.body.appendChild(t);
      window.requestAnimationFrame(function () {
        t.classList.add('is-show');
      });
      window.setTimeout(function () {
        t.classList.remove('is-show');
      }, 1700);
      window.setTimeout(function () {
        if (t.parentNode) t.parentNode.removeChild(t);
      }, 2100);
    } catch (e) {}
  }

  function fxCopyText(text) {
    var value = text || '';
    function fallback() {
      try {
        var ta = document.createElement('textarea');
        ta.value = value;
        ta.style.position = 'fixed';
        ta.style.opacity = '0';
        ta.style.left = '-9999px';
        document.body.appendChild(ta);
        ta.select();
        var ok = document.execCommand('copy');
        document.body.removeChild(ta);
        fxShowToast(ok ? '已复制：' + value : '复制失败，请手动复制');
      } catch (e) {
        fxShowToast('复制失败，请手动复制');
      }
    }
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(value).then(
          function () {
            fxShowToast('已复制：' + value);
          },
          fallback
        );
        return;
      }
    } catch (e) {}
    fallback();
  }

  function fxBurst(btn, kind, color, ev) {
    if (reduceMotion) return;
    try {
      var r = btn.getBoundingClientRect();
      var cx = ev && ev.clientX ? ev.clientX : r.left + r.width / 2;
      var cy = ev && ev.clientY ? ev.clientY : r.top + r.height / 2;
      var cs = window.getComputedStyle(document.documentElement);
      var primary = (cs.getPropertyValue('--primary') || '#ff6fa5').trim() || '#ff6fa5';
      var accent = (cs.getPropertyValue('--accent') || '#8b7cf5').trim() || '#8b7cf5';
      var palette = color
        ? [color, primary, accent, '#ffb703', '#ff6fa5']
        : [primary, accent, '#ffb703', '#ff6fa5', '#6f8cff'];
      var wrap = document.createElement('div');
      wrap.className = 'fx-burst fx-burst-' + kind;
      wrap.style.left = cx + 'px';
      wrap.style.top = cy + 'px';
      var count = kind === 'confetti' ? 22 : 14;
      for (var i = 0; i < count; i++) {
        var p = document.createElement('span');
        p.className = 'fx-burst-particle';
        if (kind === 'hearts') p.textContent = i % 2 ? '♥' : '♡';
        var angle = -Math.PI / 2 + (Math.random() - 0.5) * (kind === 'confetti' ? 2.6 : 2.0);
        var dist = 55 + Math.random() * 95;
        var dx = Math.cos(angle) * dist;
        var dy = Math.sin(angle) * dist + (kind === 'confetti' ? 55 : 24);
        p.style.setProperty('--fx-dx', dx.toFixed(1) + 'px');
        p.style.setProperty('--fx-dy', dy.toFixed(1) + 'px');
        p.style.setProperty('--fx-rot', ((Math.random() * 540 - 270) | 0) + 'deg');
        p.style.setProperty('--fx-delay', (Math.random() * 0.08).toFixed(2) + 's');
        p.style.setProperty('--fx-color', palette[(Math.random() * palette.length) | 0]);
        if (kind === 'confetti') {
          p.style.width = (6 + Math.random() * 6).toFixed(0) + 'px';
          p.style.height = (8 + Math.random() * 8).toFixed(0) + 'px';
          if (Math.random() > 0.5) p.style.borderRadius = '50%';
        } else if (kind === 'hearts') {
          p.style.setProperty('--fx-size', (13 + Math.random() * 10).toFixed(0) + 'px');
        }
        wrap.appendChild(p);
      }
      document.body.appendChild(wrap);
      window.setTimeout(function () {
        if (wrap.parentNode) wrap.parentNode.removeChild(wrap);
      }, 1600);
    } catch (e) {}
  }

  function fxButtonAnim(btn, kind, color, ev) {
    if (!kind || kind === 'none' || reduceMotion) return;
    if (kind === 'ripple') {
      try {
        var r = btn.getBoundingClientRect();
        var x = ev && ev.clientX ? ev.clientX : r.left + r.width / 2;
        var y = ev && ev.clientY ? ev.clientY : r.top + r.height / 2;
        var rip = document.createElement('span');
        rip.className = 'fx-ripple';
        rip.style.left = x + 'px';
        rip.style.top = y + 'px';
        if (color) rip.style.setProperty('--fx-color', color);
        document.body.appendChild(rip);
        window.setTimeout(function () {
          if (rip.parentNode) rip.parentNode.removeChild(rip);
        }, 760);
      } catch (e) {}
      return;
    }
    if (kind === 'confetti' || kind === 'hearts' || kind === 'stars') {
      fxBurst(btn, kind, color, ev);
      return;
    }
    var cls = 'fx-btn-' + kind;
    var all = ['fx-btn-bounce', 'fx-btn-shake', 'fx-btn-pulse', 'fx-btn-spin', 'fx-btn-swing'];
    try {
      all.forEach(function (c) {
        btn.classList.remove(c);
      });
      void btn.offsetWidth;
      btn.classList.add(cls);
      window.setTimeout(function () {
        btn.classList.remove(cls);
      }, 950);
    } catch (e) {}
  }

  /* ---------- 按钮本体运动（颜色 / 大小 / 位置，可组合） ---------- */
  function fxButtonMotion(btn) {
    if (!btn || reduceMotion) return;
    var color = btn.getAttribute('data-motion-color') || '';
    var scale = parseInt(btn.getAttribute('data-motion-scale') || '0', 10);
    var scaleMs = parseInt(btn.getAttribute('data-motion-scale-ms') || '500', 10);
    var move = btn.getAttribute('data-motion-move') || '';
    var dist = parseInt(btn.getAttribute('data-motion-distance') || '12', 10);
    var moveMs = parseInt(btn.getAttribute('data-motion-move-ms') || '500', 10);
    if (color) {
      try {
        var colorMs = parseInt(btn.getAttribute('data-motion-color-ms') || '650', 10);
        var r = btn.getBoundingClientRect();
        var cs = window.getComputedStyle(btn);
        var tint = document.createElement('div');
        tint.className = 'fx-btn-tint';
        tint.style.left = r.left + 'px';
        tint.style.top = r.top + 'px';
        tint.style.width = r.width + 'px';
        tint.style.height = r.height + 'px';
        tint.style.borderRadius = cs.borderRadius || '12px';
        tint.style.background = color;
        document.body.appendChild(tint);
        var dur = Math.max(150, colorMs || 650);
        if (tint.animate) {
          tint.animate(
            [
              { opacity: 0 },
              { opacity: 0.68, offset: 0.35 },
              { opacity: 0.3, offset: 0.65 },
              { opacity: 0 },
            ],
            { duration: dur, easing: 'ease-out' }
          );
        } else {
          tint.style.transition = 'opacity ' + dur + 'ms ease';
          tint.style.opacity = '0.5';
        }
        window.setTimeout(function () {
          if (tint.parentNode) tint.parentNode.removeChild(tint);
        }, dur + 120);
      } catch (e) {}
    }
    if (!scale && !move) return;
    try {
      if (!btn.animate) return;
      var factor = scale ? 1 + Math.max(0, Math.min(50, scale - 100)) / 100 : 1;
      var sDur = Math.max(100, scaleMs);
      var mDur = Math.max(100, moveMs);
      var total = Math.max(scale ? sDur : 0, move ? mDur : 0);
      if (total <= 0) return;
      var frames = [];
      var steps = 16;
      for (var i = 0; i <= steps; i++) {
        var t = i / steps;
        var sc = 1;
        var mx = 0;
        var my = 0;
        if (scale) {
          var ps = Math.min(1, (t * total) / sDur);
          sc = 1 + (factor - 1) * Math.sin(Math.PI * ps);
        }
        if (move) {
          var pm = Math.min(1, (t * total) / mDur);
          var amp = Math.sin(Math.PI * pm);
          if (move === 'shake') {
            mx = Math.sin(pm * Math.PI * 4) * (1 - pm * 0.2) * dist;
          } else if (move === 'up') {
            my = -amp * dist;
          } else if (move === 'down') {
            my = amp * dist;
          } else if (move === 'left') {
            mx = -amp * dist;
          } else if (move === 'right') {
            mx = amp * dist;
          } else {
            my = -Math.abs(Math.sin(Math.PI * pm)) * dist;
          }
        }
        frames.push({
          transform: 'translate(' + mx.toFixed(2) + 'px,' + my.toFixed(2) + 'px) scale(' + sc.toFixed(3) + ')',
        });
      }
      btn.animate(frames, { duration: total, easing: 'ease-out' });
    } catch (e) {}
  }

  /* ---------- 站点积木逻辑运行时（MoeSite.*）：与 WPF 积木编辑器编译出的代码配套 ---------- */
  function fxFindIn(el, sel) {
    if (!sel) return null;
    try {
      if (el && el.querySelector) {
        var inner = el.querySelector(sel);
        if (inner) return inner;
      }
      return document.querySelector(sel);
    } catch (e) {
      return null;
    }
  }

  function fxMotionColor(el, color, ms) {
    if (!el || !color || reduceMotion) return;
    try {
      var dur = Math.max(150, parseInt(ms || '650', 10) || 650);
      var r = el.getBoundingClientRect();
      var cs = window.getComputedStyle(el);
      var tint = document.createElement('div');
      tint.className = 'fx-btn-tint';
      tint.style.left = r.left + 'px';
      tint.style.top = r.top + 'px';
      tint.style.width = r.width + 'px';
      tint.style.height = r.height + 'px';
      tint.style.borderRadius = cs.borderRadius || '12px';
      tint.style.background = color;
      document.body.appendChild(tint);
      if (tint.animate) {
        tint.animate(
          [
            { opacity: 0 },
            { opacity: 0.68, offset: 0.35 },
            { opacity: 0.3, offset: 0.65 },
            { opacity: 0 },
          ],
          { duration: dur, easing: 'ease-out' }
        );
      } else {
        tint.style.transition = 'opacity ' + dur + 'ms ease';
        tint.style.opacity = '0.5';
      }
      window.setTimeout(function () {
        if (tint.parentNode) tint.parentNode.removeChild(tint);
      }, dur + 120);
    } catch (e) {}
  }

  function fxMotionTransform(el, scale, scaleMs, move, dist, moveMs) {
    if (!el || reduceMotion) return;
    try {
      if (!el.animate) return;
      var factor = scale ? 1 + Math.max(0, Math.min(60, scale - 100)) / 100 : 1;
      var sDur = Math.max(100, parseInt(scaleMs || '500', 10) || 500);
      var mDur = Math.max(100, parseInt(moveMs || '500', 10) || 500);
      var total = Math.max(scale ? sDur : 0, move ? mDur : 0);
      if (total <= 0) return;
      var d = Math.max(2, Math.min(80, parseInt(dist || '12', 10) || 12));
      var frames = [];
      var steps = 16;
      for (var i = 0; i <= steps; i++) {
        var t = i / steps;
        var sc = 1;
        var mx = 0;
        var my = 0;
        if (scale) {
          var ps = Math.min(1, (t * total) / sDur);
          sc = 1 + (factor - 1) * Math.sin(Math.PI * ps);
        }
        if (move) {
          var pm = Math.min(1, (t * total) / mDur);
          var amp = Math.sin(Math.PI * pm);
          if (move === 'shake') mx = Math.sin(pm * Math.PI * 4) * (1 - pm * 0.2) * d;
          else if (move === 'up') my = -amp * d;
          else if (move === 'down') my = amp * d;
          else if (move === 'left') mx = -amp * d;
          else if (move === 'right') mx = amp * d;
          else my = -Math.abs(Math.sin(Math.PI * pm)) * d;
        }
        frames.push({
          transform: 'translate(' + mx.toFixed(2) + 'px,' + my.toFixed(2) + 'px) scale(' + sc.toFixed(3) + ')',
        });
      }
      el.animate(frames, { duration: total, easing: 'ease-out' });
    } catch (e) {}
  }

  /* ---------- 组件专属交互运行时（按组件功能定制的积木会调用这些方法） ---------- */
  function fxPart(el, sel) {
    if (!el) return null;
    if (!sel) return el;
    try {
      return el.querySelector(sel) || el;
    } catch (e) {
      return el;
    }
  }

  function fxOwnTarget(el) {
    if (!el) return null;
    if (el.querySelector) {
      var t = el.querySelector('.heading, .paragraph, .quote-text, .card-title, .card-text, .btn-label');
      if (t) return t;
    }
    return el;
  }

  function fxSetOwnText(el, text) {
    var t = fxOwnTarget(el);
    if (t) {
      t.__fxTypeOrig = null;
      t.textContent = text == null ? '' : String(text);
    }
  }

  function fxRetype(el, speed) {
    var t = fxOwnTarget(el);
    if (!t || reduceMotion) return;
    if (t.__fxTypeTimer) {
      window.clearInterval(t.__fxTypeTimer);
      t.__fxTypeTimer = 0;
    }
    var text = t.__fxTypeOrig != null ? t.__fxTypeOrig : t.textContent || '';
    t.__fxTypeOrig = text;
    t.textContent = '';
    t.classList.add('fx-retyping');
    var i = 0;
    t.__fxTypeTimer = window.setInterval(function () {
      i++;
      t.textContent = text.slice(0, i);
      if (i >= text.length) {
        window.clearInterval(t.__fxTypeTimer);
        t.__fxTypeTimer = 0;
        t.classList.remove('fx-retyping');
      }
    }, Math.max(28, parseInt(speed || '55', 10) || 55));
  }

  function fxTogglePartClass(el, sel, cls) {
    var t = fxPart(el, sel);
    if (!t || !cls) return;
    t.classList.toggle(cls);
  }

  function fxSwapImage(el, url) {
    if (!url) return;
    var img = el && el.querySelector ? el.querySelector('img') : null;
    if (img) img.src = url;
  }

  function fxImageZoom(el, pct, ms) {
    var img = el && el.querySelector ? el.querySelector('img') : null;
    if (!img) return;
    var on = img.getAttribute('data-fx-zoom') === '1';
    img.style.transition = 'transform ' + Math.max(120, parseInt(ms || '500', 10) || 500) + 'ms cubic-bezier(.28,.84,.42,1)';
    img.style.transform = on ? '' : 'scale(' + (Math.max(105, parseInt(pct || '125', 10) || 125) / 100).toFixed(3) + ')';
    img.setAttribute('data-fx-zoom', on ? '0' : '1');
  }

  function fxSpinPart(el, sel, deg, ms) {
    var t = fxPart(el, sel);
    if (!t || !t.animate || reduceMotion) return;
    t.animate(
      [{ transform: 'rotate(0deg)' }, { transform: 'rotate(' + (deg || 360) + 'deg)' }],
      { duration: Math.max(120, ms || 800), easing: 'ease-in-out' }
    );
  }

  function fxFlipPart(el, sel, ms) {
    var t = fxPart(el, sel);
    if (!t || !t.animate || reduceMotion) return;
    t.style.transformStyle = 'preserve-3d';
    t.animate(
      [
        { transform: 'perspective(700px) rotateY(0deg)' },
        { transform: 'perspective(700px) rotateY(180deg)', offset: 0.5 },
        { transform: 'perspective(700px) rotateY(360deg)' },
      ],
      { duration: Math.max(200, ms || 900), easing: 'ease-in-out' }
    );
  }

  function fxTiltPart(el, sel, deg, ms) {
    var t = fxPart(el, sel);
    if (!t || !t.animate || reduceMotion) return;
    var d = Math.max(1, parseInt(deg || '6', 10) || 6);
    t.animate(
      [
        { transform: 'rotate(0deg)' },
        { transform: 'rotate(' + d + 'deg)' },
        { transform: 'rotate(-' + d + 'deg)' },
        { transform: 'rotate(' + d * 0.5 + 'deg)' },
        { transform: 'rotate(0deg)' },
      ],
      { duration: Math.max(200, ms || 650), easing: 'ease-in-out' }
    );
  }

  function fxMovePart(el, sel, move, dist, ms) {
    var t = fxPart(el, sel);
    if (!t) return;
    fxMotionTransform(t, 0, 0, move || 'bounce', parseInt(dist || '12', 10) || 12, ms || 500);
  }

  function fxScalePart(el, sel, pct, ms) {
    var t = fxPart(el, sel);
    if (!t) return;
    fxMotionTransform(t, parseInt(pct || '112', 10) || 112, ms || 500, '', 0, 0);
  }

  function fxColorPart(el, sel, color, ms) {
    var t = fxPart(el, sel);
    if (!t) return;
    fxMotionColor(t, color || '#ffb703', ms || 650);
  }

  function fxGrowPart(el, sel, ms) {
    var t = fxPart(el, sel);
    if (!t || !t.animate || reduceMotion) return;
    t.style.transformOrigin = 'left center';
    t.animate(
      [{ transform: 'scaleX(0.05)', opacity: 0.3 }, { transform: 'scaleX(1)', opacity: 1 }],
      { duration: Math.max(150, ms || 500), easing: 'cubic-bezier(.28,.84,.42,1)' }
    );
  }

  function fxFade(el, ms) {
    if (!el || !el.animate || reduceMotion) return;
    el.animate([{ opacity: 1 }, { opacity: 0.15, offset: 0.45 }, { opacity: 1 }], {
      duration: Math.max(200, ms || 900),
      easing: 'ease-in-out',
    });
  }

  function fxCopyPart(el, sel) {
    var t = fxPart(el, sel);
    if (!t) return;
    fxCopyText(t.textContent || '');
  }

  function fxStagger(el) {
    if (!el || reduceMotion) return;
    var items = el.querySelectorAll('li');
    for (var i = 0; i < items.length; i++) {
      if (!items[i].animate) continue;
      items[i].animate(
        [
          { opacity: 0.2, transform: 'translateX(-14px)' },
          { opacity: 1, transform: 'translateX(0)' },
        ],
        { duration: 420, delay: i * 90, easing: 'ease-out', fill: 'backwards' }
      );
    }
  }

  function fxAppendListItem(el, text) {
    var list = el && el.querySelector ? el.querySelector('ul, ol') : null;
    if (!list) return;
    var li = document.createElement('li');
    li.textContent = text == null ? '' : String(text);
    list.appendChild(li);
    if (li.animate && !reduceMotion) {
      li.animate(
        [
          { opacity: 0, transform: 'translateX(-14px)' },
          { opacity: 1, transform: 'translateX(0)' },
        ],
        { duration: 380, easing: 'ease-out' }
      );
    }
  }

  function fxCopyCode(el) {
    var code = el && el.querySelector ? el.querySelector('code') : null;
    fxCopyText(code ? code.textContent || '' : (el ? el.textContent || '' : ''));
  }

  function fxVideo(el) {
    return el && el.querySelector ? el.querySelector('video') : null;
  }

  function fxVideoToggle(el) {
    var v = fxVideo(el);
    if (!v) return;
    try {
      if (v.paused) {
        var p = v.play();
        if (p && p.catch) p.catch(function () {});
      } else {
        v.pause();
      }
    } catch (e) {}
  }

  function fxVideoMute(el) {
    var v = fxVideo(el);
    if (!v) return;
    v.muted = !v.muted;
    fxShowToast(v.muted ? '已静音' : '已取消静音');
  }

  function fxVideoReplay(el) {
    var v = fxVideo(el);
    if (!v) return;
    try {
      v.currentTime = 0;
      var p = v.play();
      if (p && p.catch) p.catch(function () {});
    } catch (e) {}
  }

  function fxVideoSpeed(el) {
    var v = fxVideo(el);
    if (!v) return;
    var cur = parseFloat(v.getAttribute('data-fx-rate') || '1') || 1;
    var next = cur === 1 ? 1.5 : cur === 1.5 ? 2 : 1;
    try {
      v.playbackRate = next;
    } catch (e) {}
    v.setAttribute('data-fx-rate', String(next));
    fxShowToast('播放倍速 ' + next + 'x');
  }

  function fxVideoFullscreen(el) {
    var v = fxVideo(el);
    if (!v) return;
    try {
      if (v.requestFullscreen) v.requestFullscreen();
      else if (v.webkitEnterFullscreen) v.webkitEnterFullscreen();
    } catch (e) {}
  }

  function fxPillWave(el) {
    if (!el || reduceMotion) return;
    var pills = el.querySelectorAll('.link-pill');
    for (var i = 0; i < pills.length; i++) {
      if (!pills[i].animate) continue;
      pills[i].animate(
        [
          { transform: 'translateY(0) scale(1)' },
          { transform: 'translateY(-7px) scale(1.06)', offset: 0.45 },
          { transform: 'translateY(0) scale(1)' },
        ],
        { duration: 520, delay: i * 85, easing: 'ease-out' }
      );
    }
  }

  function fxGalleryZoom(el) {
    if (!el || reduceMotion) return;
    var imgs = el.querySelectorAll('.gallery-item img');
    for (var i = 0; i < imgs.length; i++) {
      if (!imgs[i].animate) continue;
      imgs[i].animate(
        [
          { transform: 'scale(1)' },
          { transform: 'scale(1.14)', offset: 0.45 },
          { transform: 'scale(1)' },
        ],
        { duration: 560, delay: i * 70, easing: 'ease-out' }
      );
    }
  }

  function fxGalleryFlip(el) {
    if (!el || reduceMotion) return;
    var items = el.querySelectorAll('.gallery-item');
    for (var i = 0; i < items.length; i++) {
      if (!items[i].animate) continue;
      items[i].animate(
        [
          { transform: 'perspective(700px) rotateY(0deg)' },
          { transform: 'perspective(700px) rotateY(180deg)', offset: 0.5 },
          { transform: 'perspective(700px) rotateY(360deg)' },
        ],
        { duration: 800, delay: i * 90, easing: 'ease-in-out' }
      );
    }
  }

  function fxGalleryShuffle(el) {
    var grid = el && el.querySelector ? el.querySelector('.gallery-grid') : null;
    if (!grid) return;
    var kids = Array.prototype.slice.call(grid.children);
    if (kids.length < 2) return;
    for (var i = kids.length - 1; i > 0; i--) {
      var j = Math.floor(Math.random() * (i + 1));
      var t = kids[i];
      kids[i] = kids[j];
      kids[j] = t;
    }
    for (var k = 0; k < kids.length; k++) {
      grid.appendChild(kids[k]);
      if (kids[k].animate && !reduceMotion) {
        kids[k].animate([{ opacity: 0, transform: 'scale(0.86)' }, { opacity: 1, transform: 'scale(1)' }], {
          duration: 360,
          delay: k * 45,
          easing: 'ease-out',
        });
      }
    }
  }

  function fxSpacerToggle(el) {
    var sp = el && el.querySelector ? el.querySelector('.spacer') : null;
    if (!sp) return;
    if (!sp.getAttribute('data-fx-height')) {
      sp.setAttribute('data-fx-height', String(sp.offsetHeight || 48));
    }
    var full = parseInt(sp.getAttribute('data-fx-height') || '48', 10) || 48;
    var half = Math.max(0, Math.round(full / 2));
    sp.style.transition = 'height 0.32s ease';
    var isHalf = sp.getAttribute('data-fx-half') === '1';
    sp.style.height = (isHalf ? full : half) + 'px';
    sp.setAttribute('data-fx-half', isHalf ? '0' : '1');
  }

  function fxColorBlockSwap(el, color) {
    var box = el && el.querySelector ? el.querySelector('.solid-colorbox') : null;
    if (!box || !color) return;
    if (!box.getAttribute('data-fx-orig')) {
      var cs = window.getComputedStyle(box);
      box.setAttribute('data-fx-orig', cs.backgroundColor || '#a8e4f6');
    }
    var swapped = box.getAttribute('data-fx-swapped') === '1';
    box.style.transition = 'background-color 0.4s ease, filter 0.4s ease';
    box.style.background = swapped ? box.getAttribute('data-fx-orig') : color;
    box.setAttribute('data-fx-swapped', swapped ? '0' : '1');
  }

  function fxSetHtml(el, html) {
    if (!el) return;
    el.innerHTML = html == null ? '' : String(html);
  }

  function fxToggleSelf(el) {
    if (!el) return;
    if (el.hasAttribute('hidden')) el.removeAttribute('hidden');
    else el.setAttribute('hidden', '');
  }

  function fxReplayEffect(el) {
    if (!el) return;
    var fxEl = el.querySelector ? el.querySelector('[data-fx-effect]') : null;
    if (!fxEl) return;
    var kind = fxEl.getAttribute('data-fx-effect') || '';
    if (kind === 'typewriter') {
      fxEl.classList.remove('is-typing');
      void fxEl.offsetWidth;
      fxEl.classList.add('is-typing');
    } else if (kind === 'custom') {
      var cfg = fxParseConfig(fxEl.getAttribute('data-fx-config') || '');
      if (cfg) {
        if (fxEl.getAttribute('data-fx-bg') === '1') fxBgStart(fxEl, cfg);
        else fxCustomRun(fxEl, cfg, null, true);
      }
    } else if (kind === 'petals' || kind === 'stars') {
      fxEl.innerHTML = '';
      fillParticles(fxEl, kind, fxParticleOpts(fxEl));
    } else if (fxEl.animate && !reduceMotion) {
      fxEl.animate([{ opacity: 0.35 }, { opacity: 1 }], { duration: 520, easing: 'ease-out' });
    }
  }

  /* ---------- 自定义特效运行时（效果库 / 组件交互调用预设时使用） ---------- */
  var fxLastPointer = { x: 0, y: 0 };
  try {
    document.addEventListener(
      'pointermove',
      function (ev) {
        fxLastPointer.x = ev.clientX;
        fxLastPointer.y = ev.clientY;
      },
      { passive: true }
    );
  } catch (e) {}

  function fxParseConfig(v) {
    if (!v) return null;
    if (typeof v === 'object') return v;
    try {
      return JSON.parse(String(v));
    } catch (e) {
      return null;
    }
  }

  function fxCustomOrigin(host, cfg, ev) {
    var pos = cfg.position || 'self';
    var r = host && host.getBoundingClientRect ? host.getBoundingClientRect() : { left: 0, top: 0, width: 0, height: 0 };
    var cx = r.left + r.width / 2;
    var cy = r.top + r.height / 2;
    var vw = window.innerWidth || 1200;
    var vh = window.innerHeight || 800;
    if (pos === 'click') {
      if (ev && typeof ev.clientX === 'number' && (ev.clientX || ev.clientY)) return { x: ev.clientX, y: ev.clientY };
      return { x: cx, y: cy };
    }
    if (pos === 'cursor') {
      if (ev && typeof ev.clientX === 'number' && (ev.clientX || ev.clientY)) return { x: ev.clientX, y: ev.clientY };
      return { x: fxLastPointer.x || cx, y: fxLastPointer.y || cy };
    }
    if (pos === 'center') return { x: vw / 2, y: vh / 2 };
    if (pos === 'top') return { x: vw / 2, y: Math.max(24, vh * 0.07) };
    if (pos === 'random') return { x: 40 + Math.random() * Math.max(40, vw - 80), y: 50 + Math.random() * Math.max(60, vh - 100) };
    if (pos === 'selector') {
      try {
        var t = document.querySelector(cfg.selector || '');
        if (t) {
          var tr = t.getBoundingClientRect();
          return { x: tr.left + tr.width / 2, y: tr.top + tr.height / 2 };
        }
      } catch (e) {}
      return { x: cx, y: cy };
    }
    if (!r.width && !r.height) return { x: vw / 2, y: vh / 2 };
    return { x: cx, y: cy };
  }

  function fxCustomColors(own) {
    var cs = window.getComputedStyle(document.documentElement);
    var primary = (cs.getPropertyValue('--primary') || '#4fb8dc').trim() || '#4fb8dc';
    var accent = (cs.getPropertyValue('--accent') || '#6f8cff').trim() || '#6f8cff';
    if (own) return [own, own, primary, accent, '#ffb703'];
    return [primary, accent, '#ffb703', '#ff6fa5', '#6f8cff', '#2fc8b8'];
  }

  function fxMakeParticle(shape, size, color, image) {
    var p = document.createElement('span');
    p.className = 'fx-cp fx-cp-' + shape;
    if (shape === 'image') {
      if (image) {
        var pxSize = Math.max(8, size).toFixed(0);
        p.style.width = pxSize + 'px';
        p.style.height = pxSize + 'px';
        p.style.backgroundImage = 'url("' + String(image).replace(/"/g, '%22') + '")';
        p.style.backgroundRepeat = 'no-repeat';
        p.style.backgroundSize = 'contain';
        p.style.backgroundPosition = 'center';
        return p;
      }
      shape = 'star';
      p.className = 'fx-cp fx-cp-star';
    }
    if (shape === 'petal') {
      p.textContent = '❀';
      p.style.color = color;
      p.style.fontSize = size + 'px';
    } else if (shape === 'heart') {
      p.textContent = '♥';
      p.style.color = color;
      p.style.fontSize = size + 'px';
    } else if (shape === 'snow') {
      p.textContent = '❄';
      p.style.color = color;
      p.style.fontSize = size + 'px';
    } else if (shape === 'confetti') {
      p.style.width = Math.max(4, size * 0.34).toFixed(0) + 'px';
      p.style.height = Math.max(6, size * 0.56).toFixed(0) + 'px';
      p.style.background = color;
      p.style.borderRadius = Math.random() > 0.5 ? '50%' : '2px';
    } else if (shape === 'dot') {
      p.style.width = Math.max(4, size * 0.42).toFixed(0) + 'px';
      p.style.height = Math.max(4, size * 0.42).toFixed(0) + 'px';
      p.style.background = color;
      p.style.borderRadius = '50%';
    } else if (shape === 'bubble') {
      p.style.width = Math.max(6, size * 0.58).toFixed(0) + 'px';
      p.style.height = Math.max(6, size * 0.58).toFixed(0) + 'px';
      p.style.border = '2px solid ' + color;
      p.style.background = 'rgba(255,255,255,0.12)';
      p.style.borderRadius = '50%';
    } else {
      p.textContent = '✦';
      p.style.color = color;
      p.style.fontSize = size + 'px';
    }
    return p;
  }

  function fxCustomFrames(move, dist, rot) {
    function tr(x, y, r, s) {
      return 'translate(-50%,-50%) translate(' + x.toFixed(1) + 'px,' + y.toFixed(1) + 'px) rotate(' + r.toFixed(0) + 'deg) scale(' + s.toFixed(2) + ')';
    }
    var frames = [];
    if (move === 'random') {
      var pool = ['up', 'down', 'burst', 'swing', 'spin', 'bounce'];
      move = pool[Math.floor(Math.random() * pool.length)];
    }
    if (move === 'down') {
      var w = (Math.random() * 2 - 1) * dist * 0.55;
      frames = [
        { opacity: 0, transform: tr(w * 0.2, -dist * 0.2, 0, 0.4) },
        { opacity: 1, offset: 0.18, transform: tr(w * 0.5, 0, rot * 0.3, 1) },
        { opacity: 0, transform: tr(w, dist * (0.8 + Math.random() * 0.4), rot, 0.9) },
      ];
    } else if (move === 'burst') {
      var a = Math.random() * Math.PI * 2;
      var d = dist * (0.5 + Math.random() * 0.9);
      frames = [
        { opacity: 1, transform: tr(0, 0, 0, 0.25) },
        { opacity: 1, offset: 0.55, transform: tr(Math.cos(a) * d * 0.7, Math.sin(a) * d * 0.7, rot * 0.6, 1) },
        { opacity: 0, transform: tr(Math.cos(a) * d, Math.sin(a) * d + dist * 0.15, rot, 0.75) },
      ];
    } else if (move === 'implode') {
      var ia = Math.random() * Math.PI * 2;
      var id = dist * (0.6 + Math.random() * 0.8);
      frames = [
        { opacity: 0, transform: tr(Math.cos(ia) * id, Math.sin(ia) * id, rot, 1) },
        { opacity: 1, offset: 0.3, transform: tr(Math.cos(ia) * id * 0.45, Math.sin(ia) * id * 0.45, rot * 0.5, 0.95) },
        { opacity: 0, transform: tr(0, 0, 0, 0.2) },
      ];
    } else if (move === 'swing') {
      var sx = dist * (0.5 + Math.random() * 0.4);
      var sy = dist * (0.35 + Math.random() * 0.5);
      frames = [
        { opacity: 0, transform: tr(0, 0, 0, 0.6) },
        { opacity: 1, offset: 0.16, transform: tr(-sx, sy * 0.2, -rot * 0.6, 1) },
        { opacity: 1, offset: 0.5, transform: tr(sx, sy * 0.55, rot * 0.6, 1) },
        { opacity: 1, offset: 0.8, transform: tr(-sx * 0.55, sy * 0.85, -rot * 0.35, 0.95) },
        { opacity: 0, transform: tr(0, sy * 1.05, rot * 0.2, 0.85) },
      ];
    } else if (move === 'spin') {
      var sa = Math.random() * Math.PI * 2;
      var sr = dist * (0.35 + Math.random() * 0.45);
      var turns = (Math.random() > 0.5 ? 1 : -1) * (Math.PI * (1.6 + Math.random() * 1.2));
      var steps = 10;
      for (var k = 0; k <= steps; k++) {
        var t = k / steps;
        var ang = sa + turns * t;
        var rr = sr * Math.sin(Math.PI * t);
        frames.push({
          opacity: k === 0 ? 0 : k === steps ? 0 : 1,
          offset: k === 0 ? 0 : k === steps ? 1 : t,
          transform: tr(Math.cos(ang) * rr, Math.sin(ang) * rr - dist * 0.35 * t, rot + t * 540 * (turns > 0 ? 1 : -1), 0.4 + 0.6 * Math.sin(Math.PI * t)),
        });
      }
    } else if (move === 'bounce') {
      var bx = (Math.random() * 2 - 1) * dist * 0.6;
      frames = [
        { opacity: 0, transform: tr(0, 0, 0, 0.55) },
        { opacity: 1, offset: 0.14, transform: tr(bx * 0.3, -dist * 0.95, rot * 0.4, 1) },
        { opacity: 1, offset: 0.45, transform: tr(bx * 0.65, 0, rot * 0.7, 0.95) },
        { opacity: 1, offset: 0.7, transform: tr(bx * 0.85, -dist * 0.32, rot, 0.95) },
        { opacity: 0, transform: tr(bx, 0, rot, 0.8) },
      ];
    } else {
      var ux = (Math.random() * 2 - 1) * dist * 0.7;
      frames = [
        { opacity: 0, transform: tr(ux * 0.15, 10, 0, 0.35) },
        { opacity: 1, offset: 0.18, transform: tr(ux * 0.3, -dist * 0.16, rot * 0.2, 1) },
        { opacity: 0, transform: tr(ux, -dist * (0.85 + Math.random() * 0.45), rot, 0.85) },
      ];
    }
    return frames;
  }

  function fxEmitCustom(host, cfgRaw, ev) {
    var cfg = fxParseConfig(cfgRaw);
    if (!cfg || reduceMotion) return;
    var layers = cfg.particles;
    if (!layers || !layers.length) layers = [{ shape: 'star', count: 24, color: '' }];
    if (!(layers instanceof Array)) layers = [layers];
    var intensity = Math.max(1, Math.min(10, parseInt(cfg.intensity || '5', 10) || 5));
    var speed = Math.max(0.2, Math.min(4, parseFloat(cfg.speed || '1') || 1));
    var motion = cfg.motion || {};
    var move = typeof motion === 'string' ? motion : motion.move || 'up';
    var dist = typeof motion === 'object' ? parseInt(motion.distance || '60', 10) || 60 : 60;
    var origin = fxCustomOrigin(host, cfg, ev);
    var layer = document.createElement('div');
    layer.className = 'fx-custom-layer';
    document.body.appendChild(layer);
    var total = 1400 / speed;
    var maxEnd = 0;
    for (var li = 0; li < layers.length; li++) {
      var spec = layers[li] || {};
      var shape = ['star', 'petal', 'heart', 'confetti', 'dot', 'snow', 'bubble', 'image'].indexOf(spec.shape) >= 0 ? spec.shape : 'star';
      var image = (spec.image || '').trim();
      if (shape === 'image' && !image) shape = 'star';
      var baseCount = Math.max(1, Math.min(120, parseInt(spec.count || '24', 10) || 24));
      var count = Math.max(1, Math.min(180, Math.round(baseCount * (0.55 + intensity * 0.09))));
      var colors = fxCustomColors((spec.color || '').trim());
      var baseSize = 18 * (0.65 + intensity * 0.065);
      for (var i = 0; i < count; i++) {
        var color = colors[Math.floor(Math.random() * colors.length)];
        var size = baseSize * (0.7 + Math.random() * 0.75);
        var p = fxMakeParticle(shape, size, color, image);
        p.style.left = origin.x.toFixed(1) + 'px';
        p.style.top = origin.y.toFixed(1) + 'px';
        p.style.opacity = '0';
        layer.appendChild(p);
        var dur = Math.max(320, total * (0.72 + Math.random() * 0.55));
        var delay = Math.random() * Math.min(360, total * 0.28);
        maxEnd = Math.max(maxEnd, dur + delay);
        if (p.animate) {
          try {
            var frames = fxCustomFrames(move, dist * (0.75 + intensity * 0.05), Math.random() * 640 - 320);
            p.animate(frames, { duration: dur, delay: delay, easing: 'cubic-bezier(.22,.7,.32,1)', fill: 'both' });
          } catch (e) {}
        }
      }
    }
    window.setTimeout(function () {
      if (layer.parentNode) layer.parentNode.removeChild(layer);
    }, maxEnd + 400);
  }

  /* ---------- 自定义特效：整页背景粒子模式（特效预设默认以整个页面为背景） ---------- */
  function fxBgLayers(cfg) {
    var layers = cfg.particles;
    if (!layers || !layers.length) layers = [{ shape: 'star', count: 24, color: '' }];
    if (!(layers instanceof Array)) layers = [layers];
    return layers;
  }

  function fxBgStart(layer, cfgRaw) {
    var cfg = fxParseConfig(cfgRaw);
    if (!cfg || reduceMotion || !layer) return;
    if (layer.__fxBgTimer) {
      window.clearInterval(layer.__fxBgTimer);
      layer.__fxBgTimer = 0;
    }
    var layers = fxBgLayers(cfg);
    var intensity = Math.max(1, Math.min(10, parseInt(cfg.intensity || '5', 10) || 5));
    var speed = Math.max(0.2, Math.min(4, parseFloat(cfg.speed || '1') || 1));
    var motion = cfg.motion || {};
    var baseMove = typeof motion === 'string' ? motion : motion.move || 'up';
    var baseDist = typeof motion === 'object' ? parseInt(motion.distance || '60', 10) || 60 : 60;
    var vw = window.innerWidth || 1200;
    var vh = window.innerHeight || 800;

    function spawnOne(spec) {
      var shape = ['star', 'petal', 'heart', 'confetti', 'dot', 'snow', 'bubble', 'image'].indexOf(spec.shape) >= 0 ? spec.shape : 'star';
      var image = (spec.image || '').trim();
      if (shape === 'image' && !image) shape = 'star';
      var colors = fxCustomColors((spec.color || '').trim());
      var color = colors[Math.floor(Math.random() * colors.length)];
      var baseSize = 18 * (0.65 + intensity * 0.065);
      var size = baseSize * (0.7 + Math.random() * 0.75);
      var p = fxMakeParticle(shape, size, color, image);
      var move = baseMove;
      if (move === 'random') {
        move = ['up', 'down', 'burst', 'swing', 'spin', 'bounce'][Math.floor(Math.random() * 6)];
      }
      var x = Math.random() * vw;
      var y = Math.random() * vh;
      var dist = baseDist;
      if (move === 'down') {
        y = -28;
        dist = Math.max(baseDist, vh * 0.9 + 90);
      } else if (move === 'up') {
        y = vh + 28;
        dist = Math.max(baseDist, vh * 0.9 + 90);
      } else if (move === 'burst' || move === 'implode') {
        dist = Math.max(baseDist, 140);
      } else {
        dist = Math.max(baseDist, 90);
      }
      p.style.left = x.toFixed(1) + 'px';
      p.style.top = y.toFixed(1) + 'px';
      p.style.opacity = '0';
      layer.appendChild(p);
      var dur = ((move === 'up' || move === 'down' ? 5200 : 3000) + Math.random() * 2600) / speed;
      var delay = Math.random() * 280;
      if (p.animate) {
        try {
          var frames = fxCustomFrames(move, dist * (0.75 + intensity * 0.05), Math.random() * 640 - 320);
          p.animate(frames, { duration: dur, delay: delay, easing: 'cubic-bezier(.22,.7,.32,1)', fill: 'both' });
        } catch (e) {}
      }
      window.setTimeout(function () {
        if (p.parentNode) p.parentNode.removeChild(p);
      }, dur + delay + 350);
    }

    function emit() {
      for (var li = 0; li < layers.length; li++) {
        var spec = layers[li] || {};
        var baseCount = Math.max(1, Math.min(120, parseInt(spec.count || '24', 10) || 24));
        var n = Math.max(1, Math.min(14, Math.round((baseCount * (0.12 + intensity * 0.022)) / Math.max(1, layers.length))));
        for (var i = 0; i < n; i++) spawnOne(spec);
      }
    }

    emit();
    var interval = Math.max(160, Math.round(1200 / speed));
    layer.__fxBgTimer = window.setInterval(function () {
      try {
        emit();
      } catch (e) {}
    }, interval);
  }

  function fxCustomRun(host, cfgRaw, ev, ambient) {
    var cfg = fxParseConfig(cfgRaw);
    if (!cfg || reduceMotion) return;
    if (!ambient) {
      fxEmitCustom(host, cfg, ev);
      return;
    }
    if (host.__fxAmbientTimer) {
      window.clearInterval(host.__fxAmbientTimer);
      host.__fxAmbientTimer = 0;
    }
    fxEmitCustom(host, cfg, ev);
    var speed = Math.max(0.2, Math.min(4, parseFloat(cfg.speed || '1') || 1));
    var cycle = Math.max(420, Math.round((1500 / speed) * 0.7));
    host.__fxAmbientTimer = window.setInterval(function () {
      fxEmitCustom(host, cfg, ev);
    }, cycle);
  }
/* @moesite:part:fx-runtime:end */

/* @moesite:part:fx-interactions:start */
  window.MoeSite = {
    alert: function (text) {
      try {
        window.alert(text || '你好呀 ✨');
      } catch (e) {}
    },
    copy: function (text) {
      fxCopyText(text || '');
    },
    toggleTheme: function () {
      try {
        var on = document.body.classList.toggle('fx-dark');
        fxShowToast(on ? '已切换到夜间模式' : '已切换到日间模式');
      } catch (e) {}
    },
    scrollTop: function () {
      try {
        window.scrollTo({ top: 0, behavior: 'smooth' });
      } catch (e) {}
    },
    scrollTo: function (selector, el) {
      var target = fxFindIn(el, selector);
      if (target) target.scrollIntoView({ behavior: 'smooth', block: 'start' });
      else fxShowToast('找不到目标元素：' + (selector || ''));
    },
    toggleVisible: function (selector, el) {
      var target = fxFindIn(el, selector);
      if (!target) {
        fxShowToast('找不到目标元素：' + (selector || ''));
        return;
      }
      if (target.hasAttribute('hidden')) target.removeAttribute('hidden');
      else target.setAttribute('hidden', '');
    },
    navigate: function (target) {
      var t = (target || '').trim();
      if (!t) return;
      try {
        if (t.indexOf('page:') === 0) {
          var slug = t.slice(5).trim();
          window.location.href = !slug || slug === 'index' ? 'index.html' : slug + '.html';
        } else {
          window.location.href = t;
        }
      } catch (e) {}
    },
    back: function () {
      try {
        if (window.history.length > 1) window.history.back();
        else fxShowToast('没有上一页可返回');
      } catch (e) {}
    },
    fullscreen: function () {
      try {
        if (document.fullscreenElement) {
          if (document.exitFullscreen) document.exitFullscreen();
        } else if (document.documentElement.requestFullscreen) {
          document.documentElement.requestFullscreen();
        }
      } catch (e) {}
    },
    wait: function (seconds) {
      var ms = Math.max(0, Math.min(60, parseFloat(seconds || '0') || 0)) * 1000;
      return new Promise(function (resolve) {
        window.setTimeout(resolve, ms);
      });
    },
    motionColor: function (el, color, ms) {
      fxMotionColor(el, color || '#ffb703', ms || 650);
    },
    motionSize: function (el, scale, ms) {
      fxMotionTransform(el, parseInt(scale || '118', 10) || 118, ms || 500, '', 0, 0);
    },
    motionMove: function (el, move, dist, ms) {
      fxMotionTransform(el, 0, 0, move || 'bounce', parseInt(dist || '12', 10) || 12, ms || 500);
    },
    burst: function (el, kind, color) {
      fxBurst(el || document.body, kind || 'confetti', color || '', null);
    },
    setText: function (el, selector, text) {
      var target = selector ? fxFindIn(el, selector) : el;
      if (target) target.textContent = text == null ? '' : String(text);
    },
    toggleClass: function (el, selector, className) {
      var target = selector ? fxFindIn(el, selector) : el;
      var cls = (className || '').trim();
      if (target && cls) target.classList.toggle(cls);
    },
    setOwnText: function (el, text) {
      fxSetOwnText(el, text);
    },
    retype: function (el, speed) {
      fxRetype(el, speed || 55);
    },
    copyOwnText: function (el) {
      var t = fxPart(el, '.btn-label');
      fxCopyText(t ? t.textContent || '' : '');
    },
    togglePartClass: function (el, selector, className) {
      fxTogglePartClass(el, selector, className);
    },
    swapImage: function (el, url) {
      fxSwapImage(el, url);
    },
    imageZoom: function (el, pct, ms) {
      fxImageZoom(el, pct, ms);
    },
    spinPart: function (el, sel, deg, ms) {
      fxSpinPart(el, sel, deg, ms);
    },
    flipPart: function (el, sel, ms) {
      fxFlipPart(el, sel, ms);
    },
    tiltPart: function (el, sel, deg, ms) {
      fxTiltPart(el, sel, deg, ms);
    },
    movePart: function (el, sel, move, dist, ms) {
      fxMovePart(el, sel, move, dist, ms);
    },
    scalePart: function (el, sel, pct, ms) {
      fxScalePart(el, sel, pct, ms);
    },
    colorPart: function (el, sel, color, ms) {
      fxColorPart(el, sel, color, ms);
    },
    growPart: function (el, sel, ms) {
      fxGrowPart(el, sel, ms);
    },
    fade: function (el, ms) {
      fxFade(el, ms);
    },
    stagger: function (el) {
      fxStagger(el);
    },
    appendListItem: function (el, text) {
      fxAppendListItem(el, text);
    },
    copyCode: function (el) {
      fxCopyCode(el);
    },
    copyPart: function (el, sel) {
      fxCopyPart(el, sel);
    },
    videoToggle: function (el) {
      fxVideoToggle(el);
    },
    videoMute: function (el) {
      fxVideoMute(el);
    },
    videoReplay: function (el) {
      fxVideoReplay(el);
    },
    videoSpeed: function (el) {
      fxVideoSpeed(el);
    },
    videoFullscreen: function (el) {
      fxVideoFullscreen(el);
    },
    pillWave: function (el) {
      fxPillWave(el);
    },
    galleryZoom: function (el) {
      fxGalleryZoom(el);
    },
    galleryFlip: function (el) {
      fxGalleryFlip(el);
    },
    galleryShuffle: function (el) {
      fxGalleryShuffle(el);
    },
    spacerToggle: function (el) {
      fxSpacerToggle(el);
    },
    colorBlockSwap: function (el, color) {
      fxColorBlockSwap(el, color);
    },
    setHtml: function (el, html) {
      fxSetHtml(el, html);
    },
    toggleSelf: function (el) {
      fxToggleSelf(el);
    },
    replayEffect: function (el) {
      fxReplayEffect(el);
    },
    customFx: function (el, config, ev) {
      var cfg = fxParseConfig(config);
      if (cfg) fxCustomRun(el || document.body, cfg, ev || null, false);
    },
  };

  /* ---------- 组件积木逻辑执行（WPF 积木编辑器编译生成的 JS） ---------- */
  function setupBlockInteractions() {
    function runInteraction(host, ev) {
      var code = host.getAttribute('data-interaction') || '';
      if (!code) return;
      try {
        var runner = new Function('el', 'event', 'MoeSite', 'return (async function(){\n' + code + '\n})();');
        var result = runner.call(host, host, ev || null, window.MoeSite);
        if (result && result.catch) {
          result.catch(function (err) {
            try {
              console.error('MoeSite blocks error:', err);
            } catch (e) {}
          });
        }
      } catch (err) {
        try {
          console.error('MoeSite blocks error:', err);
        } catch (e) {}
      }
    }
    document.addEventListener(
      'click',
      function (ev) {
        if (ev.target && ev.target.closest && ev.target.closest('[contenteditable="true"]')) return;
        var host = null;
        try {
          host = ev.target && ev.target.closest ? ev.target.closest('[data-interaction]') : null;
        } catch (e) {}
        if (!host) return;
        var on = host.getAttribute('data-interaction-on') || 'click';
        if (on !== 'click') return;
        try {
          ev.preventDefault();
        } catch (e) {}
        runInteraction(host, ev);
      },
      false
    );
    function runLoad() {
      var list = document.querySelectorAll('[data-interaction][data-interaction-on="load"]');
      for (var i = 0; i < list.length; i++) runInteraction(list[i], null);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', runLoad);
    else runLoad();
    var vis = document.querySelectorAll('[data-interaction][data-interaction-on="visible"]');
    if (vis.length) {
      if (!('IntersectionObserver' in window)) {
        for (var j = 0; j < vis.length; j++) runInteraction(vis[j], null);
      } else {
        var io = new IntersectionObserver(
          function (entries) {
            entries.forEach(function (entry) {
              if (entry.isIntersecting) {
                io.unobserve(entry.target);
                runInteraction(entry.target, null);
              }
            });
          },
          { threshold: 0.15 }
        );
        for (var k = 0; k < vis.length; k++) io.observe(vis[k]);
      }
    }
  }
/* @moesite:part:fx-interactions:end */

/* @moesite:part:fx-reveal:start */
  /* ---------- 区块入场动画 ---------- */
  function setupReveal() {
    var items = Array.prototype.slice.call(document.querySelectorAll('.reveal'));
    if (!items.length) return;
    // 装饰动效选「无动效」时关闭入场动画，内容直接显示
    var plain = document.body && document.body.classList.contains('fx-none');
    if (plain || !('IntersectionObserver' in window)) {
      items.forEach(function (el) {
        el.classList.add('is-visible');
      });
      return;
    }
    var io = new IntersectionObserver(
      function (entries) {
        entries.forEach(function (entry) {
          if (entry.isIntersecting) {
            entry.target.classList.add('is-visible');
            io.unobserve(entry.target);
          }
        });
      },
      { rootMargin: '0px 0px -8% 0px', threshold: 0.06 }
    );
    items.forEach(function (el) {
      io.observe(el);
    });
  }
/* @moesite:part:fx-reveal:end */

/* @moesite:part:fx-scroll:start */
  /* ---------- 预览 iframe 的滚动位置记忆 ----------
     只在被嵌入 iframe 时生效（导出的网站在浏览器里独立打开时完全不受影响） */
  function restoreScroll() {
    var y = 0;
    try {
      y = parseFloat(new URLSearchParams(window.location.search).get('_scroll') || '0');
    } catch (e) {
      y = 0;
    }
    if (!(y > 0)) return;
    doc.style.scrollBehavior = 'auto';
    window.scrollTo(0, y);
    window.requestAnimationFrame(function () {
      doc.style.scrollBehavior = '';
    });
    // 图片加载完成后页面高度可能变化，再校正一次滚动位置
    window.addEventListener('load', function () {
      if (Math.abs((window.scrollY || 0) - y) > 40) {
        doc.style.scrollBehavior = 'auto';
        window.scrollTo(0, y);
        window.requestAnimationFrame(function () {
          doc.style.scrollBehavior = '';
        });
      }
    });
  }

  function trackScroll() {
    if (!inFrame) return;
    var timer = null;
    function send() {
      try {
        window.parent.postMessage({ type: 'moesite:scroll', y: window.scrollY || 0 }, '*');
      } catch (e) {
        /* 跨域时应捕获异常，忽略即可 */
      }
    }
    window.addEventListener(
      'scroll',
      function () {
        if (timer) return;
        timer = window.setTimeout(function () {
          timer = null;
          send();
        }, 120);
      },
      { passive: true }
    );
    window.addEventListener('load', send);
  }
/* @moesite:part:fx-scroll:end */

/* @moesite:part:fx-buttons:start */
  /* ---------- 按钮点击逻辑（可视化选择，无需写代码） ---------- */
  function setupButtonEffects() {
    document.addEventListener(
      'click',
      function (ev) {
        var btn = null;
        try {
          btn = ev.target && ev.target.closest ? ev.target.closest('.btn') : null;
        } catch (e) {}
        if (!btn) return;
        // 预览中正在内联编辑按钮文字时不触发交互
        if (ev.target && ev.target.closest && ev.target.closest('[contenteditable="true"]')) return;
        var action = btn.getAttribute('data-btn-action') || '';
        var anim = btn.getAttribute('data-btn-anim') || '';
        var motionColor = btn.getAttribute('data-motion-color') || '';
        var motionScale = btn.getAttribute('data-motion-scale') || '';
        var motionMove = btn.getAttribute('data-motion-move') || '';
        var hasAction = action && action !== 'none';
        var hasAnim = anim && anim !== 'none';
        var hasMotion = !!(motionColor || motionScale || motionMove);
        if (!hasAction && !hasAnim && !hasMotion) return;
        var text = btn.getAttribute('data-btn-action-text') || '';
        var targetSel = btn.getAttribute('data-btn-target') || '';
        var color = btn.getAttribute('data-btn-anim-color') || '';
        if (hasAction) {
          try {
            if (action === 'alert') {
              window.alert(text || '你好呀 ✨');
            } else if (action === 'copy') {
              var labelEl = btn.querySelector('.btn-label');
              fxCopyText(text || (labelEl ? labelEl.textContent : '') || '');
            } else if (action === 'toggleTheme') {
              var on = document.body.classList.toggle('fx-dark');
              fxShowToast(on ? '已切换到夜间模式' : '已切换到日间模式');
            } else if (action === 'scrollTop') {
              window.scrollTo({ top: 0, behavior: 'smooth' });
            } else if (action === 'scrollTo') {
              var te = fxFind(targetSel);
              if (te) te.scrollIntoView({ behavior: 'smooth', block: 'start' });
              else fxShowToast('找不到目标元素：' + targetSel);
            } else if (action === 'toggleVisible') {
              var he = fxFind(targetSel);
              if (he) {
                if (he.hasAttribute('hidden')) he.removeAttribute('hidden');
                else he.setAttribute('hidden', '');
              } else {
                fxShowToast('找不到目标元素：' + targetSel);
              }
            } else if (action === 'back') {
              if (window.history.length > 1) window.history.back();
              else fxShowToast('没有上一页可返回');
            } else if (action === 'fullscreen') {
              if (document.fullscreenElement) {
                if (document.exitFullscreen) document.exitFullscreen();
              } else if (document.documentElement.requestFullscreen) {
                document.documentElement.requestFullscreen();
              }
            }
          } catch (e) {}
          ev.preventDefault();
        } else if (hasAnim || hasMotion) {
          var href = btn.getAttribute('href') || '';
          if (!href || href === '#') ev.preventDefault();
        }
        if (hasAnim) fxButtonAnim(btn, anim, color, ev);
        if (hasMotion) fxButtonMotion(btn);
      },
      false
    );
  }
/* @moesite:part:fx-buttons:end */

/* @moesite:part:fx-backend:start */
  /* ---------- 后端桥接：前端接收后端输出 / 读写 SQLite 文档 / 上传文件 ---------- */
  function setupBackendBridge() {
    var cfg = window.MOE_BACKEND || {};
    if (window.MoeBackend && window.MoeBackend.__moesite) return;
    var base = String(cfg.apiBase || '/api').replace(/\/+$/, '');
    function parseResponse(res) {
      return res.text().then(function (text) {
        var data = null;
        try { data = text ? JSON.parse(text) : null; } catch (e) {}
        if (!res.ok) {
          var msg = (data && (data.detail || data.msg || data.message)) || ('HTTP ' + res.status);
          if (typeof msg !== 'string') msg = JSON.stringify(msg);
          var err = new Error(msg);
          err.status = res.status;
          err.data = data;
          throw err;
        }
        return data;
      });
    }
    function request(path, opts) {
      return fetch(base + path, opts || {}).then(parseResponse);
    }
    function jsonReq(method, path, body) {
      var opts = { method: method, headers: { 'Content-Type': 'application/json' } };
      if (body !== undefined) opts.body = JSON.stringify(body);
      return request(path, opts);
    }
    function enc(v) { return encodeURIComponent(String(v)); }
    var api = {
      __moesite: true,
      enabled: cfg.enabled !== false,
      apiBase: base,
      maxUploadMb: Number(cfg.maxUploadMb) || 20,
      request: request,
      context: function () { return jsonReq('GET', '/context'); },
      list: function (collection, params) {
        var q = '';
        if (params) {
          var parts = [];
          for (var k in params) {
            if (Object.prototype.hasOwnProperty.call(params, k) && params[k] !== undefined && params[k] !== null) {
              parts.push(enc(k) + '=' + enc(params[k]));
            }
          }
          if (parts.length) q = '?' + parts.join('&');
        }
        return jsonReq('GET', '/db/' + enc(collection) + q);
      },
      get: function (collection, id) { return jsonReq('GET', '/db/' + enc(collection) + '/' + enc(id)); },
      add: function (collection, data) { return jsonReq('POST', '/db/' + enc(collection), data); },
      update: function (collection, id, data) { return jsonReq('PUT', '/db/' + enc(collection) + '/' + enc(id), data); },
      remove: function (collection, id) { return jsonReq('DELETE', '/db/' + enc(collection) + '/' + enc(id)); },
      upload: function (file, filename) {
        var fd = new FormData();
        fd.append('file', file, filename || file.name || 'file');
        return fetch(base + '/upload', { method: 'POST', body: fd }).then(parseResponse);
      },
      files: function () { return jsonReq('GET', '/files'); },
      removeFile: function (id) { return jsonReq('DELETE', '/files/' + enc(id)); }
    };
    window.MoeBackend = api;
    try { window.dispatchEvent(new CustomEvent('moesite:backend-ready', { detail: api })); } catch (e) {}
  }
/* @moesite:part:fx-backend:end */

/* @moesite:part:fx-runtime-ui:start */
  /* ---------- 运行时外观与交互：个性化设置抽屉 / 深浅色 / 站内搜索 / 动态背景 / 点击涟漪 / 入场动画 ---------- */
  function setupRuntimeUI() {
    var cfg = window.MOE_RUNTIME || {};
    var anyOn = cfg.appearancePanel || cfg.darkToggle || cfg.siteSearch || cfg.clickRipple || cfg.pageIntro || (cfg.ambient && cfg.ambient !== 'none');
    if (!anyOn) return;
    var KEY = 'moesite.runtime.v1';
    var rootEl = document.documentElement;
    var body = document.body;
    var palettes = {
      aurora: ['#5b8def', '#7fd3d8'], violet: ['#8e9ad6', '#c9a7d8'], sakura: ['#e08aa8', '#f2cdd8'],
      amber: ['#d99a4e', '#f0d2a6'], forest: ['#5f9c6c', '#afd3b3'], ocean: ['#4a7fa8', '#a3cbd9'],
      graphite: ['#7d7d90', '#bcbcc7'], neon: ['#7b5cf0', '#ef7ac4']
    };
    function defaults() {
      return {
        theme: 'auto', palette: 'aurora', accent: '', radius: 18, fontScale: 100,
        bgMode: 'default', bgImage: '', bgFit: 'cover',
        ambient: cfg.ambient && cfg.ambient !== 'none' ? cfg.ambient : 'none',
        ripple: !!cfg.clickRipple, anim: true
      };
    }
    function loadState() {
      var d = defaults();
      try {
        var raw = localStorage.getItem(KEY);
        var s = raw ? JSON.parse(raw) : {};
        if (s && typeof s === 'object') {
          for (var k in d) if (s[k] === undefined) s[k] = d[k];
          return s;
        }
      } catch (e) {}
      return d;
    }
    var state = loadState();
    function saveState() { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch (e) {} }
    function hexToRgb(hex) {
      var h = String(hex || '').replace('#', '');
      if (h.length === 3) h = h.charAt(0) + h.charAt(0) + h.charAt(1) + h.charAt(1) + h.charAt(2) + h.charAt(2);
      if (!/^[0-9a-fA-F]{6}$/.test(h)) return [91, 141, 239];
      return [parseInt(h.substr(0, 2), 16), parseInt(h.substr(2, 2), 16), parseInt(h.substr(4, 2), 16)];
    }
    function prefersDark() {
      return !!(window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches);
    }
    function isDarkNow() {
      return state.theme === 'dark' || (state.theme === 'auto' && prefersDark());
    }
    function applyTheme() {
      var dark = isDarkNow();
      rootEl.classList.toggle('rt-dark', dark);
      var icon = document.getElementById('rt-theme-icon');
      if (icon) icon.textContent = dark ? '☀' : '☾';
    }
    function applyPalette() {
      var pal = palettes[state.palette] || palettes.aurora;
      var primary = /^#[0-9a-fA-F]{6}$/.test(state.accent || '') ? state.accent : pal[0];
      var accent = pal[1];
      rootEl.style.setProperty('--primary', primary);
      rootEl.style.setProperty('--primary-rgb', hexToRgb(primary).join(', '));
      rootEl.style.setProperty('--accent', accent);
      rootEl.style.setProperty('--accent-rgb', hexToRgb(accent).join(', '));
    }
    function applyMetrics() {
      var r = Math.max(0, Math.min(48, Number(state.radius) || 0));
      rootEl.style.setProperty('--radius-md', r + 'px');
      rootEl.style.setProperty('--radius-lg', (r + 6) + 'px');
      rootEl.style.setProperty('--radius-sm', Math.max(0, r - 6) + 'px');
      var fs = Math.max(80, Math.min(130, Number(state.fontScale) || 100));
      rootEl.style.fontSize = (16 * fs / 100) + 'px';
    }
    function applyBackground() {
      body.style.backgroundImage = '';
      body.style.backgroundSize = '';
      body.style.backgroundRepeat = '';
      body.style.backgroundAttachment = '';
      body.classList.remove('rt-bg-none');
      if (state.bgMode === 'none') { body.classList.add('rt-bg-none'); return; }
      if (state.bgMode === 'image' && state.bgImage) {
        body.style.backgroundImage = 'url("' + String(state.bgImage).replace(/"/g, '\\"') + '")';
        body.style.backgroundSize = state.bgFit === 'fill' ? '100% 100%' : String(state.bgFit || 'cover');
        body.style.backgroundRepeat = state.bgFit === 'repeat' ? 'repeat' : 'no-repeat';
        body.style.backgroundAttachment = 'fixed';
      }
    }
    function applyAnimFlag() { body.classList.toggle('rt-no-anim', state.anim === false); }

    /* ---- 动态背景：星幕 / 穹顶网格光效 ---- */
    var canvas = null;
    var ctx = null;
    var rafId = 0;
    var stars = [];
    function resizeCanvas() {
      if (!canvas) return;
      canvas.width = Math.max(1, window.innerWidth);
      canvas.height = Math.max(1, window.innerHeight);
    }
    function initStars() {
      stars = [];
      for (var i = 0; i < 72; i++) {
        stars.push({
          x: Math.random(), y: Math.random(), r: 0.6 + Math.random() * 1.7,
          p: Math.random() * 6.28, s: 0.006 + Math.random() * 0.02
        });
      }
    }
    function drawAmbient() {
      if (!ctx || !canvas) { rafId = 0; return; }
      var w = canvas.width, h = canvas.height;
      var t = Date.now();
      var dark = isDarkNow();
      ctx.clearRect(0, 0, w, h);
      if (state.ambient === 'stars') {
        for (var i = 0; i < stars.length; i++) {
          var st = stars[i];
          var a = 0.35 + 0.65 * (0.5 + 0.5 * Math.sin(t * st.s + st.p));
          ctx.globalAlpha = a;
          ctx.fillStyle = dark ? '#cfe4ff' : '#7fa7e8';
          ctx.beginPath();
          ctx.arc(st.x * w, st.y * h, st.r, 0, Math.PI * 2);
          ctx.fill();
        }
        ctx.globalAlpha = 1;
      } else if (state.ambient === 'dome') {
        var ox = w / 2;
        var oy = h * 0.94;
        ctx.strokeStyle = dark ? 'rgba(180,210,255,0.22)' : 'rgba(70,110,180,0.20)';
        ctx.lineWidth = 1;
        for (var k = 1; k <= 7; k++) {
          ctx.beginPath();
          ctx.ellipse(ox, oy, w * 0.085 * k, h * 0.065 * k, 0, Math.PI, Math.PI * 2);
          ctx.stroke();
        }
        for (var j = -9; j <= 9; j++) {
          ctx.beginPath();
          ctx.moveTo(ox, oy);
          ctx.quadraticCurveTo(ox + j * w * 0.06, h * 0.45, ox + j * w * 0.085, -20);
          ctx.stroke();
        }
        var sweep = (t * 0.00010) % 1;
        var sy = h * (1.08 - sweep * 1.2);
        var grad = ctx.createLinearGradient(0, sy, 0, sy - h * 0.26);
        grad.addColorStop(0, 'rgba(140,200,255,0)');
        grad.addColorStop(0.5, dark ? 'rgba(150,205,255,0.24)' : 'rgba(120,170,255,0.20)');
        grad.addColorStop(1, 'rgba(140,200,255,0)');
        ctx.fillStyle = grad;
        ctx.fillRect(0, 0, w, h);
      }
      rafId = requestAnimationFrame(drawAmbient);
    }
    function applyAmbient() {
      var mode = state.ambient || 'none';
      if (mode === 'stars' || mode === 'dome') {
        if (!canvas) {
          canvas = document.createElement('canvas');
          canvas.id = 'rt-ambient';
          canvas.setAttribute('aria-hidden', 'true');
          body.insertBefore(canvas, body.firstChild);
          ctx = canvas.getContext('2d');
          resizeCanvas();
          window.addEventListener('resize', resizeCanvas);
        }
        if (mode === 'stars' && !stars.length) initStars();
        if (!rafId) rafId = requestAnimationFrame(drawAmbient);
      } else {
        if (rafId) { cancelAnimationFrame(rafId); rafId = 0; }
        if (canvas && canvas.parentNode) canvas.parentNode.removeChild(canvas);
        canvas = null;
        ctx = null;
      }
    }

    /* ---- 点击涟漪 ---- */
    document.addEventListener('click', function (ev) {
      if (!state.ripple) return;
      var el = document.createElement('span');
      el.className = 'rt-ripple';
      el.style.left = ev.clientX + 'px';
      el.style.top = ev.clientY + 'px';
      document.body.appendChild(el);
      setTimeout(function () { if (el.parentNode) el.parentNode.removeChild(el); }, 700);
    }, true);

    /* ---- Toast ---- */
    var toastEl = null;
    var toastTimer = 0;
    function toast(msg) {
      if (!toastEl) {
        toastEl = document.createElement('div');
        toastEl.className = 'rt-toast';
        document.body.appendChild(toastEl);
      }
      toastEl.textContent = String(msg == null ? '' : msg);
      toastEl.classList.add('show');
      clearTimeout(toastTimer);
      toastTimer = setTimeout(function () { if (toastEl) toastEl.classList.remove('show'); }, 2200);
    }

    /* ---- 页面入场遮罩 ---- */
    if (cfg.pageIntro) {
      var intro = document.createElement('div');
      intro.id = 'rt-intro';
      intro.setAttribute('aria-hidden', 'true');
      intro.innerHTML = '<div class="rt-intro-mark"></div>';
      body.appendChild(intro);
      setTimeout(function () { intro.classList.add('rt-intro-hide'); }, 420);
      setTimeout(function () { if (intro.parentNode) intro.parentNode.removeChild(intro); }, 1300);
    }

    /* ---- 浮动按钮 ---- */
    var dock = document.createElement('div');
    dock.className = 'rt-dock';
    if (cfg.darkToggle) {
      var bTheme = document.createElement('button');
      bTheme.type = 'button';
      bTheme.className = 'rt-dock-btn';
      bTheme.title = '切换深浅色';
      bTheme.innerHTML = '<span id="rt-theme-icon">☾</span>';
      bTheme.addEventListener('click', function () {
        state.theme = isDarkNow() ? 'light' : 'dark';
        saveState();
        applyTheme();
        toast(isDarkNow() ? '已切换深色模式' : '已切换浅色模式');
      });
      dock.appendChild(bTheme);
    }
    if (cfg.siteSearch) {
      var bSearch = document.createElement('button');
      bSearch.type = 'button';
      bSearch.className = 'rt-dock-btn';
      bSearch.title = '搜索站内内容（Ctrl + K）';
      bSearch.textContent = '🔍';
      bSearch.addEventListener('click', function () { openSearch(); });
      dock.appendChild(bSearch);
    }
    if (cfg.appearancePanel) {
      var bSettings = document.createElement('button');
      bSettings.type = 'button';
      bSettings.className = 'rt-dock-btn';
      bSettings.title = '个性化外观设置';
      bSettings.textContent = '⚙';
      bSettings.addEventListener('click', function () { openDrawer(); });
      dock.appendChild(bSettings);
    }
    if (dock.children.length) document.body.appendChild(dock);

    /* ---- 个性化外观设置抽屉 ---- */
    var overlayEl = null;
    var drawerEl = null;
    function paletteKeys() { return ['aurora', 'violet', 'sakura', 'amber', 'forest', 'ocean', 'graphite', 'neon']; }
    function buildDrawer() {
      overlayEl = document.createElement('div');
      overlayEl.className = 'rt-overlay';
      drawerEl = document.createElement('aside');
      drawerEl.className = 'rt-drawer';
      drawerEl.setAttribute('aria-label', '个性化外观设置');
      var swatches = '';
      paletteKeys().forEach(function (pid) {
        var p = palettes[pid];
        swatches += '<button type="button" class="rt-swatch" data-rt-palette="' + pid + '" title="' + pid + '" style="background:linear-gradient(135deg,' + p[0] + ',' + p[1] + ');"></button>';
      });
      var html = '';
      html += '<div class="rt-drawer-head"><strong>🎨 个性化外观</strong><button type="button" class="rt-drawer-close" data-rt-close aria-label="关闭">✕</button></div>';
      html += '<div class="rt-drawer-body">';
      html += '<div class="rt-group"><div class="rt-group-title">深浅色</div><div class="rt-seg rt-theme-seg">' +
        '<button type="button" data-rt-theme="auto">跟随系统</button>' +
        '<button type="button" data-rt-theme="light">浅色</button>' +
        '<button type="button" data-rt-theme="dark">深色</button></div></div>';
      html += '<div class="rt-group"><div class="rt-group-title">配色预设</div><div class="rt-swatches">' + swatches + '</div>' +
        '<div class="rt-row"><label>自定义主色</label><input type="color" class="rt-accent" value="#5b8def"><button type="button" class="rt-btn rt-accent-reset" style="flex:0 0 auto;padding:7px 12px;">重置</button></div></div>';
      html += '<div class="rt-group"><div class="rt-group-title">排版尺寸</div>' +
        '<div class="rt-row"><label>卡片圆角</label><input type="range" class="rt-radius" min="0" max="40" step="1"><output class="rt-radius-out"></output></div>' +
        '<div class="rt-row"><label>字号缩放</label><input type="range" class="rt-font" min="90" max="115" step="1"><output class="rt-font-out"></output></div></div>';
      html += '<div class="rt-group"><div class="rt-group-title">页面背景</div>' +
        '<div class="rt-seg rt-bg-seg">' +
        '<button type="button" data-rt-bg="default">默认</button>' +
        '<button type="button" data-rt-bg="image">本地图片</button>' +
        '<button type="button" data-rt-bg="none">纯色</button></div>' +
        '<div class="rt-row"><input type="file" class="rt-bg-file" accept="image/*" style="display:none;">' +
        '<button type="button" class="rt-btn rt-bg-pick">🖼 选择本地背景图</button>' +
        '<button type="button" class="rt-btn rt-bg-clear" style="flex:0 0 auto;padding:8px 12px;">清除</button></div>' +
        '<div class="rt-row"><label>填充方式</label><select class="rt-select rt-bg-fit">' +
        '<option value="cover">覆盖</option><option value="contain">完整</option><option value="fill">拉伸</option><option value="repeat">平铺</option></select></div>' +
        '<p class="rt-note rt-bg-note"></p></div>';
      html += '<div class="rt-group"><div class="rt-group-title">动态背景与交互</div>' +
        '<div class="rt-seg rt-ambient-seg">' +
        '<button type="button" data-rt-ambient="none">无</button>' +
        '<button type="button" data-rt-ambient="stars">星幕</button>' +
        '<button type="button" data-rt-ambient="dome">穹顶光效</button></div>' +
        '<label class="rt-check"><span>点击涟漪</span><input type="checkbox" class="rt-ripple-chk"></label>' +
        '<label class="rt-check"><span>过渡动画</span><input type="checkbox" class="rt-anim-chk"></label></div>';
      html += '<p class="rt-note">外观设置保存在当前浏览器（localStorage），随时可以恢复默认。</p>';
      html += '</div>';
      html += '<div class="rt-drawer-foot"><button type="button" class="rt-btn rt-reset">恢复默认</button><button type="button" class="rt-btn primary rt-done">完成</button></div>';
      drawerEl.innerHTML = html;
      document.body.appendChild(overlayEl);
      document.body.appendChild(drawerEl);
      bindDrawer();
      overlayEl.addEventListener('click', closeDrawer);
      drawerEl.querySelector('[data-rt-close]').addEventListener('click', closeDrawer);
      drawerEl.querySelector('.rt-done').addEventListener('click', closeDrawer);
    }
    function openDrawer() {
      if (!drawerEl) buildDrawer();
      syncDrawer();
      overlayEl.classList.add('open');
      drawerEl.classList.add('open');
    }
    function closeDrawer() {
      if (overlayEl) overlayEl.classList.remove('open');
      if (drawerEl) drawerEl.classList.remove('open');
    }

    function bindDrawer() {
      var q = function (sel) { return drawerEl.querySelector(sel); };
      var qa = function (sel) { return drawerEl.querySelectorAll(sel); };
      var i;
      var themeBtns = qa('.rt-theme-seg button');
      for (i = 0; i < themeBtns.length; i++) themeBtns[i].addEventListener('click', function (ev) {
        state.theme = ev.currentTarget.getAttribute('data-rt-theme');
        saveState(); applyTheme(); syncDrawer();
      });
      var swatches = qa('[data-rt-palette]');
      for (i = 0; i < swatches.length; i++) swatches[i].addEventListener('click', function (ev) {
        state.palette = ev.currentTarget.getAttribute('data-rt-palette');
        state.accent = '';
        saveState(); applyPalette(); syncDrawer();
      });
      q('.rt-accent').addEventListener('input', function (ev) {
        state.accent = ev.currentTarget.value; saveState(); applyPalette(); syncDrawer();
      });
      q('.rt-accent-reset').addEventListener('click', function () {
        state.accent = ''; saveState(); applyPalette(); syncDrawer();
      });
      q('.rt-radius').addEventListener('input', function (ev) {
        state.radius = Number(ev.currentTarget.value) || 0; saveState(); applyMetrics(); syncDrawer();
      });
      q('.rt-font').addEventListener('input', function (ev) {
        state.fontScale = Number(ev.currentTarget.value) || 100; saveState(); applyMetrics(); syncDrawer();
      });
      var bgBtns = qa('.rt-bg-seg button');
      for (i = 0; i < bgBtns.length; i++) bgBtns[i].addEventListener('click', function (ev) {
        var mode = ev.currentTarget.getAttribute('data-rt-bg');
        state.bgMode = mode; saveState(); applyBackground(); syncDrawer();
        if (mode === 'image' && !state.bgImage) q('.rt-bg-file').click();
      });
      q('.rt-bg-pick').addEventListener('click', function () { q('.rt-bg-file').click(); });
      q('.rt-bg-file').addEventListener('change', function (ev) {
        var file = ev.currentTarget.files && ev.currentTarget.files[0];
        if (!file) return;
        if (file.size > 3 * 1024 * 1024) { toast('图片超过 3 MB，请选择更小的图片'); ev.currentTarget.value = ''; return; }
        var reader = new FileReader();
        reader.onload = function () {
          state.bgImage = String(reader.result || '');
          state.bgMode = 'image';
          saveState(); applyBackground(); syncDrawer();
          toast('已应用本地背景图');
        };
        reader.readAsDataURL(file);
        ev.currentTarget.value = '';
      });
      q('.rt-bg-clear').addEventListener('click', function () {
        state.bgImage = '';
        if (state.bgMode === 'image') state.bgMode = 'default';
        saveState(); applyBackground(); syncDrawer();
      });
      q('.rt-bg-fit').addEventListener('change', function (ev) {
        state.bgFit = ev.currentTarget.value || 'cover'; saveState(); applyBackground();
      });
      var ambBtns = qa('.rt-ambient-seg button');
      for (i = 0; i < ambBtns.length; i++) ambBtns[i].addEventListener('click', function (ev) {
        state.ambient = ev.currentTarget.getAttribute('data-rt-ambient');
        saveState(); applyAmbient(); syncDrawer();
      });
      q('.rt-ripple-chk').addEventListener('change', function (ev) {
        state.ripple = !!ev.currentTarget.checked; saveState();
      });
      q('.rt-anim-chk').addEventListener('change', function (ev) {
        state.anim = !!ev.currentTarget.checked; saveState(); applyAnimFlag();
      });
      q('.rt-reset').addEventListener('click', function () {
        state = defaults(); state.ripple = !!cfg.clickRipple;
        saveState(); applyAll(); syncDrawer(); toast('已恢复默认外观');
      });
    }

    function syncDrawer() {
      if (!drawerEl) return;
      var seg = function (selector, attr, value) {
        var btns = drawerEl.querySelectorAll(selector + ' button');
        for (var i = 0; i < btns.length; i++) btns[i].classList.toggle('active', btns[i].getAttribute(attr) === value);
      };
      seg('.rt-theme-seg', 'data-rt-theme', state.theme);
      seg('.rt-bg-seg', 'data-rt-bg', state.bgMode);
      seg('.rt-ambient-seg', 'data-rt-ambient', state.ambient);
      var sw = drawerEl.querySelectorAll('[data-rt-palette]');
      for (var j = 0; j < sw.length; j++) {
        sw[j].classList.toggle('active', sw[j].getAttribute('data-rt-palette') === state.palette && !state.accent);
      }
      var pal = palettes[state.palette] || palettes.aurora;
      drawerEl.querySelector('.rt-accent').value = /^#[0-9a-fA-F]{6}$/.test(state.accent || '') ? state.accent : pal[0];
      var radius = Number(state.radius) || 0;
      drawerEl.querySelector('.rt-radius').value = String(radius);
      drawerEl.querySelector('.rt-radius-out').textContent = radius + 'px';
      var fs = Number(state.fontScale) || 100;
      drawerEl.querySelector('.rt-font').value = String(fs);
      drawerEl.querySelector('.rt-font-out').textContent = fs + '%';
      drawerEl.querySelector('.rt-bg-fit').value = state.bgFit || 'cover';
      drawerEl.querySelector('.rt-ripple-chk').checked = !!state.ripple;
      drawerEl.querySelector('.rt-anim-chk').checked = state.anim !== false;
      drawerEl.querySelector('.rt-bg-note').textContent = state.bgImage
        ? '已选择本地背景图（保存在当前浏览器）'
        : '尚未选择本地背景图；单张图片建议不超过 3 MB。';
    }
    function applyAll() {
      applyTheme();
      applyPalette();
      applyMetrics();
      applyBackground();
      applyAnimFlag();
      applyAmbient();
    }

    /* ---- 站内搜索（Ctrl + K） ---- */
    var searchEl = null;
    var searchInput = null;
    var searchResultsEl = null;
    var searchItems = [];
    var searchIndex = -1;
    function escapeHtml(v) {
      return String(v == null ? '' : v).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }
    function collectSearchTargets() {
      var out = [];
      var seen = [];
      var nodes = document.querySelectorAll('.site-main h1, .site-main h2, .site-main h3, .site-main h4, .site-main p, .site-main li, .site-main blockquote');
      for (var i = 0; i < nodes.length; i++) {
        var el = nodes[i];
        var own = '';
        for (var c = 0; c < el.childNodes.length; c++) {
          if (el.childNodes[c].nodeType === 3) own += el.childNodes[c].textContent;
        }
        var text = String(own || el.textContent || '').replace(/\s+/g, ' ').trim();
        if (text.length < 2 || seen.indexOf(text) >= 0) continue;
        seen.push(text);
        out.push({ type: 'section', title: text.length > 42 ? text.slice(0, 42) + '…' : text, text: text, el: el });
      }
      var links = document.querySelectorAll('.site-nav a, .site-brand');
      for (var j = 0; j < links.length; j++) {
        var a = links[j];
        var label = String(a.textContent || '').replace(/\s+/g, ' ').trim();
        if (!label) continue;
        out.push({ type: 'page', title: label, text: '页面 · ' + label, href: a.getAttribute('href') || '', el: a });
      }
      return out;
    }
    function renderSearchResults(query) {
      if (!searchResultsEl) return;
      searchResultsEl.innerHTML = '';
      searchItems = [];
      searchIndex = -1;
      var tokens = String(query || '').toLowerCase().split(/\s+/).filter(function (t) { return !!t; });
      if (!tokens.length) {
        searchResultsEl.innerHTML = '<div class="rt-search-empty">输入关键词搜索当前页面的标题、正文、卡片与页面链接</div>';
        return;
      }
      var all = collectSearchTargets();
      for (var i = 0; i < all.length && searchItems.length < 24; i++) {
        var it = all[i];
        var hay = (it.title + ' ' + it.text).toLowerCase();
        var ok = true;
        for (var k = 0; k < tokens.length; k++) {
          if (hay.indexOf(tokens[k]) < 0) { ok = false; break; }
        }
        if (!ok) continue;
        searchItems.push(it);
        var btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'rt-search-item' + (searchItems.length === 1 ? ' active' : '');
        btn.innerHTML = '<span class="rt-search-item-title">' + escapeHtml(it.title) + '</span>' +
          '<span class="rt-search-item-snippet">' + escapeHtml(it.text.slice(0, 120)) + '</span>';
        (function (item) { btn.addEventListener('click', function () { openSearchResult(item); }); })(it);
        searchResultsEl.appendChild(btn);
      }
      if (!searchItems.length) {
        searchResultsEl.innerHTML = '<div class="rt-search-empty">没有找到匹配「' + escapeHtml(query) + '」的内容</div>';
      } else {
        searchIndex = 0;
      }
    }
    function openSearchResult(item) {
      closeSearch();
      if (!item) return;
      if (item.type === 'page' && item.href) { window.location.href = item.href; return; }
      if (item.el && item.el.scrollIntoView) {
        item.el.scrollIntoView({ behavior: 'smooth', block: 'center' });
        item.el.classList.remove('rt-hit');
        void item.el.offsetWidth;
        item.el.classList.add('rt-hit');
        setTimeout(function () { if (item.el) item.el.classList.remove('rt-hit'); }, 2100);
      }
    }

    function buildSearch() {
      searchEl = document.createElement('div');
      searchEl.className = 'rt-search';
      searchEl.hidden = true;
      searchEl.innerHTML =
        '<div class="rt-search-box" role="dialog" aria-modal="true" aria-label="站内搜索">' +
        '<div class="rt-search-input-row"><span>🔍</span>' +
        '<input class="rt-search-input" type="text" placeholder="搜索站内内容…" autocomplete="off" spellcheck="false">' +
        '<kbd class="rt-search-kbd">Esc</kbd></div>' +
        '<div class="rt-search-results"></div>' +
        '<div class="rt-search-tip">Ctrl / ⌘ + K 打开 · ↑↓ 选择 · Enter 打开结果</div></div>';
      document.body.appendChild(searchEl);
      searchInput = searchEl.querySelector('.rt-search-input');
      searchResultsEl = searchEl.querySelector('.rt-search-results');
      searchEl.addEventListener('mousedown', function (ev) { if (ev.target === searchEl) closeSearch(); });
      searchInput.addEventListener('input', function () { renderSearchResults(searchInput.value); });
      searchInput.addEventListener('keydown', function (ev) {
        if (ev.key === 'Escape') { closeSearch(); return; }
        var items = searchResultsEl.querySelectorAll('.rt-search-item');
        if (!items.length) return;
        if (ev.key === 'ArrowDown') {
          ev.preventDefault();
          searchIndex = (searchIndex + 1) % items.length;
          highlightSearch(items);
        } else if (ev.key === 'ArrowUp') {
          ev.preventDefault();
          searchIndex = (searchIndex - 1 + items.length) % items.length;
          highlightSearch(items);
        } else if (ev.key === 'Enter') {
          ev.preventDefault();
          if (searchIndex >= 0 && searchItems[searchIndex]) openSearchResult(searchItems[searchIndex]);
        }
      });
    }
    function highlightSearch(items) {
      for (var i = 0; i < items.length; i++) items[i].classList.toggle('active', i === searchIndex);
      if (items[searchIndex] && items[searchIndex].scrollIntoView) items[searchIndex].scrollIntoView({ block: 'nearest' });
    }
    function openSearch() {
      if (!searchEl) buildSearch();
      searchEl.hidden = false;
      searchInput.value = '';
      renderSearchResults('');
      setTimeout(function () { searchInput.focus(); }, 20);
    }
    function closeSearch() {
      if (searchEl) searchEl.hidden = true;
    }
    document.addEventListener('keydown', function (ev) {
      if ((ev.ctrlKey || ev.metaKey) && String(ev.key).toLowerCase() === 'k') {
        if (!cfg.siteSearch) return;
        ev.preventDefault();
        if (searchEl && !searchEl.hidden) closeSearch(); else openSearch();
        return;
      }
      if (ev.key === 'Escape') {
        if (searchEl && !searchEl.hidden) closeSearch();
        if (drawerEl && drawerEl.classList.contains('open')) closeDrawer();
      }
    });
    window.MoeSiteUI = { openSettings: openDrawer, openSearch: openSearch, toast: toast };
    if (window.matchMedia) {
      try {
        var mq = window.matchMedia('(prefers-color-scheme: dark)');
        if (mq.addEventListener) mq.addEventListener('change', function () { if (state.theme === 'auto') applyTheme(); });
      } catch (e) {}
    }
    applyAll();
  }
/* @moesite:part:fx-runtime-ui:end */

/* @moesite:part:fx-core-tail:start */
  /* ---------- 预览模式下的链接守卫 ----------
     点击站内页面链接时通知编辑器切换页面标签；
     点击外部链接时交给系统默认浏览器打开，避免 iframe 跳走。 */
  function setupLinkGuard() {
    if (!inFrame) return;
    document.addEventListener(
      'click',
      function (ev) {
        var el = ev.target;
        while (el && el.nodeType === 1 && el.tagName !== 'A') el = el.parentNode;
        if (!el || el.nodeType !== 1) return;
        // 带可视化点击逻辑的按钮由专用交互处理，不当作普通页面链接跳转
        if (el.getAttribute('data-btn-action') && el.getAttribute('data-btn-action') !== 'none') return;
        var raw = el.getAttribute('href') || '';
        var href = raw.trim();
        if (!href || href.charAt(0) === '#') return;
        var lower = href.toLowerCase();
        if (/^[a-z0-9][a-z0-9-]*\.html(#.*)?$/.test(lower)) {
          ev.preventDefault();
          try {
            window.parent.postMessage(
              { type: 'moesite:navigate', file: lower.split('#')[0] },
              '*'
            );
          } catch (e) {}
          return;
        }
        if (/^(https?:|mailto:|tel:)/i.test(lower)) {
          ev.preventDefault();
          try {
            window.parent.postMessage({ type: 'moesite:external', href: raw }, '*');
          } catch (e) {}
        }
      },
      true
    );
  }

  /* 每一步都用 try/catch 包起来：某一步出错不影响其它功能 */
  function safe(fn) {
    try {
      fn();
    } catch (e) {
      /* 忽略单个功能的异常，保证页面内容始终可见 */
    }
  }
/* @moesite:part:fx-core-tail:end */

  /* @moesite:init:start */
  safe(restoreScroll);
  safe(buildFx);
  safe(setupEffects);
  safe(setupButtonEffects);
  safe(setupBlockInteractions);
  safe(setupRuntimeUI);
  safe(setupBackendBridge);
  safe(setupReveal);
  safe(trackScroll);
  safe(setupLinkGuard);
  /* @moesite:init:end */
})();
