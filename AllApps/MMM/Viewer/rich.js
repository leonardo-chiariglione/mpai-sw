// RICH LOOK for the MMM viewer (2026-12-09, a demonstration; no file is downloaded: every texture is drawn here).
// enrich(THREE, scene, renderer, options) upgrades what is in the scene by the NAME of each glTF material (floor, wall, brick, carpet, asphalt, sidewalk, facade1..4, glass, wood
// furniture...): a drawn texture with a bump, a UV for every face (the models have none: boxes are projected by the face they face), a rough or a polished surface, interior
// lamps, a sky, soft shadows. It returns { restore() } that puts the scene back as it was, so the two looks can be compared in the same place.
// The viewer (index.html) can call the same function; nothing in the models changes.

const rnd = (seed) => { let s = seed >>> 0; return () => (s = (s * 1664525 + 1013904223) >>> 0) / 4294967296; };

function canvas(n) { const c = document.createElement('canvas'); c.width = c.height = n; return c; }

// ---- the drawn textures: each returns { map, bump } as canvases of a tile of a known size in metres
// soft blobs that tile: each is drawn again on the opposite edge when it crosses one, so that the texture has no seam
function blobs(g, n, r, count, alpha, minR, spanR, both) {
  for (let i = 0; i < count; i++) {
    const cx = r() * n, cy = r() * n, rad = minR + r() * spanR, a = both ? (r() < 0.5 ? '0,0,0' : '255,255,255') : '0,0,0';
    for (const dx of [-n, 0, n]) for (const dy of [-n, 0, n]) {
      const x = cx + dx, y = cy + dy; if (x < -rad || x > n + rad || y < -rad || y > n + rad) continue;
      const gr = g.createRadialGradient(x, y, 2, x, y, rad); gr.addColorStop(0, `rgba(${a},${alpha})`); gr.addColorStop(1, `rgba(${a},0)`); g.fillStyle = gr; g.fillRect(x - rad, y - rad, 2 * rad, 2 * rad);
    }
  }
}
const draw = {
  parquet() {                                                   // 1 m tile: boards 0.1 m wide, cut at random, with grain
    const n = 1024, c = canvas(n), g = c.getContext('2d'), r = rnd(7), b = canvas(n), h = b.getContext('2d');
    h.fillStyle = '#888'; h.fillRect(0, 0, n, n);
    const w = n / 10;
    for (let row = 0; row < 10; row++) {
      let x = -r() * n * 0.5;
      while (x < n) {
        const len = n * (0.45 + r() * 0.55), t = 0.78 + r() * 0.3;
        g.fillStyle = `rgb(${190 * t | 0},${128 * t | 0},${72 * t | 0})`; g.fillRect(x, row * w, len, w);
        for (let k = 0; k < 40; k++) { g.strokeStyle = `rgba(80,45,20,${0.05 + r() * 0.12})`; g.lineWidth = 1 + r() * 1.5; const y = row * w + r() * w; g.beginPath(); g.moveTo(x, y); g.bezierCurveTo(x + len * 0.3, y + (r() - 0.5) * 6, x + len * 0.7, y + (r() - 0.5) * 6, x + len, y); g.stroke(); }
        g.strokeStyle = 'rgba(30,15,5,.85)'; g.lineWidth = 2; g.strokeRect(x, row * w, len, w);
        h.strokeStyle = '#222'; h.lineWidth = 3; h.strokeRect(x, row * w, len, w);
        x += len;
      }
    }
    return { map: c, bump: b, size: 1.0 };
  },
  plaster(base = 235) {                                         // 2 m tile: a painted wall, never perfectly even
    const n = 512, c = canvas(n), g = c.getContext('2d'), r = rnd(11), b = canvas(n), h = b.getContext('2d');
    g.fillStyle = `rgb(${base},${base},${base})`; g.fillRect(0, 0, n, n); h.fillStyle = '#808080'; h.fillRect(0, 0, n, n);
    for (let i = 0; i < 9000; i++) { const v = 255 * r(); g.fillStyle = `rgba(${v},${v},${v},0.045)`; const s = 1 + r() * 4; g.fillRect(r() * n, r() * n, s, s); h.fillStyle = `rgba(${v},${v},${v},0.25)`; h.fillRect(r() * n, r() * n, s, s); }
    blobs(g, n, r, 14, 0.016, 120, 120, false);
    return { map: c, bump: b, size: 2.0 };
  },
  brick() {                                                     // 0.9 x 0.9 m tile: 12 courses of 0.075 m, bricks of 0.225 m
    const n = 1024, c = canvas(n), g = c.getContext('2d'), r = rnd(3), b = canvas(n), h = b.getContext('2d');
    g.fillStyle = '#b9b3a6'; g.fillRect(0, 0, n, n); h.fillStyle = '#101010'; h.fillRect(0, 0, n, n);
    const rows = 12, bh = n / rows, bw = n / 4;
    for (let row = 0; row < rows; row++) for (let k = -1; k < 4; k++) {
      const x = k * bw + (row % 2 ? bw / 2 : 0), t = 0.75 + r() * 0.4, m = 4;
      g.fillStyle = `rgb(${175 * t | 0},${85 * t | 0},${62 * t | 0})`; g.fillRect(x + m, row * bh + m, bw - 2 * m, bh - 2 * m);
      for (let i = 0; i < 70; i++) { g.fillStyle = `rgba(${r() < 0.5 ? '255,220,200' : '40,15,10'},${0.04 + r() * 0.08})`; g.fillRect(x + m + r() * (bw - 2 * m), row * bh + m + r() * (bh - 2 * m), 2 + r() * 6, 2 + r() * 4); }
      h.fillStyle = '#c8c8c8'; h.fillRect(x + m, row * bh + m, bw - 2 * m, bh - 2 * m);
    }
    return { map: c, bump: b, size: 0.9 };
  },
  carpet() {                                                    // 0.5 m tile: fibres
    const n = 512, c = canvas(n), g = c.getContext('2d'), r = rnd(5), b = canvas(n), h = b.getContext('2d');
    g.fillStyle = '#c4c4c4'; g.fillRect(0, 0, n, n); h.fillStyle = '#808080'; h.fillRect(0, 0, n, n);
    blobs(g, n, r, 40, 0.10, 40, 70, true);
    for (let i = 0; i < 60000; i++) { const v = 70 + 185 * r(); g.fillStyle = `rgba(${v},${v},${v},0.55)`; const x = r() * n, y = r() * n; g.fillRect(x, y, 1.5, 3); h.fillStyle = `rgba(${255 * r()},${255 * r()},${255 * r()},0.6)`; h.fillRect(x, y, 2, 2); }
    return { map: c, bump: b, size: 0.5 };
  },
  asphalt() {                                                   // 3 m tile: tarmac with stones and patches
    const n = 1024, c = canvas(n), g = c.getContext('2d'), r = rnd(13), b = canvas(n), h = b.getContext('2d');
    g.fillStyle = '#9a9a9a'; g.fillRect(0, 0, n, n); h.fillStyle = '#707070'; h.fillRect(0, 0, n, n);
    for (let i = 0; i < 30000; i++) { const v = 90 + 160 * r(); g.fillStyle = `rgba(${v},${v},${v},0.55)`; const s = 1 + r() * 2.6, x = r() * n, y = r() * n; g.fillRect(x, y, s, s); h.fillStyle = `rgba(${v},${v},${v},0.6)`; h.fillRect(x, y, s, s); }
    for (let i = 0; i < 6; i++) { blobs(g, n, r, 6, 0.05, 90, 140, false); }
    return { map: c, bump: b, size: 3.0 };
  },
  grass() {                                                     // 4 m tile: lawn, blades and patches
    const n = 1024, c = canvas(n), g = c.getContext('2d'), r = rnd(29), b = canvas(n), h = b.getContext('2d');
    g.fillStyle = '#5f7f3c'; g.fillRect(0, 0, n, n); h.fillStyle = '#808080'; h.fillRect(0, 0, n, n);
    blobs(g, n, r, 30, 0.12, 60, 120, true);
    for (let i = 0; i < 70000; i++) { const x = r() * n, y = r() * n, t = r(); g.strokeStyle = `rgba(${40 + 70 * t | 0},${80 + 110 * t | 0},${20 + 30 * t | 0},0.55)`; g.lineWidth = 1; g.beginPath(); g.moveTo(x, y); g.lineTo(x + (r() - 0.5) * 5, y - 4 - r() * 7); g.stroke(); h.fillStyle = `rgba(${255 * r()},${255 * r()},${255 * r()},0.5)`; h.fillRect(x, y, 2, 2); }
    return { map: c, bump: b, size: 4.0 };
  },
  paving() {                                                    // 1.2 m tile: slabs of 0.6 m with joints
    const n = 1024, c = canvas(n), g = c.getContext('2d'), r = rnd(17), b = canvas(n), h = b.getContext('2d');
    h.fillStyle = '#e0e0e0'; h.fillRect(0, 0, n, n);
    for (let i = 0; i < 2; i++) for (let j = 0; j < 2; j++) {
      const t = 0.88 + r() * 0.16; g.fillStyle = `rgb(${205 * t | 0},${202 * t | 0},${194 * t | 0})`; g.fillRect(i * n / 2, j * n / 2, n / 2, n / 2);
      for (let k = 0; k < 900; k++) { g.fillStyle = `rgba(${r() < 0.5 ? '255,255,255' : '60,60,60'},0.06)`; g.fillRect(i * n / 2 + r() * n / 2, j * n / 2 + r() * n / 2, 2 + r() * 4, 2 + r() * 4); }
    }
    g.strokeStyle = '#6d6a64'; g.lineWidth = 7; h.strokeStyle = '#000'; h.lineWidth = 8;
    for (const k of [0, n / 2, n]) { for (const q of [g, h]) { q.beginPath(); q.moveTo(k, 0); q.lineTo(k, n); q.stroke(); q.beginPath(); q.moveTo(0, k); q.lineTo(n, k); q.stroke(); } }
    return { map: c, bump: b, size: 1.2 };
  },
  facade(seed, tone) {                                          // 3.2 m wide x 3.2 m tall tile: a floor of a building, windows with a sky in them
    const n = 1024, c = canvas(n), g = c.getContext('2d'), r = rnd(seed), b = canvas(n), h = b.getContext('2d');
    g.fillStyle = tone; g.fillRect(0, 0, n, n); h.fillStyle = '#909090'; h.fillRect(0, 0, n, n);
    for (let i = 0; i < 14000; i++) { const v = 255 * r(); g.fillStyle = `rgba(${v},${v},${v},0.035)`; g.fillRect(r() * n, r() * n, 2 + r() * 4, 2 + r() * 4); }
    const ww = n * 0.34, wh = n * 0.46, y = n * 0.2;
    for (const x of [n * 0.11, n * 0.55]) {
      const gr = g.createLinearGradient(0, y, 0, y + wh); gr.addColorStop(0, '#8fb4d6'); gr.addColorStop(0.55, '#4a6785'); gr.addColorStop(1, '#27384a');
      g.fillStyle = '#d8d8d4'; g.fillRect(x - 14, y - 14, ww + 28, wh + 28);
      g.fillStyle = gr; g.fillRect(x, y, ww, wh);
      g.fillStyle = 'rgba(255,255,255,0.18)'; g.beginPath(); g.moveTo(x, y + wh); g.lineTo(x + ww * 0.5, y); g.lineTo(x + ww * 0.75, y); g.lineTo(x + ww * 0.25, y + wh); g.fill();
      g.strokeStyle = '#e8e8e4'; g.lineWidth = 9; g.beginPath(); g.moveTo(x + ww / 2, y); g.lineTo(x + ww / 2, y + wh); g.moveTo(x, y + wh * 0.42); g.lineTo(x + ww, y + wh * 0.42); g.stroke();
      g.fillStyle = 'rgba(0,0,0,0.25)'; g.fillRect(x - 14, y + wh + 14, ww + 28, 10);
      h.fillStyle = '#404040'; h.fillRect(x, y, ww, wh); h.fillStyle = '#d0d0d0'; h.fillRect(x - 14, y - 14, ww + 28, 14);
    }
    g.fillStyle = 'rgba(0,0,0,0.12)'; g.fillRect(0, n - 10, n, 10);
    return { map: c, bump: b, size: 3.2 };
  },
  wood(dark = 0.7) {                                            // 0.6 m tile: a grain along x
    const n = 512, c = canvas(n), g = c.getContext('2d'), r = rnd(23), b = canvas(n), h = b.getContext('2d');
    g.fillStyle = `rgb(${150 * dark | 0},${96 * dark | 0},${55 * dark | 0})`; g.fillRect(0, 0, n, n); h.fillStyle = '#808080'; h.fillRect(0, 0, n, n);
    for (let i = 0; i < 160; i++) { const y = r() * n; g.strokeStyle = `rgba(40,20,8,${0.06 + r() * 0.16})`; g.lineWidth = 0.6 + r() * 2.2; g.beginPath(); g.moveTo(0, y); g.bezierCurveTo(n * 0.3, y + (r() - 0.5) * 18, n * 0.7, y + (r() - 0.5) * 18, n, y + (r() - 0.5) * 8); g.stroke(); h.strokeStyle = `rgba(0,0,0,0.3)`; h.lineWidth = 1; h.stroke(); }
    return { map: c, bump: b, size: 0.6 };
  },
  sky() {                                                       // a vertical gradient for the background
    const c = canvas(512), g = c.getContext('2d'), gr = g.createLinearGradient(0, 0, 0, 512);
    gr.addColorStop(0, '#2d6cb4'); gr.addColorStop(0.45, '#7fb2e0'); gr.addColorStop(0.5, '#cfe3f2'); gr.addColorStop(0.58, '#e9efe9'); gr.addColorStop(1, '#a8ada2');
    g.fillStyle = gr; g.fillRect(0, 0, 512, 512); return c;
  }
};

