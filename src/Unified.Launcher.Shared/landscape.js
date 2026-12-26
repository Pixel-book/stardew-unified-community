// The orchard at Mill Creek. Draw the terrain once per size and season.
(function () {
  'use strict';
  // Zenith, horizon, light, cloud shade, ridges, foliage, grass, bank,
  // water, roof tiles, timber, plaster, window light and blossom.
  const palettes = {
    spring: '358fda fff4c3 fffcea b1def0 90bdcb 609ca4 387b81 204d49 39804e 78b63c bddd51 9aca4b dade69 a86438 298aa3 55cbcc 9b3931 e66034 ffab56 512e2c a35733 ffe3a1 fff49e ff96ae',
    sunset: '69418b ffa34b fff8ac f38468 b56076 814969 5c4061 332741 773d43 b04031 f78332 d88332 ffc14b 90423b 653e71 e07575 732c48 b93831 ff8934 3c2036 8d4131 ffb65c fff893 ffd75f',
    night:  '0e103e 5679b7 fff7ce 41487f 485899 303e7a 242859 101533 152855 225079 498e98 214668 336e81 363352 121e53 365599 301e48 56315c 977190 150f30 513556 9e7691 ffc653 a58dd8',
    winter: '548bc7 f8daea fffff9 c8caef a1abda 7088be 466099 203258 24517a 799fca eefbff c4defa f4fafa 716286 295183 80badb 6c3753 b44a4d ff9962 392744 844458 ffdfae ffc04e ffb399'
  };

  function createScene(canvas, theme, w, h) {
    const night = theme === 'night', snow = theme === 'winter';
    const [sky, haze, sun, shade, far, mid, ridge, ink, leaf, bud, tip,
      lawn, straw, dirt, deep, aqua, tile, red, rim, dark, wood, cream,
      light, flower] = (palettes[theme] || palettes.spring).split(' ').map(s => '#' + s);
    const {round, sin, cos, PI, sqrt} = Math;
    const turn = 2 * PI;
    let seed = 5391;
    const random = () => (seed = seed * 16807 % 2147483647) / 2147483647;
    const pick = n => Math.floor(n * random());
    const portrait = w < h;
    const base = round(h * (portrait ? .53 : .64));
    const bx = round(w * (portrait ? .70 : .83)), by = base;
    const mx = round(w * (portrait ? .24 : .16)), my = base - 45;
    const sx = portrait ? round(w * .8) : bx + 4;
    const sy = round(base * (theme === 'sunset' ? .5 : .35));
    const view = canvas.getContext('2d');
    function layer() {
      const buf = document.createElement('canvas');
      buf.width = w;
      buf.height = h;
      return buf.getContext('2d');
    }
    const skyLayer = layer(), land = layer();
    let g = skyLayer;
    function box(x, y, width, height, c) {
      g.fillStyle = c;
      g.fillRect(round(x), round(y), round(width), round(height));
    }
    function oval(x, y, a, b, c) {
      for (let j = -b; j <= b; j++) {
        const d = round(a * sqrt(1 - (j / (b + .25)) ** 2));
        box(x - d, y + j, 2 * d + 1, 1, c);
      }
    }
    function line(x, y, dx, dy, c, size = 1) {
      const n = Math.ceil(Math.max(Math.abs(dx), Math.abs(dy)));
      for (let i = 0; i <= n; i++)
        box(x + i * dx / n, y + i * dy / n, size, size, c);
    }
    const wash = g.createLinearGradient(0, 0, 0, base * .8);
    wash.addColorStop(0, sky);
    wash.addColorStop(1, haze);
    box(0, 0, w, h, wash);
    for (const r of [36, 27, 21, 17]) {
      g.globalAlpha = r === 17 ? 1 : .13;
      oval(sx, sy, r, r, sun);
    }
    g.globalAlpha = 1;
    if (night) {
      oval(sx - 6, sy + 3, 3, 2, '#ddd9c3');
      oval(sx - 1, sy + 9, 2, 1, '#ddd9c3');
      oval(sx + 7, sy - 7, 2, 2, '#ddd9c3');
    }
    const stars = Array.from({length: night ? round(w / 4) : 0},
      () => [pick(w), pick(base * .7), random() * turn]);
    const clouds = Array.from({length: 7}, (_, i) => {
      const ctx = layer();
      ctx.canvas.width = 98;
      ctx.canvas.height = 27;
      g = ctx;
      const frost = night ? mid : theme === 'sunset' ? '#ffd08a' : sun;
      box(0, 22, 89, 2, shade);
      box(13, 25, 30, 1, shade);
      for (let j = 0; j < 8; j++) {
        const a = 6 + pick(6), b = round(3 + sin(j * .48) * (4 + pick(6)));
        oval(12 + j * 10, 23 - b, a, b, shade);
        oval(11 + j * 10, 20 - b, a, b - 1, frost);
      }
      box(31, 21, 66, 1, frost);
      return [ctx.canvas, (i + random()) / 7, round(base * (.07 + i * .081)) - 17];
    });

    g = land;
    // Successive ranges with snow on the sunward slopes.
    for (let band = 0; band < 3; band++) {
      const c = [far, mid, ridge][band];
      let noise = 0;
      for (let x = 0; x < w; x++) {
        noise = noise * .87 + random() * 2 - 1;
        const u = x / (44 + band * 6) + band * 3;
        const slope = Math.abs(sin(u));
        const y = base - 69 + band * 18 + slope * (36 - band * 9) + 8 * sin(u * 3.2) + noise;
        box(x, y, 1, 105, c);
        if (!band && slope < .48)
          box(x, y, 1, Math.max(0, 13 - slope * 27 + 2 * sin(x * .5) + pick(3)), night ? haze : shade);
        if (band === 2 && pick(4) === 0)
          for (let j = 0; j < 4; j++) box(x - j, y - 6 + j * 2, 1 + j * 2, 4, c);
      }
    }
    for (let x = 0; x < w; x++) {
      const y = base - 13 + 5 * sin(x * .041);
      box(x, y, 1, h, lawn);
      box(x, y, 1, 3 + pick(3), bud);
    }
    for (let i = 0; i < w; i++) box(pick(w), base - 4 + pick(h - base), 1 + pick(10), 1, pick(2) ? straw : bud);

    function tree(x, y, r, pink) {
      oval(x, y, r, 3, leaf);
      box(x - 3, y - r * 2, 7, r * 2, dark);
      box(x, y - r * 2, 2, r * 2 - 1, wood);
      for (const s of [-1, 1]) line(x, y - 5, s * r, -r, dark, 3);
      const colors = pink ? [tile, flower, '#ffe4df'] : [leaf, bud, tip];
      const clumps = [];
      for (let k = 0; k < 18; k++) {
        const a = k * 2.4, d = r * sqrt(k / 18);
        const cx = x + round(d * cos(a)), cy = y - r * 2 + round(d * sin(a));
        const size = round(r * .55) + pick(4);
        oval(cx, cy, size + 1, size, ink);
        clumps.push([cx, cy, size]);
      }
      clumps.sort((a,b) => b[1] - a[1]);
      for (const [cx, cy, size] of clumps) {
        oval(cx, cy, size, size - 1, colors[0]);
        oval(cx - 1, cy - 2, size - 1, size - 3, colors[1]);
        for (let j = 0; j < size; j++)
          box(cx - size + pick(size * 2), cy - size + pick(5), 2 + pick(3), 2, colors[2]);
      }
    }
    for (let x = 0; x < w; x += 16 + pick(14))
      if (Math.abs(x - mx) > 24) tree(x, base - 7, 6 + pick(5), false);
    // Limewashed mill with a tapered tower.
    for (let j = 0; j < 34; j++) {
      const r = 7 + Math.floor(j / 7);
      box(mx - r, my + j, r * 2, 1, dark);
      box(mx - r + 1, my + j, r * 2 - 2, 1, cream);
      box(mx + r - 5, my + j, 4, 1, wood);
      if (j % 6 === 0) box(mx - r + 2, my + j, 3, 1, wood);
    }
    for (let j = 0; j < 13; j++) box(mx - j, my - 10 + j, 2 * j, 2, j < 10 ? red : dark);
    box(mx - 2, my + 11, 4, 6, dark);
    box(mx - 3, my + 24, 6, 10, wood);
    tree(bx + 32, by - 6, 16, theme === 'spring');
    tree(bx - 31, by - 3, 10, false);
    oval(bx, by, 42, 4, leaf);
    // Timber barn, gable, shingled roof and lit loft.
    box(bx - 30, by - 27, 62, 28, dark);
    for (let j = 0; j < 60; j += 4) box(bx - 29 + j, by - 26, 3, 25, j < 32 ? red : tile);
    const chimney = bx + 18;
    box(chimney, by - 53, 7, 19, dark);
    box(chimney + 1, by - 52, 4, 13, wood);
    box(chimney - 1, by - 54, 9, 3, dark);
    for (let j = 0; j <= 23; j++) {
      const d = round(.83 * j), y = by - 48 + j, x = bx - 13;
      box(x - d - 2, y, d * 2 + 37, 2, dark);
      box(x - d, y, d * 2, 1, j % 4 ? red : tile);
      box(x + d, y, 33, 1, snow ? (j % 5 ? tip : lawn) : (j % 5 ? red : tile));
      box(x - d - 1, y, 3, 1, cream);
      box(x + d - 1, y, 3, 1, rim);
      if (j % 5 === 1) box(x + d + pick(20), y, 9, 1, snow ? tip : rim);
    }
    for (const x of [-29, 1, 29]) box(bx + x, by - 23, 2, 23, cream);
    for (const [x, y] of [[-13,-31],[10,-14],[23,-14]]) {
      box(bx + x - 5, by + y - 5, 10, 11, cream);
      box(bx + x - 4, by + y - 4, 8, 9, dark);
      for (const u of [-3,1]) box(bx + x + u, by + y - 3, 2, 6, light);
      box(bx + x - 4, by + y, 8, 1, wood);
    }
    box(bx - 24, by - 20, 21, 20, cream);
    box(bx - 22, by - 18, 17, 18, wood);
    for (const s of [-1,1]) line(bx - 14 + s * 7, by - 17, -s * 14, 15, cream, 2);
    box(bx - 14, by - 18, 1, 18, dark);
    for (let j = 0; j < h - base; j++) {
      const x = bx - 14 + sin(j * .08) * 18;
      box(x - j * .45 - 9, base + 1 + j, 19 + j * .9, 1, pick(5) ? straw : dirt);
    }
    for (let x = bx + 12; x < w; x += 16) {
      box(x, base + 9, 16, 3, dark);
      box(x, base + 9, 16, 1, cream);
      box(x, base + 5, 4, 12, wood);
      box(x, base + 5, 4, 2, cream);
    }
    const bank = x => base + (h - base) * .44 + 6 * sin(x / 32);
    const shore = x => h - 16 + 7 * sin(x / 49) - 25 * (2 * x / w - 1) ** 4;
    for (let x = 0; x < w; x++) {
      const y = bank(x), z = shore(x);
      box(x, y - 6, 1, 7, dirt);
      box(x, y - 7 - pick(4), 1, 5, bud);
      box(x, y, 1, h, aqua);
      box(x, y, 1, 4 + pick(4), deep);
      box(x, z, 1, h - z, ink);
      box(x, z - pick(5), 1, 5, leaf);
      if (pick(4) === 0) box(x, y - 9 - pick(3), 2, 2, flower);
    }
    for (let i = 0; i < w; i++) {
      const x = pick(w);
      box(x, bank(x) + pick(shore(x) - bank(x)), pick(7), 1, pick(3) ? deep : shade);
    }
    tree(4, base + 23, 26, theme === 'spring');
    tree(w - 3, base + 22, 21, false);
    for (let i = 0; i < w / 2; i++) {
      const x = pick(w), y = shore(x) + pick(18);
      box(x, y - 6, 1, 7, bud);
      box(x - 1, y - 3, 3, 1, tip);
      if (pick(4) === 0) box(x - 1, y - 7, 3, 2, pick(2) ? flower : sun);
    }
    const ripples = Array.from({length: 55}, () => [pick(w), random(), random()]);
    const flecks = Array.from({length: snow ? 100 : 22}, () => [random(), random(), random()]);
    return function draw(t) {
      g = view;
      g.drawImage(skyLayer.canvas, 0, 0);
      for (const [x,y,a] of stars) {
        const f = sin(a + t * turn * 11);
        g.globalAlpha = .65 + .35 * f;
        box(x,y,1,1,sun);
        if (f > .96) {
          box(x-1,y,3,1,sun);
          box(x,y-1,1,3,sun);
        }
      }
      g.globalAlpha = .78;
      for (const [cloud, a, y] of clouds)
        g.drawImage(cloud, round((a + t) % 1 * (w + 100)) - 99, y);
      g.globalAlpha = 1;
      g.drawImage(land.canvas, 0, 0);
      for (let j = 0; j < 5; j++) {
        const f = (t * 10 + j / 5) % 1;
        g.globalAlpha = .55 * (1 - f);
        oval(chimney + 3 + f * f * 24, by - 56 - f * 26, 2 + round(f * 4), 2 + round(f * 2), sun);
      }
      g.globalAlpha = 1;
      for (let j = 0; j < 4; j++) {
        const a = turn * (t * 4 + j / 4) + .62;
        const u = cos(a), v = sin(a);
        for (let i = 0; i < 7; i++) {
          const start = i === 0 ? 0 : 7;
          line(mx + start * u - i*v, my + start*v + i*u, (28-start)*u, (28-start)*v,
            i === 0 ? dark : i === 6 ? wood : cream, 2);
        }
        for (let k = 8; k <= 28; k += 5)
          line(mx + k*u, my + k*v, -6*v, 6*u, wood);
      }
      oval(mx+1,my+1,4,4,dark);
      oval(mx,my,2,2,rim);
      for (const [x,y,a] of ripples) {
        const f = (a + t * 18) % 1;
        g.globalAlpha = sin(f * PI);
        box(x + f * 6, bank(x) + 2 + y * (shore(x)-bank(x)-5), 1+6*g.globalAlpha, 1, sun);
      }
      for (const [a,b,c] of flecks) {
        const f = t * turn * 7 + c * turn;
        g.globalAlpha = .65 + .35 * sin(f);
        box(a*w + 6*sin(f), snow ? (b+t*3)%1*h : base+b*(h-base)+5*cos(f),
          2, 2, snow || night ? sun : flower);
      }
      g.globalAlpha = 1;
    };
  }

  window.UnifiedLandscape = {
    preview(canvas, theme) {
      createScene(canvas, theme, canvas.width, canvas.height)(.15);
    },
    mount(canvas, theme) {
      const motion = window.matchMedia('(prefers-reduced-motion: reduce)');
      const scene = canvas.closest('.scene');
      let timer, draw, elapsed = 0, last;
      function frame() {
        clearTimeout(timer);
        if (!draw || document.hidden) { last = undefined; return; }
        const now = performance.now();
        if (last !== undefined) elapsed += Math.min(200, now - last);
        draw(elapsed % 48000 / 48000);
        const still = motion.matches || scene?.classList.contains('still') || scene?.classList.contains('departing');
        last = still ? undefined : now;
        if (!still) timer = setTimeout(frame, 80);
      }
      function resize() {
        const {clientWidth: width, clientHeight: height} = canvas;
        if (!width || !height) { draw = null; frame(); return; }
        const scale = Math.max(Math.min(width, height) / 242, width / 840, height / 620);
        const w = roundSize(width / scale), h = roundSize(height / scale);
        if (draw && canvas.width === w && canvas.height === h) return;
        canvas.width = w;
        canvas.height = h;
        draw = createScene(canvas, theme, w, h);
        frame();
      }
      function roundSize(n) { return Math.max(1, Math.round(n)); }
      canvas.style.imageRendering = 'pixelated';
      const observer = new ResizeObserver(resize);
      observer.observe(canvas);
      const classes = new MutationObserver(frame);
      if (scene) classes.observe(scene, {attributes:true, attributeFilter:['class']});
      motion.addEventListener('change', frame);
      document.addEventListener('visibilitychange', frame);
      resize();
      return {
        setTheme(value) {
          if (value === theme) return;
          theme = value;
          draw = null;
          resize();
        },
        dispose() {
          clearTimeout(timer);
          observer.disconnect();
          classes.disconnect();
          motion.removeEventListener('change', frame);
          document.removeEventListener('visibilitychange', frame);
          draw = null;
        }
      };
    }
  };
})();
