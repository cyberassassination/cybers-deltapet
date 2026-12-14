// A fixed-seed night landscape. Paint one low-resolution raster per viewport,
// with a quiet space for the page title and a level bank for the camp.
(() => {
  'use strict';
  const canvas = document.getElementById('landscape');
  if (!canvas) return;
  const ctx = canvas.getContext('2d', { alpha: false });
  if (!ctx) return;
  let painted = false;

  function paint() {
    const width = canvas.clientWidth || window.innerWidth;
    const height = canvas.clientHeight || window.innerHeight;
    const pixel = Math.max(2, Math.round(Math.min(width / 445, height / 300)), width / 850, height / 500);
    const w = Math.round(width / pixel), h = Math.round(height / pixel);
    if (!w || !h || (painted && canvas.width === w && canvas.height === h)) return;
    canvas.width = w;
    canvas.height = h;
    const scene = new Uint32Array(w * h);
    const portrait = w < h;
    const water = Math.round(h * .672), shore = Math.round(h * .79);
    const unit = Math.min(h / 300, w / 290);
    let seed = 117042;
    const rand = () => ((seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 4294967296);
    const pick = (a, b) => a + Math.floor(rand() * (b - a + 1));
    const clamp = t => Math.min(1, Math.max(0, t));
    const mix = (a, b, t) => {
      const s = 1 - t;
      return (Math.round((a >> 16) * s + (b >> 16) * t) << 16) |
        (Math.round(((a >> 8) & 255) * s + ((b >> 8) & 255) * t) << 8) |
        Math.round((a & 255) * s + (b & 255) * t);
    };
    function dot(x, y, color) {
      x = Math.round(x); y = Math.round(y);
      if (x >= 0 && y >= 0 && x < w && y < h) scene[y * w + x] = color;
    }
    function bar(x, y, len, color) {
      x = Math.round(x); y = Math.round(y); len = Math.round(len);
      if (y >= 0 && y < h && x < w && x + len > 0 && len > 0)
        scene.fill(color, y * w + Math.max(0, x), y * w + Math.min(w, x + len));
    }
    function box(x, y, wide, tall, color) {
      for (let i = 0; i < tall; i++) bar(x, y + i, wide, color);
    }
    function glow(cx, cy, rx, ry, color, strength) {
      for (let y = Math.max(0, Math.floor(cy - ry)); y < Math.min(h, cy + ry); y++) {
        for (let x = Math.max(0, Math.floor(cx - rx)); x < Math.min(w, cx + rx); x++) {
          const fade = 1 - ((x - cx) / rx) ** 2 - ((y - cy) / ry) ** 2;
          const n = y * w + x;
          if (fade > 0) scene[n] = mix(scene[n], color, strength * fade ** 3);
        }
      }
    }
    function star(x, y, hue, size) {
      glow(x, y, 3 * size, 3 * size, hue, .17);
      for (let i = -size; i <= size; i++) {
        const c = i === 0 ? 0xfff7ee : mix(hue, 0x584b99, Math.abs(i) / (size + 1));
        if (Math.abs(i) < size) dot(x + i, y, c);
        dot(x, y + i, c);
      }
    }

    // Indigo at the zenith, a thin belt of warm haze above the water.
    const stops = [[0,0x06081e],[.23,0x111033],[.43,0x251750],[.53,0x452572],
                   [.60,0x8c4c98],[.64,0xd875a0],[.68,0xffb49f]];
    let band = 0;
    for (let y = 0; y <= water; y++) {
      const t = Math.min(.68, y / h);
      while (stops[band + 1][0] < t) band++;
      const [a, ca] = stops[band], [b, cb] = stops[band + 1];
      bar(0, y, w, mix(ca, cb, (t - a) / (b - a)));
    }
    glow(w * .52, water, w * .52, h * .177, 0xffb8a6, .5);
    glow(w * .13, h * .26, w * .32, h * .56, 0x493782, .36);
    glow(w * .91, h * .4, w * .34, h * .46, 0x55368a, .4);
    for (let i = 0; i < w * h / 165; i++) {
      const x = pick(0, w - 1), y = pick(0, Math.floor(h * .60));
      const center = Math.abs(x / w - .5) < (portrait ? .33 : .245) && y > h * .13;
      const n = y * w + x;
      const light = rand() ** 3;
      if (center && rand() < .65) continue;
      const color = [0xa0c9ff,0xffcced,0xefdcff,0x9c90ff][i % 4];
      if (!center && light > .957 && y < h * .50) star(x, y, color, pick(2, 3));
      else scene[n] = mix(scene[n], color, (.12 + light * .82) * (center ? .39 : 1));
    }

    // The moon is cut directly into the existing sky, retaining the starlight.
    const mx = Math.round(w * (portrait ? .845 : .817)), my = Math.round(h * (portrait ? .109 : .153));
    const radius = Math.max(8, Math.round(16 * unit));
    glow(mx, my, radius * 4.5, radius * 4.5, 0x9188ff, .32);
    glow(mx, my, radius * 2, radius * 2, 0xe1c8ff, .27);
    for (let y = -radius; y <= radius; y++) {
      for (let x = -radius; x <= radius; x++) {
        const dist = Math.hypot(x, y);
        if (dist > radius + .15) continue;
        const cut = Math.hypot(x - radius * .41, y + radius * .28);
        if (cut < radius * .934) continue;
        dot(mx + x, my + y, dist > radius - 1 || cut < radius ? 0xf8d8ff : 0xfff4df);
      }
    }
    star(mx + radius + 4, my - 2, 0xfce0ff, 2);
    const sx = Math.round(w * (portrait ? .105 : .142)), sy = Math.round(h * .158);
    const tail = Math.round(50 * unit);
    for (let i = 0; i < tail; i++) {
      const x = sx + i, y = sy - Math.round(i * .36);
      const n = y * w + x;
      if (n >= 0 && n < scene.length) {
        scene[n] = mix(scene[n], 0xdeb8ff, .88 * (1 - i / tail) ** 2);
        if (i < tail * .5 && i % 4 === 0) dot(x + 1, y + 2, 0x7461b3);
      }
    }
    star(sx, sy, 0xffddff, 3);

    // Broken horizontal cloud ribbons, with a little light under each shelf.
    for (let i = 0; i < 38; i++) {
      const t = rand(), y = Math.floor((.40 + t * .249) * h);
      const left = i % 2 === 0;
      const x = Math.round(w * (left ? rand() * .32 : 1 - rand() * .32));
      const span = pick(15, 72) * unit, depth = pick(2, 8) * unit;
      const base = scene[y * w + Math.min(w - 1, x)];
      const ink = mix(base, 0x482276, .35);
      const glowEdge = mix(base, 0xff92bb, .13 + t * .39);
      for (let j = 0; j < 6; j++) {
        const dx = x + (rand() - .5) * span, r = span * (.1 + rand() * .31);
        const tall = depth * (.4 + rand() * .6);
        for (let k = 0; k < tall; k++) {
          const half = Math.round(r * Math.sqrt(1 - (k / tall) ** 2));
          bar(dx - half, y - k, half * 2, ink);
        }
        if (rand() < .72) bar(dx - r, y + 1, r * (1 + rand()), glowEdge);
      }
    }

    // A midpoint-displaced ridge has both long slopes and broken rock edges.
    function ridge(points, roughness) {
      const profile = new Int16Array(w);
      function split(x, y, ex, ey) {
        if (ex <= x + 1) { profile[x] = Math.round(y); profile[ex] = Math.round(ey); return; }
        const mid = Math.floor((x + ex) / 2);
        const my = (y + ey) / 2 + (rand() - .5) * (ex - x) ** .72 * roughness;
        split(x, y, mid, my); split(mid, my, ex, ey);
      }
      for (let i = 1; i < points.length; i++) {
        const [x, y] = points[i - 1], [ex, ey] = points[i];
        split(Math.round(x * (w - 1)), y * h, Math.round(ex * (w - 1)), ey * h);
      }
      return profile;
    }
    function mountain(points, back, lit, foot) {
      const top = ridge(points, .78);
      for (let x = 0; x < w; x++) {
        const crest = top[x];
        const slope = x < w / 2 ? 1 : -1;
        for (let y = crest; y <= water; y++) {
          const d = y - crest;
          const along = Math.max(0, Math.min(w - 1, x + slope * Math.floor(d * .48)));
          const grade = top[Math.min(w - 1,along + 3)] - top[Math.max(0,along - 3)];
          const facet = Math.max(0, slope * grade);
          const c = mix(mix(back,lit,clamp(facet / 5) * .30), foot, clamp(d / (water - crest + 1)));
          dot(x, y, facet > 1 && d < facet * 1.2 + rand() * 2 ? mix(c,lit,.45) : c);
        }
      }
    }
    mountain([[0,.475],[.10,.542],[.21,.598],[.275,.539],[.40,.634],[.465,.612],[.51,.648],
              [.60,.612],[.656,.55],[.69,.581],[.775,.469],[.814,.505],[.9,.442],[1,.49]],
             0x68408c,0xe998bf,0xc878a0);
    mountain([[0,.50],[.12,.56],[.22,.619],[.335,.598],[.44,.649],[.51,.657],[.624,.632],
              [.71,.589],[.743,.605],[.802,.555],[.89,.52],[1,.459]],
             0x3d286b,0xa562a1,0x835293);

    // A little citadel on a headland. All of the roofs face the sunset.
    const castleX = Math.round(w * .161), baseY = Math.round(h * .623);
    const towerInk = 0x281c53, slate = 0x402969, light = 0x634181;
    function tower(offset, level, halfWidth, spire, flag) {
      const x = castleX + Math.round(offset * unit), y = baseY - Math.round(level * unit);
      const r = Math.max(2, Math.round(halfWidth * unit)), tip = y - Math.round(spire * unit);
      box(x - r, y, r * 2 + 1, baseY - y + 3, towerInk);
      box(x, y, r, baseY - y + 3, slate);
      box(x + r, y, 1, baseY - y + 3, light);
      for (let j = tip; j < y; j++) {
        const spread = Math.floor((r + 2) * ((j - tip) / (y - tip)) ** 1.58);
        bar(x - spread, j, spread * 2 + 1, towerInk);
        if (spread > 1) bar(x + 1, j, spread, slate);
        if (spread > 2) dot(x + spread, j, 0x99558d);
      }
      bar(x - r - 1, y, 2 * r + 3, towerInk);
      bar(x - r, y + 2, 2 * r + 1, light);
      if (flag) {
        box(x,tip - 6,1,7,towerInk);
        bar(x + 1,tip - 6,5,0xce669e); bar(x + 1,tip - 5,8,0xbf5590);
        bar(x + 1,tip - 4,4,0x8b3b81); dot(x,tip - 7,0xffdaaf);
      }
      for (let wy = y + 5; wy < baseY - 3; wy += 7) {
        for (let wx = x - r + 2; wx <= x + r - 1; wx += 3) {
          if (rand() < .25) continue;
          box(wx, wy, 1, pick(2,3), rand() < .45 ? 0xffb386 : 0xb4669c);
          if (rand() < .5) dot(wx, wy + 1, 0xffda9d);
        }
      }
    }
    tower(-17,16,4,14,false); tower(14,19,4,20,false);
    tower(-8,29,4,21,false); tower(3,37,5,24,true);
    tower(21,11,3,14,false); tower(-1,15,10,13,false);
    tower(-12,12,4,15,true); tower(9,22,4,13,false);
    for (let i = -3; i <= 3; i++) {
      const len = 4 - Math.abs(i);
      bar(castleX - len, baseY - 8 + i, len * 2 + 1, 0x191439);
      if (len > 1) bar(castleX - len + 1, baseY - 8 + i, len * 2 - 1, 0xf4a68d);
    }
    box(castleX, baseY - 11, 1, 7, towerInk);
    bar(castleX - 3, baseY - 8, 7, towerInk);
    glow(castleX,baseY - 8,9,9,0xff996d,.21);

    // Fine conifers on the distant shore, then the reflected sky and headland.
    function fir(x, foot, size, ink, rim) {
      const top = foot - size, facing = x > w * .5 ? -1 : 1;
      box(x,top,1,size,ink);
      const step = Math.max(2, Math.floor(size * .16));
      for (let i = 0; i < size * .93; i++) {
        const t = i / size, tier = (i % step) / step;
        const spread = Math.round((.026 + t * .21) * size * (.33 + tier * .86) * (.90 + rand() * .25));
        bar(x - spread, top + i, spread * 2 + 1, ink);
        if (rim && tier > .52 && rand() < .65) dot(x + spread * facing, top + i, rim);
      }
    }
    const bank = ridge([[0,.555],[.095,.624],[.158,.61],[.21,.623],[.27,.654],[.40,.67],[.53,.67],
                        [.65,.659],[.77,.634],[.853,.602],[1,.545]],.49);
    for (let x = 0; x < w; x++) {
      const end = Math.min(bank[x],water);
      box(x, end, 1, water - end + 1, 0x281d52);
      if (rand() < .48 && Math.abs(x / w - .5) > .13)
        fir(x, end + 1, pick(1, Math.max(2, Math.ceil((water - end) * .53))), 0x281d52);
    }
    for (let y = water + 1; y <= shore + 4; y++) {
      const t = (y - water) / (shore - water);
      const sky = mix(0xee8ead,0x57357e,clamp(t));
      let drift = 0;
      for (let x = 0; x < w; x++) {
        if (rand() < .27) drift = pick(-3,3);
        const px = Math.max(0, Math.min(w - 1, x + drift));
        const py = Math.max(0,water - Math.round((y - water) * 1.42) + pick(-1,1));
        const hue = scene[py * w + px];
        const mist = clamp(1.35 - Math.abs(x / w - .5) * 4);
        dot(x,y,mix(mix(hue,0x281e5c,.42),sky,.12 + mist * .52));
      }
      for (let i = 0; i < w / 19; i++) {
        const x = pick(0,w-1);
        const lit = Math.abs(x / w - .5) < .09 + t * .1;
        const tone = lit ? 0xffc6ac : rand() < .5 ? 0x916bbb : 0x362364;
        bar(x,y,pick(1, Math.ceil(3 + t * 9)),mix(scene[y * w + x],tone,rand() * .64));
      }
    }

    // Two overlapping stands of pines frame the view, leaving the party clear.
    for (let side = 0; side < 2; side++) {
      for (let layer = 0; layer < 2; layer++) {
        const reach = w * (layer ? .235 : .32);
        const ink = layer ? 0x0c102b : 0x171746;
        for (let j = 0; j < reach; j++) {
          const x = side ? w - j - 1 : j, t = j / reach;
          const base = Math.floor(h * (.595 + .19 * t + .045 * layer) + Math.sin(j * .1) * 1.5);
          box(x,base,1,shore - base + 9,ink);
          const boundary = Math.abs(x - castleX) < 27 * unit;
          let tall = Math.round((.09 * (1 - t) + .011) * h * (.23 + rand()));
          if (boundary && side === 0) tall = Math.min(tall, Math.max(1, base - baseY));
          if (j % Math.max(2, Math.round(4 * unit)) === 0) fir(x,base+2,tall,ink,layer ? 0x222152 : 0x37316d);
        }
      }
    }
    for (const [x, tall] of [[.002,.40],[.046,.28],[.082,.19],[.922,.23],[.967,.35],[.999,.45]]) {
      fir(Math.round(x * w), shore + 3, Math.round(h * tall * (portrait ? .68 : 1)), 0x070b21,0x20204e);
    }

    // A mossy ledge. Keep its middle flat behind the separately placed party.
    for (let x = 0; x < w; x++) {
      const side = clamp((Math.abs(x / w - .5) - .27) * 5);
      const knoll = Math.max(0, 1 - ((x - w * .5) / (h * .158)) ** 2);
      const top = shore - Math.round(knoll * h * .073 + side * (h * .025 + Math.sin(x * .11) * 3));
      const grass = Math.round(h * .098 + Math.sin(x * .048) * 2 + rand() * 2);
      for (let y = top; y < h; y++) {
        const dy = y - top;
        const high = dy < grass;
        const shade = high ? mix(0x183944,0x0d142d,clamp(dy / grass)) :
          mix(0x10142c, 0x06091a, clamp((dy - grass) / (h * .082)));
        dot(x,y,mix(shade,0x08091e,.35 * side));
      }
      if (rand() < .73) box(x,top - pick(0,3),1,4,rand() < .5 ? 0x23505b : 0x173241);
      if (rand() < .6) bar(x,top + pick(0,5),pick(1,6),0x28606a);
      if (rand() < .35) bar(x,top + pick(6,grass),pick(1,7),0x1a3444);
    }
    // Broken blue slate and pools of shadow in the lower bank.
    for (let i = 0; i < w / 6; i++) {
      const x = pick(0,w-1), y = pick(Math.round(h * .908), h - 1);
      const span = pick(3,12), tall = pick(2,6);
      const light = mix(0x202c45,0x0c1026,clamp((y / h - .905) * 11));
      for (let j = 0; j < tall; j++) {
        const half = Math.floor(span * (.62 + .38 * j / tall));
        bar(x-half,y+j,half*2,j === 0 ? light : 0x0b1026);
        bar(x-half,y+j,Math.floor(half * .68),mix(light,0x0a0d24,.5));
      }
    }
    const flowers = [0xbba9ff,0xffb7c9,0x7de7d2,0x8aaaff];
    for (let i = 0; i < w * .64; i++) {
      const x = pick(0,w-1), y = pick(shore + 2, h - 1);
      if (Math.abs(x / w - .5) < .285 && y < h * .88) continue;
      const tall = pick(2,6), shade = y > h * .916 ? 0x15213a : 0x266067;
      for (let j = 0; j < tall; j++) {
        dot(x,y - j,shade);
        if (j < tall - 2) dot(x + Math.floor(j * .68) + 1,y - j,shade);
        if (j < tall - 1) dot(x - Math.floor(j * .62),y - j,shade);
      }
      if (rand() < .21 && y < h * .945) {
        const color = flowers[pick(0,3)];
        bar(x - 1,y - tall,3,color);
        dot(x,y - tall - 1,color); dot(x,y - tall,0xffe4a6);
      }
    }
    for (let i = 0; i < w / 11; i++) {
      const x = Math.round((i % 2 ? .785 : 0) * w + rand() * .215 * w);
      const y = pick(Math.round(h * .66),Math.round(h * .86));
      glow(x,y,5,5,0x7afac2,.18);
      dot(x,y,rand() < .38 ? 0xbaf7ca : 0x60bdaf);
    }

    const image = ctx.createImageData(w,h);
    for (let n = 0; n < scene.length; n++) {
      const rgb = scene[n];
      image.data[n * 4] = rgb >> 16;
      image.data[n * 4 + 1] = (rgb >> 8) & 255;
      image.data[n * 4 + 2] = rgb & 255;
      image.data[n * 4 + 3] = 255;
    }
    ctx.putImageData(image,0,0);
    painted = true;
  }

  paint();
  let frame;
  window.addEventListener('resize', () => {
    cancelAnimationFrame(frame);
    frame = requestAnimationFrame(paint);
  }, {passive:true});
})();