// a UV for each face by the way it faces (the models carry none), in metres divided by the tile size
function boxUV(geom, size) {
  const p = geom.attributes.position, nrm = geom.attributes.normal, uv = new Float32Array(p.count * 2);
  for (let i = 0; i < p.count; i++) {
    const nx = Math.abs(nrm.getX(i)), ny = Math.abs(nrm.getY(i)), nz = Math.abs(nrm.getZ(i)), x = p.getX(i), y = p.getY(i), z = p.getZ(i);
    let u, v;
    if (ny >= nx && ny >= nz) { u = x; v = z; } else if (nx >= nz) { u = z; v = y; } else { u = x; v = y; }
    uv[2 * i] = u / size; uv[2 * i + 1] = v / size;
  }
  geom.setAttribute('uv', new THREE_.BufferAttribute(uv, 2));
}
let THREE_;

// the cars (taxi.glb, vehicle.glb): clear-coat paint, dark reflective glass, rubber, chrome, lamps that glow (the tail lamps glow stronger when the car brakes)
const CAR = {
  yellow:   m => new THREE_.MeshPhysicalMaterial({ color: 0xffc400, metalness: 0.35, roughness: 0.28, clearcoat: 1, clearcoatRoughness: 0.05, envMapIntensity: 1.6 }),
  carbody:  m => new THREE_.MeshPhysicalMaterial({ color: m.color.clone(), metalness: 0.55, roughness: 0.32, clearcoat: 1, clearcoatRoughness: 0.05, envMapIntensity: 1.6 }),
  cabin:    m => new THREE_.MeshPhysicalMaterial({ color: 0x2a3d52, metalness: 0.35, roughness: 0.03, clearcoat: 1, clearcoatRoughness: 0, envMapIntensity: 3.2 }),
  cavglass: m => new THREE_.MeshPhysicalMaterial({ color: 0xa6bccc, metalness: 0, roughness: 0.04, transparent: true, opacity: 0.22, envMapIntensity: 2.4, side: THREE_.DoubleSide, depthWrite: false }),      // the clear panes of a CAV (2026-12-18)
  tyre:     m => new THREE_.MeshStandardMaterial({ color: 0x151515, metalness: 0, roughness: 0.92 }),
  hub:      m => new THREE_.MeshStandardMaterial({ color: 0xd4d6d8, metalness: 1, roughness: 0.22, envMapIntensity: 1.8 }),
  grille:   m => new THREE_.MeshStandardMaterial({ color: 0x1a1a1c, metalness: 0.8, roughness: 0.35 }),
  headlight:m => new THREE_.MeshStandardMaterial({ color: 0xffffff, emissive: 0xfff3d0, emissiveIntensity: 1.6, roughness: 0.1 }),
  taillight:m => new THREE_.MeshStandardMaterial({ color: 0x7a0a0a, emissive: 0xff1a10, emissiveIntensity: 0.5, roughness: 0.2 }),
  taxisign: m => new THREE_.MeshStandardMaterial({ color: 0xfff6d8, emissive: 0xffe9a0, emissiveIntensity: 0.9, roughness: 0.4 })
};
export function enrich(THREE, scene, renderer, options = {}) {
  THREE_ = THREE;
  const originals = [], made = [], textures = new Map();
  const tex = (key, make, srgb) => {
    if (textures.has(key)) return textures.get(key);
    const d = make(), mapT = new THREE.CanvasTexture(d.map), bumpT = new THREE.CanvasTexture(d.bump);
    for (const t of [mapT, bumpT]) { t.wrapS = t.wrapT = THREE.RepeatWrapping; t.anisotropy = Math.min(8, renderer.capabilities.getMaxAnisotropy()); }
    mapT.colorSpace = THREE.SRGBColorSpace;
    const e = { map: mapT, bump: bumpT, size: d.size }; textures.set(key, e); return e;
  };
  // what each material name becomes: texture, how rough, how much bump
  const recipes = {
    floor:    { t: ['parquet', draw.parquet], rough: 0.42, bump: 0.8, tint: false },
    carpet:   { t: ['carpet', draw.carpet], rough: 1.0, bump: 1.4 },
    wall:     { t: ['plaster', () => draw.plaster(236)], rough: 0.92, bump: 0.5 },
    ceiling:  { t: ['plasterc', () => draw.plaster(248)], rough: 0.95, bump: 0.3 },
    brick:    { t: ['brick', draw.brick], rough: 0.9, bump: 2.4, tint: false },
    asphalt:  { t: ['asphalt', draw.asphalt], rough: 0.88, bump: 1.2, tint: false },
    sidewalk: { t: ['paving', draw.paving], rough: 0.82, bump: 1.6, tint: false },
    facade1:  { t: ['f1', () => draw.facade(1, '#d9cdb4')], rough: 0.85, bump: 1.0, tint: false },
    facade2:  { t: ['f2', () => draw.facade(2, '#a9b6c4')], rough: 0.85, bump: 1.0, tint: false },
    facade3:  { t: ['f3', () => draw.facade(3, '#b98d72')], rough: 0.85, bump: 1.0, tint: false },
    facade4:  { t: ['f4', () => draw.facade(4, '#dcdad0')], rough: 0.85, bump: 1.0, tint: false },
    table:    { t: ['wood', () => draw.wood(0.7)], rough: 0.38, bump: 0.5, tint: false },
    desk:     { t: ['wood2', () => draw.wood(1.0)], rough: 0.38, bump: 0.5, tint: false },
    shelf:    { t: ['wood3', () => draw.wood(0.6)], rough: 0.5, bump: 0.5, tint: false },
    chair:    { t: ['carpet', draw.carpet], rough: 0.85, bump: 0.8 },
    roof:     { rough: 0.9 },
    plaza:    { t: ['paving', draw.paving], rough: 0.82, bump: 1.6, tint: false },
    grass:    { t: ['grass', draw.grass], rough: 1.0, bump: 2, tint: false },
    barrier:  { rough: 0.6 }
  };
  // the ground of an outdoor scene (a mesh named "ground"): a lawn
  const ground = scene.getObjectByName('ground');
  if (ground && options.lawn) {
    const e = tex('grass', draw.grass), m = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 1, map: e.map.clone(), bumpMap: e.bump.clone(), bumpScale: 2 });
    for (const t of [m.map, m.bumpMap]) { t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(225, 225); t.needsUpdate = true; t.anisotropy = 8; }
    m.map.colorSpace = THREE.SRGBColorSpace; originals.push([ground, ground.material]); ground.material = m; made.push(m);
  }
  const swapped = new Map();     // original material -> rich material
  scene.traverse(o => {
    if (!o.isMesh || !o.material || o.userData.__rich) return;
    const m = o.material; if (Array.isArray(m)) return;
    const key = (m.name || '').toLowerCase(), rc = recipes[key];
    let nm = swapped.get(m);
    if (!nm) {
      if (key === 'glass') {
        nm = new THREE.MeshPhysicalMaterial({ color: 0xcfe6f5, roughness: 0.04, metalness: 0, transparent: true, opacity: 0.22, envMapIntensity: 2.2, side: THREE.DoubleSide, depthWrite: false });
      } else if (rc) {
        nm = new THREE.MeshStandardMaterial({ color: m.color.clone(), roughness: rc.rough, metalness: key === 'counter' ? 0.2 : 0, side: m.side });
        if (rc.t) {
          const e = tex(rc.t[0], rc.t[1]);
          nm.map = e.map; nm.bumpMap = e.bump; nm.bumpScale = rc.bump;
          if (rc.tint === false) nm.color.set(0xffffff);
          nm.userData.tile = e.size;
        }
      } else if (CAR[key]) {
        nm = CAR[key](m); nm.userData.car = key;
      } else if (key === 'counter' || key === 'trim' || key === 'screen') {
        nm = m.clone(); nm.roughness = key === 'screen' ? 0.1 : 0.35; nm.metalness = key === 'trim' ? 0.5 : 0.2; if (key === 'screen') { nm.emissive = new THREE.Color(0x10243a); nm.emissiveIntensity = 0.8; }
      }
      swapped.set(m, nm || null);
      if (nm) made.push(nm);
    }
    if (nm) {
      if (nm.userData.tile && o.geometry.attributes.normal) {
        o.userData.__geom = o.geometry; o.geometry = o.geometry.clone(); boxUV(o.geometry, nm.userData.tile);
      }
      originals.push([o, m]); o.material = nm; o.userData.__rich = true; o.castShadow = o.castShadow || key !== 'glass'; o.receiveShadow = true;
    }
  });

  // light, sky, shadows
  const added = [], prev = { bg: scene.background, fog: scene.fog, env: scene.environmentIntensity, shadow: renderer.shadowMap.type, exposure: renderer.toneMappingExposure };
  const skyT = new THREE.CanvasTexture(draw.sky()); skyT.colorSpace = THREE.SRGBColorSpace;
  scene.background = skyT; scene.environmentIntensity = options.indoor ? 0.45 : 0.6;
  if (options.fog) scene.fog = new THREE.Fog(0xd5e3ee, options.fog[0], options.fog[1]);
  renderer.shadowMap.type = THREE.PCFSoftShadowMap; renderer.toneMappingExposure = options.exposure ?? 1.0;
  scene.traverse(o => { if (o.isDirectionalLight) { o.userData.was = [o.intensity, o.color.getHex(), o.shadow.bias, o.shadow.normalBias, o.shadow.mapSize.x]; o.intensity = options.sun ?? 2.6; o.color.set(0xfff0d8); o.shadow.bias = -0.0004; o.shadow.normalBias = 0.04; o.shadow.mapSize.set(4096, 4096); o.shadow.radius = 4; o.shadow.map?.dispose(); o.shadow.map = null; }
    if (o.isHemisphereLight) { o.userData.was = [o.intensity, o.color.getHex(), o.groundColor.getHex()]; o.intensity = options.indoor ? 0.6 : 0.7; o.color.set(0xcfe2f5); o.groundColor.set(0x8a7f70); } });
  (options.lamps ?? []).forEach(([x, y, z, power, color], i) => {
    const l = new THREE.PointLight(color ?? 0xffe2b8, power ?? 18, 12, 1.3); l.position.set(x, y, z);
    if (i === (options.shadowLamp ?? 0)) { l.castShadow = true; l.shadow.mapSize.set(2048, 2048); l.shadow.bias = -0.0035; l.shadow.normalBias = 0.12; l.shadow.radius = 4; l.shadow.camera.near = 0.3; }
    scene.add(l); added.push(l);
    const fix = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.2, 0.03, 24), new THREE.MeshBasicMaterial({ color: 0xfff1d8 })); fix.position.set(x, y + (options.fixtureRise ?? 0.3), z); scene.add(fix); added.push(fix);
  });

  return {
    brake(on) { for (const m of made) if (m.userData.car === 'taillight') { m.emissiveIntensity = on ? 3.2 : 0.5; m.color.setHex(on ? 0xff2a20 : 0x7a0a0a); } },
    restore() {
      for (const [o, m] of originals) { o.material = m; if (o.userData.__geom) { o.geometry.dispose(); o.geometry = o.userData.__geom; delete o.userData.__geom; } delete o.userData.__rich; }
      for (const a of added) { scene.remove(a); a.dispose?.(); }
      scene.traverse(o => { if (o.isDirectionalLight && o.userData.was) { const w = o.userData.was; o.intensity = w[0]; o.color.setHex(w[1]); o.shadow.bias = w[2]; o.shadow.normalBias = w[3]; o.shadow.mapSize.set(w[4], w[4]); o.shadow.map?.dispose(); o.shadow.map = null; }
        if (o.isHemisphereLight && o.userData.was) { const w = o.userData.was; o.intensity = w[0]; o.color.setHex(w[1]); o.groundColor.setHex(w[2]); } });
      scene.background = prev.bg; scene.fog = prev.fog; scene.environmentIntensity = prev.env ?? 1; renderer.shadowMap.type = prev.shadow; renderer.toneMappingExposure = prev.exposure;
      for (const m of made) m.dispose();
    }
  };
}
