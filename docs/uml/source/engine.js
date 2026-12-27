/* Small UML drawing engine: text specs in, SVG out. Runs in the browser page that build.mjs prints to PDF. */
const FONT = '"Segoe UI","Noto Sans",Arial,sans-serif';
const INK = '#1c2530', LINE = '#3b4856', SOFT = '#6b7785', RULE = '#c9d0d8';
const TINT = { blue: '#e8f0fb', violet: '#efebfa', amber: '#fdf2dc', green: '#e6f4ea', rose: '#fbe9ea', grey: '#f1f3f5', white: '#ffffff', teal: '#e2f3f4' };
const EDGE = { blue: '#2f5f9e', violet: '#6a54a8', amber: '#a87516', green: '#2f7d4c', rose: '#ad4350', grey: '#5d6875', teal: '#23757c', white: LINE };
const problems = [];
let current = '';
const warn = m => problems.push(`${current}: ${m}`);

/* ---------- text ---------- */
const ctx = document.createElement('canvas').getContext('2d');
const tw = (s, z = 11, w = 400, it = false) => { ctx.font = `${it ? 'italic ' : ''}${w} ${z}px ${FONT}`; return ctx.measureText(s).width; };
const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
function wrapRaw(s, max, z, w) {
  const out = [];
  for (const para of String(s).split('\n')) {
    let line = '';
    for (const word of para.split(' ')) { const t = line ? line + ' ' + word : word; if (line && tw(t, z, w) > max) { out.push(line); line = word; } else line = t; }
    out.push(line);
  }
  return out;
}
/** Wraps to max, then narrows so the lines come out even. */
function wrap(s, max, z = 11, w = 400) {
  const lines = wrapRaw(s, max, z, w); if (lines.length < 2) return lines;
  let lo = max * .45, hi = max;
  for (let i = 0; i < 8; i++) { const mid = (lo + hi) / 2; if (wrapRaw(s, mid, z, w).length <= lines.length) hi = mid; else lo = mid; }
  return wrapRaw(s, hi, z, w);
}
const wide = (lines, z, w) => Math.max(0, ...lines.map(l => tw(l, z, w)));
function T(x, y, s, o = {}) {
  const { z = 11, w = 400, a = 'middle', c = INK, it, u, halo } = o;
  const h = halo ? ` stroke="${halo === true ? '#fff' : halo}" stroke-width="3.5" stroke-linejoin="round" paint-order="stroke"` : '';
  return `<text x="${x.toFixed(1)}" y="${y.toFixed(1)}" font-size="${z}" font-weight="${w}" text-anchor="${a}" fill="${c}"${it ? ' font-style="italic"' : ''}${u ? ' text-decoration="underline"' : ''}${h}>${esc(s)}</text>`;
}
/** Lines centred on (x,y). */
function TC(x, y, lines, o = {}) { const lh = o.lh || (o.z || 11) * 1.24, z = o.z || 11; return lines.map((l, i) => T(x, y + (i - (lines.length - 1) / 2) * lh + z * .35, l, o)).join(''); }
const rect = (x, y, w, h, o = {}) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${o.r || 0}" fill="${o.f || '#fff'}" stroke="${o.s === undefined ? LINE : o.s}" stroke-width="${o.sw || 1.1}"${o.d ? ` stroke-dasharray="${o.d}"` : ''}/>`;
const line = (x1, y1, x2, y2, o = {}) => `<line x1="${x1}" y1="${y1}" x2="${x2}" y2="${y2}" stroke="${o.s || LINE}" stroke-width="${o.sw || 1.1}"${o.d ? ` stroke-dasharray="${o.d}"` : ''}/>`;
const poly = (pts, o = {}) => `<polygon points="${pts.map(p => p.map(n => n.toFixed(1)).join(',')).join(' ')}" fill="${o.f || '#fff'}" stroke="${o.s || LINE}" stroke-width="${o.sw || 1.1}" stroke-linejoin="round"/>`;

/* ---------- arrow heads: tip at (x,y), pointing along (dx,dy) ---------- */
function head(x, y, dx, dy, kind, c = LINE) {
  const n = Math.hypot(dx, dy) || 1; dx /= n; dy /= n; const px = -dy, py = dx;
  const at = (b, s) => [x - dx * b + px * s, y - dy * b + py * s];
  if (kind === 'open') return `<polyline points="${[at(9, 4.6), [x, y], at(9, -4.6)].map(p => p.map(v => v.toFixed(1)).join(',')).join(' ')}" fill="none" stroke="${c}" stroke-width="1.25" stroke-linejoin="round"/>`;
  if (kind === 'solid') return poly([[x, y], at(9.5, 4.2), at(9.5, -4.2)], { f: c, s: c });
  if (kind === 'tri') return poly([[x, y], at(12, 6.5), at(12, -6.5)], { f: '#fff', s: c });
  if (kind === 'triF') return poly([[x, y], at(12, 6.5), at(12, -6.5)], { f: c, s: c });
  if (kind === 'dia') return poly([[x, y], at(8, 4.5), at(16, 0), at(8, -4.5)], { f: '#fff', s: c });
  if (kind === 'diaF') return poly([[x, y], at(8, 4.5), at(16, 0), at(8, -4.5)], { f: c, s: c });
  return '';
}
function roundPath(p, r = 5) {
  let d = `M${p[0][0]} ${p[0][1]}`;
  for (let i = 1; i < p.length - 1; i++) {
    const [a, b, c] = [p[i - 1], p[i], p[i + 1]], l1 = Math.hypot(b[0] - a[0], b[1] - a[1]), l2 = Math.hypot(c[0] - b[0], c[1] - b[1]), q = Math.min(r, l1 / 2, l2 / 2);
    d += `L${b[0] - (b[0] - a[0]) / l1 * q} ${b[1] - (b[1] - a[1]) / l1 * q}Q${b[0]} ${b[1]} ${b[0] + (c[0] - b[0]) / l2 * q} ${b[1] + (c[1] - b[1]) / l2 * q}`;
  }
  const e = p[p.length - 1]; return d + `L${e[0]} ${e[1]}`;
}

/* ---------- UML frame around every diagram ---------- */
function frame(body, w, h, tag, name) {
  const label = `${tag} `, tl = tw(label, 11, 700) + tw(name, 11, 400) + 26, pad = 14, top = 34;
  const W = Math.max(w + pad * 2, tl + 60), H = h + top + pad, dx = (W - w) / 2;
  const s = rect(.6, .6, W - 1.2, H - 1.2, { s: '#8a95a1', f: '#fff' }) +
    `<path d="M.6 .6H${tl}V14L${tl - 9} 23H.6Z" fill="#f1f3f5" stroke="#8a95a1"/>` + T(9, 15.5, tag, { a: 'start', w: 700 }) + T(9 + tw(label, 11, 700) + 2, 15.5, name, { a: 'start' }) +
    `<g transform="translate(${dx.toFixed(1)} ${top})">${body}</g>`;
  return { w: W, h: H, svg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${W.toFixed(1)} ${H.toFixed(1)}" font-family='${FONT}'>${s}</svg>` };
}

/* ---------- actors ---------- */
function stick(x, y, c = LINE, s = 1) { // head top at y, total height 44*s
  const k = v => (v * s).toFixed(1);
  return `<g stroke="${c}" stroke-width="1.5" fill="none" stroke-linecap="round" transform="translate(${x} ${y})"><circle cx="0" cy="${k(7)}" r="${k(6.5)}" fill="#fff"/><path d="M0 ${k(13.5)}V${k(28)}M${k(-11)} ${k(18.5)}H${k(11)}M0 ${k(28)}L${k(-9)} ${k(43)}M0 ${k(28)}L${k(9)} ${k(43)}"/></g>`;
}

/* =====================================================================
   Orthogonal router (A* on a point grid) for every box-and-line diagram
   ===================================================================== */
const DX = [1, 0, -1, 0], DY = [0, 1, 0, -1], SIDE = { R: 0, B: 1, L: 2, T: 3 };
class Heap {
  constructor() { this.k = []; this.v = []; }
  push(k, v) { const { k: K, v: V } = this; let i = K.length; K.push(k); V.push(v); while (i) { const p = (i - 1) >> 1; if (K[p] <= k) break; K[i] = K[p]; V[i] = V[p]; i = p; } K[i] = k; V[i] = v; }
  pop() { const { k: K, v: V } = this, r = V[0], k = K.pop(), v = V.pop(), n = K.length; if (n) { let i = 0; for (; ;) { let c = 2 * i + 1; if (c >= n) break; if (c + 1 < n && K[c + 1] < K[c]) c++; if (K[c] >= k) break; K[i] = K[c]; V[i] = V[c]; i = c; } K[i] = k; V[i] = v; } return r; }
  get size() { return this.k.length; }
}
function route(nodes, edges, W, H, o = {}) {
  const g = o.g || 8, bend = o.bend || 9, nx = Math.ceil(W / g) + 1, ny = Math.ceil(H / g) + 1, N = nx * ny;
  const block = new Uint8Array(N), near = new Uint8Array(N), byId = {};
  const mark = (x, y, w, h, arr, m = 0) => { for (let j = Math.max(0, Math.ceil(y / g) - m); j <= Math.min(ny - 1, Math.floor((y + h) / g) + m); j++)for (let i = Math.max(0, Math.ceil(x / g) - m); i <= Math.min(nx - 1, Math.floor((x + w) / g) + m); i++)arr[j * nx + i] = 1; };
  for (const n of nodes) { byId[n.id] = n; mark(n.x, n.y, n.w, n.h, near, 1); }
  for (const n of nodes) mark(n.x, n.y, n.w, n.h, block);
  for (const b of o.hard || []) mark(b.x, b.y, b.w, b.h, block);
  const useH = new Map(), useV = new Map(), ports = new Map();
  const portsOf = (n, sides, any) => {
    const out = [], a = Math.round(n.x / g), b = Math.round((n.x + n.w) / g), c = Math.round(n.y / g), d = Math.round((n.y + n.h) / g), mx = (n.x + n.w / 2) / g, my = (n.y + n.h / 2) / g;
    const tips = n.ports === 'mid' && !any;
    for (const s of sides) {
      const D = SIDE[s];
      if (D === 0 || D === 2) { const i = D === 0 ? b : a; if (tips) out.push([Math.round(my) * nx + i, D, 0]); else for (let j = c + 1; j < d; j++)out.push([j * nx + i, D, Math.abs(j - my) * .45]); }
      else { const j = D === 1 ? d : c; if (tips) out.push([j * nx + Math.round(mx), D, 0]); else for (let i = a + 1; i < b; i++)out.push([j * nx + i, D, Math.abs(i - mx) * .3]); }
    }
    return out;
  };
  const occupy = (e, add) => {
    if (!e.cells) return; const f = (m, p) => { const l = m.get(p) || []; if (add) l.push(e); else l.splice(l.indexOf(e), 1); l.length ? m.set(p, l) : m.delete(p); };
    for (const [p, h, v] of e.cells) { if (h) f(useH, p); if (v) f(useV, p); }
    f(ports, e.cells[0][0]); f(ports, e.cells[e.cells.length - 1][0]);
  };
  const other = (m, p, e) => { const l = m.get(p); if (!l) return 0; return l.some(x => !(e.g && x.g === e.g)) ? 1 : -1; };
  const find = (e, lvl = 0) => { // lvl 1: any side, lvl 2: any point
    const A = byId[e.a], B = byId[e.b]; if (!A || !B) { warn(`edge ${e.a}>${e.b}: unknown node`); return null; }
    const goal = new Map(); for (const [p, D, c] of portsOf(B, lvl ? 'RBLT' : e.t || 'RBLT', lvl > 1)) if (other(ports, p, e) < 1 || B.share) goal.set(p * 4 + (D + 2) % 4, c);
    const cost = new Float32Array(N * 4).fill(Infinity), prev = new Int32Array(N * 4).fill(-1), q = new Heap();
    const bx = B.x / g, bw = (B.x + B.w) / g, by = B.y / g, bh = (B.y + B.h) / g;
    const est = p => { const x = p % nx, y = (p / nx) | 0; return Math.max(0, bx - x, x - bw) + Math.max(0, by - y, y - bh); };
    for (const [p, D, c] of portsOf(A, lvl ? 'RBLT' : e.s || 'RBLT', lvl > 1)) if (other(ports, p, e) < 1 || A.share) { const s = p * 4 + D; if (c < cost[s]) { cost[s] = c; q.push(c + est(p), s); } }
    while (q.size) {
      const s = q.pop(), p = s >> 2, d = s & 3, c0 = cost[s];
      if (goal.has(s) && prev[s] >= 0) { const path = []; for (let k = s; k >= 0; k = prev[k]) path.push(k); return path.reverse(); }
      const x = p % nx, y = (p / nx) | 0, start = prev[s] < 0;
      for (let k = 0; k < 4; k++) {
        if (k === (d + 2) % 4 || (start && k !== d)) continue;
        const i = x + DX[k], j = y + DY[k]; if (i < 1 || j < 1 || i >= nx - 1 || j >= ny - 1) continue;
        const r = j * nx + i, t = r * 4 + k; if (block[r] && !goal.has(t)) continue;
        let c = c0 + 1; if (k !== d) { c += bend; if (other(useH, p, e) > 0 || other(useV, p, e) > 0) c += 26; }
        const hor = k % 2 === 0, same = other(hor ? useH : useV, r, e), cross = other(hor ? useV : useH, r, e);
        if (same > 0) c += 45; else if (same < 0) c -= .4; if (cross > 0) c += o.cross || 7;
        if (near[r] && !goal.has(t)) c += 2.2;
        if (hor ? other(useH, r + nx, e) > 0 || other(useH, r - nx, e) > 0 : other(useV, r + 1, e) > 0 || other(useV, r - 1, e) > 0) c += 1.3;
        if (goal.has(t)) c += goal.get(t);
        if (c < cost[t] - 1e-4) { cost[t] = c; prev[t] = s; q.push(c + est(r), t); }
      }
    }
    return null;
  };
  const put = e => {
    const path = find(e) || find(e, 1) || find(e, 2); if (!path) { warn(`no route ${e.a}>${e.b}`); e.pts = null; e.cells = null; return; }
    e.cells = path.map((s, i) => { const d = s & 3, n = i + 1 < path.length ? path[i + 1] & 3 : d; return [s >> 2, d % 2 === 0 || n % 2 === 0, d % 2 === 1 || n % 2 === 1]; });
    const pts = path.map(s => [((s >> 2) % nx) * g, (((s >> 2) / nx) | 0) * g]);
    e.pts = pts.filter((p, i) => !i || i === pts.length - 1 || (pts[i - 1][0] - p[0]) * (pts[i + 1][1] - p[1]) !== (pts[i - 1][1] - p[1]) * (pts[i + 1][0] - p[0]));
    // Snap the ends to the true border of the shape.
    occupy(e, true);
  };
  const dist = e => { const A = byId[e.a], B = byId[e.b]; return A && B ? Math.abs(A.x + A.w / 2 - B.x - B.w / 2) + Math.abs(A.y + A.h / 2 - B.y - B.h / 2) : 0; };
  const loop = e => { // a line from a box back to itself: a loop around one corner (TR by default)
    const n = byId[e.a], c = (e.s || 'R') + (e.t || 'T'), R = !c.includes('L'), Bt = c.includes('B'), x = Math.round((R ? n.x + n.w : n.x) / g), y = Math.round((Bt ? n.y + n.h : n.y) / g), dx = R ? 1 : -1, dy = Bt ? 1 : -1, k = e.k || 3;
    const c1 = [[x - dx * k, y], [x - dx * k, y + dy * k], [x + dx * k, y + dy * k], [x + dx * k, y - dy * 2], [x, y - dy * 2]]; e.cells = []; e.pts = c1.map(p => [p[0] * g, p[1] * g]);
    for (let i = 1; i < c1.length; i++) { const [a, b] = [c1[i - 1], c1[i]], sx = Math.sign(b[0] - a[0]), sy = Math.sign(b[1] - a[1]); for (let u = a[0], v = a[1]; ; u += sx, v += sy) { if (u >= 0 && v >= 0 && u < nx && v < ny) e.cells.push([v * nx + u, !!sx, !!sy]); if (u === b[0] && v === b[1]) break; } } occupy(e, true);
  };
  edges.filter(e => e.a === e.b && byId[e.a]).forEach(loop); edges = edges.filter(e => e.a !== e.b);
  const order = [...edges].sort((p, q) => dist(p) - dist(q));
  order.forEach(put);
  for (let k = 0; k < (o.passes ?? 2); k++) for (const e of order) { occupy(e, false); put(e); }
}

/* ---------- label placement ---------- */
const hit = (a, b, m = 0) => a.x < b.x + b.w + m && b.x < a.x + a.w + m && a.y < b.y + b.h + m && b.y < a.y + a.h + m;
const segBox = (p, q) => ({ x: Math.min(p[0], q[0]) - .5, y: Math.min(p[1], q[1]) - .5, w: Math.abs(p[0] - q[0]) + 1, h: Math.abs(p[1] - q[1]) + 1 });
function placeLabels(edges, nodes, W, H, opt = {}) {
  const segs = []; for (const e of edges) if (e.pts) for (let i = 1; i < e.pts.length; i++) segs.push({ e, ...segBox(e.pts[i - 1], e.pts[i]) });
  const placed = [...(opt.taken || [])], out = [];
  const score = (b, e) => { let s = 0; if (b.x < 1 || b.y < 1 || b.x + b.w > W - 1 || b.y + b.h > H - 1) s += 500; for (const n of nodes) if (hit(b, n, 1)) s += 400; for (const p of placed) if (hit(b, p, 1.5)) s += 300; for (const g of segs) if (hit(b, g)) s += g.e === e ? 26 : 34; for (const g of opt.soft || []) if (hit(b, g)) s += 18; return s; };
  const take = (e, variants, z, cands, style = {}) => {
    let best = null, lines;
    variants.forEach((v, k) => { const w = wide(v, z, style.w) + 3, h = v.length * z * 1.2 + 1; for (const [cx, cy, c] of cands(w, h)) { const b = { x: cx - w / 2, y: cy - h / 2, w, h }, s = score(b, e) + c + k * 5; if (!best || s < best.s) { best = { ...b, s, cx, cy }; lines = v; } } });
    if (!best) return; if (best.s >= 300) warn(`label "${lines.join(' ')}" overlaps (${best.s.toFixed(0)})`);
    placed.push(best); out.push(TC(best.cx, best.cy, lines, { z, lh: z * 1.2, halo: true, c: style.c || INK, ...style }));
  };
  // multiplicities first: they must sit at the line end
  for (const e of edges) if (e.pts) for (const [txt, a, b, hd] of [[e.ma, e.pts[0], e.pts[1], e.ha], [e.mb, e.pts[e.pts.length - 1], e.pts[e.pts.length - 2], e.hb]]) if (txt) {
    const dx = Math.sign(b[0] - a[0]), dy = Math.sign(b[1] - a[1]), base = /dia/.test(hd || '') ? 17 : /tri|solid|open/.test(hd || '') ? 10 : 3;
    take(e, [[txt]], 9.5, (w, h) => { const c = []; for (const off of [base, base + 6, base + 14, base + 24]) for (const s of [-1, 1]) c.push(dx ? [a[0] + dx * (off + w / 2), a[1] + s * (h / 2 + 1), off * .4 + (s > 0 ? 1 : 0)] : [a[0] + s * (w / 2 + 3), a[1] + dy * (off + h / 2), off * .4 + (s < 0 ? 1 : 0)]); return c; }, { c: '#334', w: 600 });
  }
  for (const e of edges) if (e.pts && e.label) {
    const z = e.z || 10, m = e.lw || opt.lw || 150, sets = [m, m * .72, m * .5].map(v => wrap(e.label, v, z, e.lb)).filter((v, i, a) => !i || v.length !== a[i - 1].length);
    take(e, sets, z, (w, h) => {
      const c = [], total = e.pts.slice(1).reduce((s, p, i) => s + Math.abs(p[0] - e.pts[i][0]) + Math.abs(p[1] - e.pts[i][1]), 0); let run = 0;
      for (let i = 1; i < e.pts.length; i++) {
        const [p, q] = [e.pts[i - 1], e.pts[i]], len = Math.abs(p[0] - q[0]) + Math.abs(p[1] - q[1]), hor = p[1] === q[1];
        for (let t = .1; t <= .91; t += .1) {
          const x = p[0] + (q[0] - p[0]) * t, y = p[1] + (q[1] - p[1]) * t, mid = Math.abs((run + len * t) / total - (e.at ?? .5)) * 22;
          if (hor) { const over = Math.max(0, w - len) * .12; for (const [s, k] of [[-1, 0], [1, 1.5]]) c.push([x, y + s * (h / 2 + 2.5), mid + k + over]); }
          else for (const [s, k] of [[1, 0], [-1, 1]]) c.push([x + s * (w / 2 + 4), y, mid + k + 1.5 + Math.max(0, h - len) * .2]);
          c.push([x, y, mid + 14]);
        }
        run += len;
      }
      return c;
    }, { c: e.lc || INK, it: e.it, w: e.lb });
  }
  return out.join('');
}
function drawEdge(e, r = 5) {
  if (!e.pts) return ''; const p = e.pts.map(q => [...q]), n = p.length, c = e.c || LINE;
  const s = `<path d="${roundPath(p, r)}" fill="none" stroke="${c}" stroke-width="${e.sw || 1.15}"${e.dash ? ' stroke-dasharray="5 3.5"' : ''}/>`;
  return s + (e.hb ? head(p[n - 1][0], p[n - 1][1], p[n - 1][0] - p[n - 2][0], p[n - 1][1] - p[n - 2][1], e.hb, c) : '') + (e.ha ? head(p[0][0], p[0][1], p[0][0] - p[1][0], p[0][1] - p[1][1], e.ha, c) : '');
}

/* =====================================================================
   Node shapes
   ===================================================================== */
const snap = (v, g = 8) => Math.ceil(v / g) * g;
const SHAPES = {
  /* class / object / interface box: {name, st, a:[attributes], m:[methods], tint} */
  class: {
    size(n) {
      const z = n.z || 10, A = n.a || [], M = n.m || []; n.z = z; n.lh = z * 1.32;
      n.lines = String(n.name ?? n.id).split('\n');
      const w = Math.max(wide(n.lines, z + 1, 700), n.st ? tw(`«${n.st}»`, z - .5) : 0, wide(A, z), wide(M, z)) + 16;
      n.hh = n.lines.length * (z + 1) * 1.22 + (n.st ? z * 1.2 : 0) + 9;
      return [Math.max(w, n.minw || 72), n.hh + (A.length ? A.length * n.lh + 7 : 0) + (M.length ? M.length * n.lh + 7 : 0) + (!A.length && !M.length ? 2 : 0)];
    },
    draw(n) {
      const { x, y, w, h, z, lh } = n, t = n.tint || 'white', A = n.a || [], M = n.m || [], cx = x + w / 2, obj = n.obj;
      let s = rect(x, y, w, h, { s: EDGE[t], f: '#fff' }) + `<rect x="${x + .5}" y="${y + .5}" width="${w - 1}" height="${(A.length || M.length ? n.hh : h) - 1}" fill="${TINT[t]}"/>`, ty = y + 5;
      if (n.st) { s += T(cx, ty + z * .9, `«${n.st}»`, { z: z - .5, c: SOFT }); ty += z * 1.2; }
      n.lines.forEach((l, i) => { s += T(cx, ty + (z + 1) * (i * 1.22 + .95), l, { z: z + 1, w: obj ? 600 : 700, it: n.abstract, u: obj }); });
      let yy = y + n.hh;
      for (const L of [A, M]) if (L.length) { s += line(x, yy, x + w, yy, { s: EDGE[t], sw: .9 }); L.forEach((l, i) => { s += T(x + 7, yy + 3 + lh * i + z * .98, l.replace(/^\*/, ''), { z, a: 'start', w: l[0] === '*' ? 600 : 400, c: '#27313d' }); }); yy += L.length * lh + 7; }
      return s;
    }
  },
  state: {
    size(n) { n.z = 11; n.lines = wrap(n.name ?? n.id, n.mw || 130, 11, 700); n.body = (n.do || []).flatMap(l => wrap(l, n.mw || 165, 9.5)); return [Math.max(92, wide(n.lines, 11, 700) + 22, wide(n.body, 9.5) + 16), n.lines.length * 14 + 14 + (n.body.length ? n.body.length * 12.4 + 7 : 2)]; },
    draw(n) { const { x, y, w, h } = n, t = n.tint || 'blue', th = n.lines.length * 14 + (n.body.length ? 12 : 0); let s = rect(x, y, w, h, { r: 10, f: TINT[t], s: EDGE[t], sw: 1.2 }); s += TC(x + w / 2, n.body.length ? y + th / 2 : y + h / 2, n.lines, { w: 700 }); if (n.body.length) { s += line(x, y + th, x + w, y + th, { s: EDGE[t], sw: .8 }); n.body.forEach((l, i) => { s += T(x + 8, y + th + 13 + i * 12.4, l, { z: 9.5, a: 'start', c: '#333d49' }); }); } return s; }
  },
  start: { size: () => [16, 16], ports: 'mid', draw: n => `<circle cx="${n.x + 8}" cy="${n.y + 8}" r="8" fill="${INK}"/>` },
  end: { size: () => [24, 24], ports: 'mid', share: true, draw: n => `<circle cx="${n.x + n.w / 2}" cy="${n.y + n.h / 2}" r="11.4" fill="#fff" stroke="${INK}" stroke-width="1.4"/><circle cx="${n.x + n.w / 2}" cy="${n.y + n.h / 2}" r="6.6" fill="${INK}"/>` },
  flowend: { size: () => [24, 24], ports: 'mid', share: true, draw: n => { const a = n.x + n.w / 2, b = n.y + n.h / 2; return `<circle cx="${a}" cy="${b}" r="10.5" fill="#fff" stroke="${INK}" stroke-width="1.4"/><path d="M${a - 7} ${b - 7}L${a + 7} ${b + 7}M${a + 7} ${b - 7}L${a - 7} ${b + 7}" stroke="${INK}" stroke-width="1.4"/>`; } },
  act: {
    ports: 'mid', size(n) { n.lines = wrap(n.name, n.mw || 158, 10.5); return [Math.max(96, wide(n.lines, 10.5) + 22), n.lines.length * 13.2 + 13]; },
    draw(n) { return rect(n.x, n.y, n.w, n.h, { r: 11, f: TINT[n.tint || 'white'], s: EDGE[n.tint || 'blue'], sw: 1.15 }) + TC(n.x + n.w / 2, n.y + n.h / 2, n.lines, { z: 10.5, lh: 13.2 }); }
  },
  dec: {
    ports: 'mid', size(n) { if (!n.name) return [24, 24]; n.lines = wrap(n.name, n.mw || 104, 10); return [Math.max(96, wide(n.lines, 10) * 1.42 + 34), n.lines.length * 12 * 1.55 + 28]; },
    draw(n) { const { x, y, w, h } = n; return poly([[x + w / 2, y], [x + w, y + h / 2], [x + w / 2, y + h], [x, y + h / 2]], { f: TINT.amber, s: EDGE.amber }) + (n.name ? TC(x + w / 2, y + h / 2, n.lines, { z: 10, lh: 12 }) : ''); }
  },
  bar: { ports: undefined, size: n => [n.len || 120, 8], draw: n => `<rect x="${n.x}" y="${n.y}" width="${n.w}" height="${n.h}" rx="2" fill="${INK}"/>` },
  obj: { ports: 'mid', size(n) { n.lines = wrap(n.name, 150, 10); return [Math.max(80, wide(n.lines, 10) + 18), n.lines.length * 12.4 + 12]; }, draw(n) { return rect(n.x, n.y, n.w, n.h, { f: TINT.green, s: EDGE.green }) + TC(n.x + n.w / 2, n.y + n.h / 2, n.lines, { z: 10 }); } },
  time: { ports: 'mid', size(n) { n.lines = wrap(n.name, 140, 10); return [Math.max(60, wide(n.lines, 10) + 8), 30 + n.lines.length * 12.4]; }, draw(n) { const a = n.x + n.w / 2, y = n.y; return poly([[a - 11, y], [a + 11, y], [a - 11, y + 26], [a + 11, y + 26]], { f: TINT.teal, s: EDGE.teal, sw: 1.3 }) + TC(a, y + 30 + n.lines.length * 6.2, n.lines, { z: 10, lh: 12.4 }); } },
  ref: { ports: 'mid', size(n) { n.lines = wrap(n.name, 170, 10.5); return [Math.max(150, wide(n.lines, 10.5) + 34), n.lines.length * 13.4 + 32]; }, draw(n) { const { x, y, w, h } = n; return rect(x, y, w, h, { f: '#fff', s: EDGE.blue }) + `<path d="M${x} ${y}h32v9l-6 7h-26z" fill="${TINT.blue}" stroke="${EDGE.blue}"/>` + T(x + 7, y + 11.5, 'ref', { z: 9.5, w: 700, a: 'start' }) + TC(x + w / 2, y + h / 2 + 7, n.lines, { z: 10.5, lh: 13.4 }); } },
  note: { size(n) { n.lines = (n.raw ? n.name.split('\n') : wrap(n.name, n.mw || 170, 9.5)); return [wide(n.lines, 9.5) + 20, n.lines.length * 12.2 + 12]; }, draw(n) { const { x, y, w, h } = n; return `<path d="M${x} ${y}H${x + w - 9}L${x + w} ${y + 9}V${y + h}H${x}Z" fill="#fffbe6" stroke="#b9a64c"/><path d="M${x + w - 9} ${y}V${y + 9}H${x + w}" fill="none" stroke="#b9a64c"/>` + n.lines.map((l, i) => T(x + 8, y + 15 + i * 12.2, l, { z: 9.5, a: 'start', c: '#4a4320' })).join(''); } },
  comp: {
    size(n) { n.lines = String(n.name ?? n.id).split('\n'); n.sub = (n.a || []); return [Math.max(120, wide(n.lines, 11, 700) + (n.st === '' ? 56 : 42), wide(n.sub, 9.5) + 20), n.lines.length * 14 + (n.st === '' ? 14 : 27) + (n.sub.length ? n.sub.length * 12.2 + 6 : 0)]; },
    draw(n) {
      const { x, y, w, h } = n, t = n.tint || 'blue', ix = x + w - 17, iy = y + 4; let s = rect(x, y, w, h, { f: TINT[t], s: EDGE[t], sw: 1.2 }) + rect(ix, iy, 12, 14, { s: EDGE[t], f: '#fff', sw: 1 }) + rect(ix - 4, iy + 2.5, 8, 3.4, { s: EDGE[t], f: '#fff', sw: 1 }) + rect(ix - 4, iy + 8, 8, 3.4, { s: EDGE[t], f: '#fff', sw: 1 });
      let ty = y + 13; if (n.st !== '') { s += T(x + w / 2 - 6, ty, `«${n.st || 'component'}»`, { z: 9.5, c: SOFT }); ty += 14; } else ty += 4; n.lines.forEach((l, i) => { s += T(x + w / 2 - (n.st === '' ? 6 : 0), ty + i * 14, l, { w: 700 }); }); ty += n.lines.length * 14 - 1; n.sub.forEach((l, i) => { s += T(x + w / 2, ty + i * 12.2, l, { z: 9.5, c: '#333d49' }); }); return s;
    }
  },
  art: { size(n) { n.lines = String(n.name ?? n.id).split('\n'); n.sub = n.a || []; return [Math.max(110, wide(n.lines, 10.5, 600) + 34, wide(n.sub, 9.5) + 18), n.lines.length * 13.4 + 24 + n.sub.length * 12]; }, draw(n) { const { x, y, w, h } = n, t = n.tint || 'white'; let s = rect(x, y, w, h, { f: TINT[t], s: EDGE[t] }) + `<path d="M${x + w - 18} ${y + 5}h7l4 4v10h-11z" fill="#fff" stroke="${EDGE[t]}"/>`; s += T(x + w / 2 - 6, y + 13, `«${n.st || 'artifact'}»`, { z: 9.5, c: SOFT }); n.lines.forEach((l, i) => { s += T(x + w / 2, y + 27 + i * 13.4, l, { z: 10.5, w: 600 }); }); n.sub.forEach((l, i) => { s += T(x + w / 2, y + 27 + n.lines.length * 13.4 + i * 12, l, { z: 9.5, c: '#333d49' }); }); return s; } },
  actor: { ports: 'mid', share: true, size(n) { n.lines = String(n.name ?? n.id).split('\n'); return [Math.max(40, wide(n.lines, 10.5, 600) + 4), 48 + n.lines.length * 13]; }, draw(n) { return stick(n.x + n.w / 2, n.y, EDGE[n.tint || 'white']) + n.lines.map((l, i) => T(n.x + n.w / 2, n.y + 57 + i * 13, l, { z: 10.5, w: 600 })).join(''); } },
  iface: {
    ports: 'mid', share: true, size(n) { n.lines = String(n.name ?? n.id).split('\n'); return [16, 16]; },
    // the name stands below the circle, or at the side given with lp: t, l, r
    box(n) { const w = wide(n.lines, 9.5), h = n.lines.length * 11.5, a = n.x + 8, b = n.y + 8; return n.lp === 't' ? { x: a - w / 2, y: n.y - h - 3, w, h } : n.lp === 'r' ? { x: n.x + 20, y: b - h / 2, w, h } : n.lp === 'l' ? { x: n.x - 4 - w, y: b - h / 2, w, h } : { x: a - w / 2, y: n.y + 19, w, h }; },
    draw(n) { const a = n.x + 8, b = n.y + 8, q = this.box(n); return `<circle cx="${a}" cy="${b}" r="8" fill="#fff" stroke="${LINE}" stroke-width="1.4"/>` + n.lines.map((l, i) => T(q.x + q.w / 2, q.y + 9 + i * 11.5, l, { z: 9.5, halo: true })).join(''); }
  },
  port: { size: () => [16, 16], draw(n) { return rect(n.x + 2, n.y + 2, 12, 12, { f: '#fff', s: LINE }) + (n.name ? T(n.la === 'end' ? n.x - 4 : n.la === 'start' ? n.x + 20 : n.x + 8, n.la ? n.y + 11 : n.y - 4, n.name, { z: 9.5, halo: true, a: n.la || 'middle' }) : ''); } },
  pkg: { size(n) { n.lines = String(n.name ?? n.id).split('\n'); n.sub = n.a || []; return [Math.max(130, wide(n.lines, 11, 700) + 24, wide(n.sub, 9.5) + 20), 14 + n.lines.length * 14 + 12 + (n.sub.length ? n.sub.length * 12.2 + 6 : 0)]; }, draw(n) { const { x, y, w, h } = n, t = n.tint || 'blue'; let s = rect(x, y, Math.min(60, w * .45), 14, { f: TINT[t], s: EDGE[t] }) + rect(x, y + 13, w, h - 13, { f: TINT[t], s: EDGE[t] }); n.lines.forEach((l, i) => { s += T(x + w / 2, y + 30 + i * 14, l, { w: 700 }); }); n.sub.forEach((l, i) => { s += T(x + w / 2, y + 32 + n.lines.length * 14 + i * 12.2, l, { z: 9.5, c: '#333d49' }); }); return s; } },
};

/* =====================================================================
   graph(): boxes placed by column stacks or by grid, lines routed
   ===================================================================== */
const OPS = { '--': {}, '-->': { hb: 'open' }, '*--': { ha: 'diaF' }, '*-->': { ha: 'diaF', hb: 'open' }, 'o--': { ha: 'dia' }, 'o-->': { ha: 'dia', hb: 'open' }, '<|--': { ha: 'tri' }, '<|..': { ha: 'tri', dash: 1 }, '..>': { hb: 'open', dash: 1 }, '..': { dash: 1 }, '<..': { ha: 'open', dash: 1 }, '>': { hb: 'solid' }, '|>': { hb: 'triF' } };
function parseEdge(s) {
  if (typeof s !== 'string') return s; let hint = ''; s = s.replace(/\s+@([RBLT]*)>([RBLT]*)(?:\s*%([\d.]+))?$/, (_, a, b, t) => { hint = [a, b, t]; return ''; });
  const m = s.match(/^(\S+)\s+(\S+)\s+(\S+)(?:\s+:\s*([\s\S]*))?$/); if (!m || !OPS[m[2]]) { warn('bad edge ' + s); return null; }
  const [label, ma, mb] = (m[4] || '').split('|').map(v => v.trim()), e = { a: m[1], b: m[3], label, ma, mb, ...OPS[m[2]] };
  if (hint) { if (hint[0]) e.s = hint[0]; if (hint[1]) e.t = hint[1]; if (hint[2]) e.at = +hint[2]; }
  if (e.ha === 'tri') e.g = 'gen:' + e.a + (e.dash ? 'r' : ''); return e;
}
function graph(o) {
  const G = 8, margin = o.margin ?? 24, nodes = {}, list = [];
  for (const [id, spec] of Object.entries(o.nodes)) {
    const n = { id, type: o.type || 'class', ...spec }, sh = SHAPES[n.type]; if (!sh) { warn('shape ' + n.type); continue; }
    let [w, h] = sh.size(n); n.w = snap(Math.max(w, n.minw || 0), 16); n.h = snap(Math.max(h, n.minh || 0), n.type === 'bar' ? 8 : 16); n.ports = n.ports || sh.ports; n.share = n.share ?? sh.share; nodes[id] = n; list.push(n);
  }
  let W = 0, H = 0; const gx = o.gx ?? 72, gy = o.gy ?? 40;
  if (o.cols) {
    const cols = o.cols.map(c => c.map(i => nodes[i] || warn('missing ' + i)).filter(Boolean)), hs = cols.map(c => c.reduce((s, n) => s + n.h, 0) + gy * (c.length - 1)), full = Math.max(...hs); let x = margin;
    cols.forEach((c, k) => {
      const cw = Math.max(...c.map(n => n.w)), just = (o.justify ?? true) && c.length > 1 ? Math.min((full - hs[k]) / (c.length - 1), o.maxStretch ?? 90) : 0; let y = margin + snap((full - hs[k] - just * (c.length - 1)) * (o.valign ?? .5));
      for (const n of c) { if (o.stretch !== false && n.type === 'class') n.w = cw; n.x = snap(x + (cw - n.w) / 2); n.y = snap(y); y += n.h + gy + just; }
      x = snap(x + cw + (Array.isArray(gx) ? gx[k] ?? 72 : gx));
    });
  } else if (o.grid) {
    const pos = Object.entries(o.grid), cs = [...new Set(pos.map(([, p]) => p[0]))].sort((a, b) => a - b), rs = [...new Set(pos.map(([, p]) => p[1]))].sort((a, b) => a - b), cw = {}, rh = {}, cx = {}, ry = {};
    for (const c of cs) cw[c] = 0; for (const r of rs) rh[r] = 0;
    for (const [id, p] of pos) { const n = nodes[id]; if (!n) { warn('grid ' + id); continue; } if (Number.isInteger(p[0])) cw[p[0]] = Math.max(cw[p[0]], n.w); if (Number.isInteger(p[1])) rh[p[1]] = Math.max(rh[p[1]], n.h); }
    const lay = (keys, size, gap, out) => { let at = margin; const ints = keys.filter(Number.isInteger); for (const k of ints) { out[k] = at + size[k] / 2; at += size[k] + (Array.isArray(gap) ? gap[k] ?? gap[gap.length - 1] : gap); } for (const k of keys) if (!Number.isInteger(k)) { const a = Math.floor(k), b = Math.ceil(k), f = k - a; out[k] = (out[a] ?? out[b]) * (1 - f) + (out[b] ?? out[a]) * f; } };
    lay(cs, cw, gx, cx); lay(rs, rh, gy, ry);
    for (const [id, p] of pos) { const n = nodes[id]; if (!n) continue; n.x = Math.round((cx[p[0]] - n.w / 2 + (p[2] || 0)) / G) * G; n.y = Math.round((ry[p[1]] - n.h / 2 + (p[3] || 0)) / G) * G; }
  }
  for (const n of list) if (n.x === undefined) warn('unplaced ' + n.id);
  // containers: a box around its members
  const boxes = []; for (const [id, c] of Object.entries(o.groups || {})) boxes.push({ id, ...c });
  const boundsOf = ids => { let a = 1e9, b = 1e9, c = -1e9, d = -1e9; for (const i of ids) { const n = nodes[i] || boxes.find(q => q.id === i); if (!n || n.x === undefined) { warn('group member ' + i); continue; } a = Math.min(a, n.x); b = Math.min(b, n.y); c = Math.max(c, n.x + n.w); d = Math.max(d, n.y + n.h); } return [a, b, c, d]; };
  const depth = b => 1 + Math.max(0, ...b.of.map(i => boxes.find(q => q.id === i)).filter(Boolean).map(depth)); boxes.sort((a, b) => depth(a) - depth(b));
  for (const b of boxes) { const p = b.pad ?? 16, [x, y, X, Y] = boundsOf(b.of), top = b.top ?? 30; b.x = x - p; b.y = y - top; b.w = X - x + 2 * p; b.h = Y - y + top + (b.bottom ?? p); const need = Math.max(tw(b.name || '', 11, 700), tw(b.st ? `«${b.st}»` : '', 9.5)) + 24; if (b.w < need) { b.x -= (need - b.w) / 2; b.w = need; } }
  let minX = Math.min(...list.map(n => n.x), ...boxes.map(b => b.x)), minY = Math.min(...list.map(n => n.y), ...boxes.map(b => b.y));
  const sx = snap(Math.max(0, margin - minX)), sy = snap(Math.max(0, margin - minY)); for (const n of [...list, ...boxes]) { n.x += sx; n.y += sy; }
  W = Math.max(...list.map(n => n.x + n.w), ...boxes.map(b => b.x + b.w + (b.cube ? 12 : 0))) + margin; H = Math.max(...list.map(n => n.y + n.h), ...boxes.map(b => b.y + b.h)) + margin;
  const edges = (o.edges || []).map(parseEdge).filter(Boolean); for (const e of edges) { if (o.edge) Object.assign(e, { ...o.edge, ...e }); if (e.b && nodes[e.b]?.type === 'note' || nodes[e.a]?.type === 'note') { e.ha = e.hb = undefined; e.dash = 1; e.c = '#b9a64c'; } }
  const hard = boxes.map(b => ({ x: b.x + 2, y: b.y + 2, w: Math.max(tw(b.name || '', 11, 700), 40) + 14, h: 16 }));
  route(list, edges, W, H, { hard, bend: o.bend, cross: o.cross, passes: o.passes });
  // iface/circles: pull the line end to the shape edge
  for (const e of edges) if (e.pts) for (const [i, j, id] of [[0, 1, e.a], [e.pts.length - 1, e.pts.length - 2, e.b]]) { const n = nodes[id], r = { start: 0, end: .6, port: 2 }[n.type]; if (r) { const p = e.pts[i], q = e.pts[j]; e.pts[i] = [p[0] + Math.sign(p[0] - q[0]) * r, p[1] + Math.sign(p[1] - q[1]) * r]; } }
  let s = '';
  for (const b of [...boxes].reverse()) {
    const t = b.tint || 'grey', f = b.fill || TINT[t] + (b.solid ? '' : '88');
    if (b.cube) s += poly([[b.x, b.y], [b.x + 10, b.y - 10], [b.x + b.w + 10, b.y - 10], [b.x + b.w, b.y]], { f: '#fff', s: EDGE[t] }) + poly([[b.x + b.w, b.y], [b.x + b.w + 10, b.y - 10], [b.x + b.w + 10, b.y + b.h - 10], [b.x + b.w, b.y + b.h]], { f: '#f6f7f9', s: EDGE[t] });
    s += rect(b.x, b.y, b.w, b.h, { f, s: EDGE[t], sw: 1.2, r: b.r || 0, d: b.dash ? '6 4' : '' }); let ty = b.y + 14; if (b.st) { s += T(b.x + 9, ty - 1, `«${b.st}»`, { z: 9.5, a: 'start', c: SOFT }); ty += 12; } s += T(b.x + 9, ty, b.name || '', { w: 700, a: 'start' });
  }
  s += edges.map(e => drawEdge(e, o.r ?? 4)).join('') + list.map(n => SHAPES[n.type].draw(n)).join('');
  const taken = [...hard, ...list.filter(n => n.type === 'iface').map(n => SHAPES.iface.box(n))];
  const soft = boxes.flatMap(b => [segBox([b.x, b.y], [b.x + b.w, b.y]), segBox([b.x, b.y + b.h], [b.x + b.w, b.y + b.h]), segBox([b.x, b.y], [b.x, b.y + b.h]), segBox([b.x + b.w, b.y], [b.x + b.w, b.y + b.h])]);
  s += placeLabels(edges, list, W, H, { lw: o.lw, taken, soft });
  return frame(s, W, H, o.tag || 'class', o.name || '');
}

/* ---------- state machine sugar ---------- */
const stm = o => graph({ type: 'state', tag: 'stm', gx: 110, gy: 64, lw: 150, bend: 7, ...o, edges: o.edges.map(e => typeof e === 'string' ? { ...parseEdge(e), z: 9.8 } : e).map(e => ({ ...e, hb: e.hb === 'solid' ? 'open' : e.hb })) });

/* =====================================================================
   activity(): swim lanes; nodes "id type lane row text"
   ===================================================================== */
function activity(o) {
  const nodes = {}, G = 8, lanes = o.lanes, rows = {}, list = [];
  for (const raw of o.nodes.trim().split('\n')) {
    const m = raw.trim().match(/^(\S+)\s+(\S+)\s+([\d.]+)\s+([\d.]+)\s*([\s\S]*)$/); if (!m) { warn('node ' + raw); continue; }
    const n = { id: m[1], type: m[2], lane: +m[3], row: +m[4], name: m[5].replace(/\\n/g, '\n') }; const sh = SHAPES[n.type]; if (n.type === 'bar') n.len = o.barLen || 200; if (!sh) { warn('shape ' + n.type); continue; }
    if (o.mw && n.type === 'act') n.mw = o.mw; const [w, h] = sh.size(n); n.w = snap(w, 16); n.h = snap(h, n.type === 'bar' ? 8 : 16); n.ports = sh.ports; n.share = sh.share; nodes[n.id] = n; list.push(n); if (Number.isInteger(n.row)) rows[n.row] = Math.max(rows[n.row] || 0, n.h);
  }
  const lw = lanes.map((_, i) => { const inl = list.filter(n => Math.floor(n.lane) === i && Number.isInteger(n.lane)); return snap(Math.max((Array.isArray(o.laneMin) ? o.laneMin[i] : o.laneMin) || 168, ...inl.map(n => n.w)) + (o.lanePad ?? 44), 16); });
  // two nodes side by side in one lane: lane 1.2 / 1.8 style positions widen the lane
  lanes.forEach((_, i) => { for (const r of Object.keys(rows)) { const same = list.filter(n => Math.floor(n.lane) === i && n.row === +r); if (same.length > 1) lw[i] = Math.max(lw[i], snap(same.reduce((s, n) => s + n.w + 30, 24), 16)); } });
  const lx = []; let x = 0; for (const w of lw) { lx.push(x); x += w; } const W = x, top = 30, gy = o.gy ?? 26, ry = {}; let y = top + 16; const keys = Object.keys(rows).map(Number).sort((a, b) => a - b);
  for (const r of keys) { ry[r] = y + rows[r] / 2; y += rows[r] + gy; } const H = snap(y - gy + 20);
  for (const n of list) { const i = Math.floor(n.lane), f = n.lane - i; n.cx = lx[i] + (f ? lw[i] * f : lw[i] / 2); const a = Math.floor(n.row), k = n.row - a; n.cy = k ? ry[a] * (1 - k) + (ry[a + 1] ?? ry[a] + 40) * k : ry[n.row]; n.x = Math.round((n.cx - n.w / 2) / G) * G; n.y = Math.round((n.cy - n.h / 2) / G) * G; }
  const edges = o.edges.trim().split('\n').flatMap(raw => { // chains: a > b > c : [guard]
    let s = raw.trim(), hint = ''; s = s.replace(/\s+@\S*(?:\s*%[\d.]+)?$/, v => { hint = v; return ''; }); const [chain, ...lab] = s.split(' : '), ids = chain.split('>').map(v => v.trim());
    return ids.slice(1).map((b, i) => parseEdge(`${ids[i]} > ${b}${lab.length ? ' : ' + lab.join(' : ') : ''}${hint}`));
  }).filter(Boolean).map(e => {
    const A = nodes[e.a], B = nodes[e.b]; if (!A || !B) return e; e.hb = 'open'; e.z = 9.8; e.lc = '#39434f'; e.g = 'in:' + e.b;
    if (!e.s && A.type !== 'dec' && A.type !== 'bar') e.s = B.cy > A.cy + 6 ? 'BRL' : 'RL'; if (!e.t && B.type !== 'bar' && B.type !== 'dec' && B.type !== 'end') e.t = B.cy > A.cy + 6 ? 'TLR' : 'LR';
    if (A.type === 'dec' && !e.s) e.s = B.cy > A.cy + 6 ? 'BLR' : 'LRT'; if (A.type === 'bar') e.s = e.s || (B.cy > A.cy ? 'B' : 'T'); if (B.type === 'bar') e.t = e.t || (A.cy < B.cy ? 'T' : 'B'); return e;
  });
  route(list, edges, W, H, { hard: [{ x: 0, y: 0, w: W, h: top }], bend: 11, cross: 9 });
  let s = ''; lanes.forEach((l, i) => { s += rect(lx[i], 0, lw[i], H, { f: i % 2 ? '#fafbfc' : '#fff', s: '#aab3bd' }) + rect(lx[i], 0, lw[i], top - 4, { f: '#e9edf2', s: '#aab3bd' }) + T(lx[i] + lw[i] / 2, 17, l, { w: 700 }); });
  s += edges.map(e => drawEdge(e, 6)).join('') + list.map(n => SHAPES[n.type].draw(n)).join('') + placeLabels(edges, list, W, H, { lw: 120, taken: [{ x: 0, y: 0, w: W, h: top }], soft: lx.map(v => segBox([v, 0], [v, H])) });
  return frame(s, W, H, 'act', o.name);
}

/* =====================================================================
   sequence()
   ===================================================================== */
const STEREO = { b: ['boundary', 'blue'], c: ['control', 'violet'], e: ['entity', 'green'], x: ['external', 'grey'], p: ['proxy', 'grey'], w: ['worker', 'teal'], d: ['database', 'green'] };
function sequence(o) {
  const parts = o.parts.map(p => { const [id, kind, name] = p.split('|').map(s => s.trim()); return { id, kind, lines: name.split('\\n') }; }), ix = Object.fromEntries(parts.map((p, i) => [p.id, i])), Z = 10.5, LH = 12.8;
  const steps = o.steps.trim().split('\n').map(s => s.trim()).filter(Boolean).map(s => {
    let m; if (m = s.match(/^(alt|opt|loop|par|break|critical)\s*(.*)$/)) return { k: 'open', op: m[1], g: m[2] }; if (m = s.match(/^else\s*(.*)$/)) return { k: 'else', g: m[1] }; if (s === 'end') return { k: 'end' };
    if (m = s.match(/^note\s+(\S+?)(?:,(\S+))?\s*:\s*(.*)$/)) return { k: 'note', a: ix[m[1]], b: ix[m[2] || m[1]], t: m[3] };
    if (m = s.match(/^ref\s+(\S+?),(\S+)\s*:\s*(.*)$/)) return { k: 'ref', a: ix[m[1]], b: ix[m[2]], t: m[3] };
    if (m = s.match(/^(\w+)\s*(-->|->>|>)\s*(\w+)\s*:\s*(.*)$/)) { if (ix[m[1]] === undefined || ix[m[3]] === undefined) { warn('step ' + s); return null; } return { k: 'msg', a: ix[m[1]], b: ix[m[3]], op: m[2], t: m[4] }; } warn('step ' + s); return null;
  }).filter(Boolean);
  let no = 0; const maxL = o.wrap || 190; for (const s of steps) if (s.k === 'msg') { s.t = `${++no}:\u00a0${s.t}`; s.lines = wrap(s.t, s.a === s.b ? 170 : Math.abs(s.a - s.b) > 1 ? maxL * 1.5 : maxL, Z); s.w = wide(s.lines, Z); }
  const heads = parts.map(p => Math.max(p.kind === 'a' ? 46 : 84, wide(p.lines, 10.8, 700) + 16)), gap = parts.slice(1).map((_, i) => Math.max(o.min || 96, (heads[i] + heads[i + 1]) / 2 + 16));
  for (const s of steps.filter(s => s.k === 'msg').sort((p, q) => Math.abs(p.a - p.b) - Math.abs(q.a - q.b))) { const l = Math.min(s.a, s.b), r = Math.max(s.a, s.b); if (l === r) { if (l < gap.length) gap[l] = Math.max(gap[l], s.w + 48); continue; } const have = gap.slice(l, r).reduce((p, q) => p + q, 0), need = s.w + 26; if (have < need) for (let i = l; i < r; i++) gap[i] += (need - have) / (r - l); }
  const last = steps.filter(s => s.k === 'msg' && s.a === s.b && s.a === parts.length - 1).reduce((m, s) => Math.max(m, s.w + 40), 0), X = [Math.max(heads[0] / 2 + 14, 40)]; gap.forEach((g, i) => X.push(X[i] + g)); const W = X[X.length - 1] + Math.max(heads[heads.length - 1] / 2 + 14, last + 10, 40);
  const headH = Math.max(...parts.map(p => p.kind === 'a' ? 46 + p.lines.length * 13 : 24 + p.lines.length * 13)) + 6; let y = headH + 14; const body = [], frames = [], stack = [], act = parts.map(() => []), bars = [];
  const close = (i, yy) => { const e = act[i].pop(); if (!e) return null; if (!act[i].length) bars.push([i, e.y, yy]); act.forEach((l, k) => { if (k !== i) while (l.length && l[l.length - 1].from === i && !act[i].length) close(k, yy - 5); }); return e; };
  const span = (a, b) => { for (const f of stack) { f.l = Math.min(f.l, a, b); f.r = Math.max(f.r, a, b); } };
  for (const s of steps) {
    if (s.k === 'open') { const f = { op: s.op, g: s.g, y0: y, l: 99, r: -1, d: stack.length, seps: [], keep: act.map(l => [...l]) }; frames.push(f); stack.push(f); y += s.g ? 32 : 26; f.gy = f.y0 + 15; }
    else if (s.k === 'else') { const f = stack[stack.length - 1]; y += 2; f.seps.push([y, s.g]); act.forEach((l, i) => { const k = f.keep[i]; if (l.length > k.length) { if (!k.length) bars.push([i, l[0].y, y - 6]); l.length = k.length; } else if (l.length < k.length) l.push(...k.slice(l.length).map(e => l.length ? e : { ...e, y: y + 6 })); }); y += 24; }
    else if (s.k === 'end') { const f = stack.pop(); act.forEach((l, i) => { if ('dx'.includes(parts[i].kind)) while (l.length > f.keep[i].length) close(i, y - 6); }); f.y1 = y + 2; y += 14; if (stack.length) { const p = stack[stack.length - 1]; p.l = Math.min(p.l, f.l); p.r = Math.max(p.r, f.r); p.selfR = Math.max(p.selfR || 0, f.selfR || 0); } }
    else if (s.k === 'note' || s.k === 'ref') { const l = Math.min(s.a, s.b), r = Math.max(s.a, s.b), wmax = Math.max(l === r ? 170 : X[r] - X[l] + 60, 150), lines = wrap(s.t, wmax - 16, 9.8), w = l === r ? wide(lines, 9.8) + 18 : X[r] - X[l] + 70, cx = (X[l] + X[r]) / 2, h = lines.length * 12.4 + (s.k === 'ref' ? 22 : 9); let bx = Math.max(3, Math.min(W - w - 3, cx - w / 2)); body.push(s.k === 'ref' ? rect(bx, y, w, h, { s: EDGE.blue }) + `<path d="M${bx} ${y}h28v8l-5 6h-23z" fill="${TINT.blue}" stroke="${EDGE.blue}"/>` + T(bx + 6, y + 10.5, 'ref', { z: 9, w: 700, a: 'start' }) + TC(bx + w / 2, y + h / 2 + 5, lines, { z: 10 }) : `<path d="M${bx} ${y}H${bx + w - 8}L${bx + w} ${y + 8}V${y + h}H${bx}Z" fill="#fffbe6" stroke="#b9a64c"/>` + TC(bx + w / 2, y + h / 2, lines, { z: 9.8, lh: 12.4, c: '#4a4320' })); y += h + 12; span(l, r); }
    else {
      const x1 = X[s.a], x2 = X[s.b], th = s.lines.length * LH; span(s.a, s.b);
      if (s.a === s.b) { const off = act[s.a].length ? 5 : 0; y += th > 22 ? th / 2 - 6 : 4; const y1 = y, y2 = y + Math.max(16, 14); body.push(`<path d="M${x1 + off} ${y1}H${x1 + 26}V${y2}H${x1 + off + 1}" fill="none" stroke="${LINE}" stroke-width="1.15"/>` + head(x1 + off, y2, -1, 0, 'solid') + s.lines.map((l, i) => T(x1 + 31, (y1 + y2) / 2 + (i - (s.lines.length - 1) / 2) * LH + 3.6, l, { z: Z, a: 'start', halo: true })).join('')); for (const f of stack) f.selfR = Math.max(f.selfR || 0, x1 + 34 + s.w); y = y2 + Math.max(16, th / 2 + 4); }
      else {
        y += th + 1; const dir = x2 > x1 ? 1 : -1, ret = s.op === '-->', o1 = act[s.a].length ? 5 * dir : 0;
        if (s.op === '>' && !(parts[s.b].kind === 'd' && act[s.b].length)) act[s.b].push({ y, from: s.a }); const o2 = (act[s.b].length ? 5 : 0) * -dir;
        body.push(`<line x1="${x1 + o1}" y1="${y}" x2="${x2 + o2}" y2="${y}" stroke="${LINE}" stroke-width="1.15"${ret ? ' stroke-dasharray="5 3.5"' : ''}/>` + head(x2 + o2, y, dir, 0, ret || s.op === '->>' ? 'open' : 'solid') + s.lines.map((l, i) => T((x1 + x2) / 2, y - 5 - (s.lines.length - 1 - i) * LH, l, { z: Z, halo: true, c: ret ? '#38434f' : INK })).join(''));
        if (ret && act[s.a].length) { let e = close(s.a, y), n = 0; while (e && e.from !== s.b && act[e.from].length && n++ < 6) e = close(e.from, y + 3); } y += o.tight ? 8 : 12;
      }
    }
  }
  act.forEach((l, i) => { if (l.length) bars.push([i, l[0].y, y - 4]); }); const H = y + 10; let s = '';
  parts.forEach((p, i) => { s += line(X[i], headH, X[i], H - 4, { s: '#9aa5b1', d: '4 4' }); });
  for (const f of frames) { if (f.r < 0) continue; const a = X[f.l] - 34 + f.d * 7, b = Math.max(X[f.r] + 34 - f.d * 7, (f.selfR || 0) + 5 - f.d * 3), wt = tw(f.op, 10, 700) + 16; f.a = a; f.b = Math.min(b, W - 3); s += `<rect x="${a}" y="${f.y0}" width="${f.b - a}" height="${f.y1 - f.y0}" fill="${f.d % 2 ? 'none' : '#f7f9fb88'}" stroke="#7d8997"/>`; f.wt = wt; }
  bars.forEach(([i, a, b]) => { s += rect(X[i] - 5, a, 10, Math.max(8, b - a), { f: '#fff', s: '#5d6b7a', sw: 1 }); }); s += body.join('');
  for (const f of frames) { if (f.r < 0) continue; s += `<path d="M${f.a} ${f.y0}h${f.wt}v9l-6 7H${f.a}z" fill="#e9edf2" stroke="#7d8997"/>` + T(f.a + 7, f.y0 + 11.5, f.op, { z: 10, w: 700, a: 'start' }) + (f.g ? T(f.a + f.wt + 7, f.y0 + 12, `[${f.g}]`, { z: 10, a: 'start', w: 600, halo: true }) : ''); for (const [yy, g] of f.seps) s += line(f.a, yy, f.b, yy, { s: '#7d8997', d: '6 4' }) + T(f.a + 10, yy + 13, `[${g || 'else'}]`, { z: 10, a: 'start', w: 600, halo: true }); }
  parts.forEach((p, i) => { const x = X[i]; if (p.kind === 'a') { s += stick(x, headH - 50 - p.lines.length * 13, LINE) + p.lines.map((l, k) => T(x, headH - 4 - (p.lines.length - 1 - k) * 13, l, { z: 10.8, w: 700 })).join(''); } else { const [st, t] = STEREO[p.kind], h = 22 + p.lines.length * 13, w = heads[i]; s += rect(x - w / 2, headH - h, w, h, { f: TINT[t], s: EDGE[t] }) + T(x, headH - h + 12, `«${st}»`, { z: 9.3, c: SOFT }) + p.lines.map((l, k) => T(x, headH - h + 26 + k * 13, l, { z: 10.8, w: 700 })).join(''); } });
  return frame(s, W, H, 'sd', o.name);
}

/* =====================================================================
   usecase(): actors left/right, ellipses in columns inside the subject
   ===================================================================== */
function usecase(o) {
  const z = o.z || 10.8, items = {}, mk = (id, txt, kind) => { const n = { id, kind }; if (kind === 'actor') { n.lines = txt.split('\\n'); n.w = Math.max(44, wide(n.lines, 10.8, 700)); n.h = 48 + n.lines.length * 13; } else { const [name, sub] = txt.split('||'); n.lines = wrap(name, o.uw || 138, z, kind === 'main' ? 700 : 500); n.sub = sub ? wrap(sub, 140, 9) : []; n.w = Math.max(o.umin || 120, wide(n.lines, z, 700) * 1.18 + 34, wide(n.sub, 9) * 1.2 + 30); n.h = Math.max(38, (n.lines.length * 13.4 + n.sub.length * 11) * 1.3 + 18); } items[id] = n; return n; };
  const parse = (arr, kind) => arr.map(s => { if (!s) return { w: 0, h: o.skip || 26, gap: true }; const m = s.match(/^(\*?)(\S+?):\s*([\s\S]*)$/); return mk(m[2], m[3], m[1] ? 'main' : kind); });
  const L = parse(o.left || [], 'actor'), R = parse(o.right || [], 'actor'), C = o.cols.map(c => parse(c, 'uc')), gy = o.gy ?? 16, colH = C.map(c => c.reduce((s, n) => s + n.h, 0) + gy * (c.length - 1)), inner = Math.max(...colH, (L.length ? L.reduce((s, n) => s + n.h, 0) + 22 * (L.length - 1) : 0) - 44, (R.length ? R.reduce((s, n) => s + n.h, 0) + 22 * (R.length - 1) : 0) - 44);
  const lw = Math.max(0, ...L.map(n => n.w)), rw = Math.max(0, ...R.map(n => n.w)), ag = o.ag || 84, gx = o.gx || 128, bx = lw ? lw + ag : 10, H = inner + 62; let x = bx + 26;
  C.forEach((c, k) => { const w = Math.max(...c.map(n => n.w)); if (o.even !== false) c.forEach(n => { if (n.kind === 'uc') n.w = w; }); const extra = c.length > 1 ? Math.min((inner - colH[k]) / (c.length - 1), o.maxGap ?? 60) : 0; let y = 40 + (inner - colH[k] - extra * (c.length - 1)) / 2; for (const n of c) { n.cx = x + w / 2; n.cy = y + n.h / 2; y += n.h + gy + extra; } x += w + (k < C.length - 1 ? (Array.isArray(gx) ? gx[k] : gx) : 0); });
  const bw = x + 26 - bx, W = bx + bw + (rw ? ag + rw : 10), links = o.links.trim().split('\n').map(s => s.trim()).filter(Boolean).map(s => { const m = s.match(/^(\S+)\s+(--|inc|ext|gen|dep)\s+(\S+)(?:\s*:\s*(.*))?$/); if (!m || !items[m[1]] || !items[m[3]]) { warn('link ' + s); return null; } return { a: items[m[1]], k: m[2], b: items[m[3]], t: m[4] }; }).filter(Boolean);
  const place = (A, side) => { // actors sit near the use cases they touch
    const tot = A.reduce((s, n) => s + n.h, 0); A.forEach(n => { if (n.gap) return; const ys = links.filter(l => (l.a === n || l.b === n) && (l.a.cy ?? l.b.cy) !== undefined).map(l => (l.a === n ? l.b : l.a).cy).filter(v => v !== undefined); n.want = ys.length ? ys.reduce((p, q) => p + q, 0) / ys.length + 9 : H / 2; n.cx = side < 0 ? lw / 2 : W - rw / 2; });
    let y = 6; const mg = 18; A.forEach(n => { n.cy = Math.max(y + n.h / 2, n.want ?? y); y = n.cy + n.h / 2 + mg; }); let b = H - 4; for (let i = A.length - 1; i >= 0; i--) { A[i].cy = Math.min(A[i].cy, b - A[i].h / 2); b = A[i].cy - A[i].h / 2 - mg; }
  }; place(L, -1); place(R, 1);
  const edgeAt = (n, tx, ty) => { const dx = tx - n.cx, dy = ty - n.cy; if (n.kind === 'actor') { const hw = Math.min(n.w / 2 + 3, 22), k = Math.abs(dx) * 26 > Math.abs(dy) * hw ? hw / Math.abs(dx || 1) : (n.h / 2) / Math.abs(dy || 1); return [n.cx + dx * k, n.cy - 9 + dy * k * .6]; } const k = 1 / Math.sqrt((dx * dx) / (n.w * n.w / 4) + (dy * dy) / (n.h * n.h / 4)); return [n.cx + dx * k, n.cy + dy * k]; };
  let s = rect(bx, 6, bw, H - 10, { r: 4, f: '#fbfcfe', s: '#73808e', sw: 1.3 }) + T(bx + bw / 2, 23, o.subject, { w: 700, z: 11.5 }), over = ''; const lab = [];
  for (const l of links) {
    const A = l.a, B = l.b, away = Math.abs(A.cx - B.cx) > 60; let p1, p2;
    if (A.kind === 'actor' && B.kind === 'actor' && !away) { const up = A.cy > B.cy; p1 = [A.cx, up ? A.cy - A.h / 2 - 2 : A.cy + A.h / 2 + 1]; p2 = [B.cx, up ? B.cy + B.h / 2 + 1 : B.cy - B.h / 2 - 2]; }
    else { // between columns a line ends at the side point of an ellipse, so it never runs behind its neighbours
      const vx = (n, m) => [n.cx + Math.sign(m.cx - n.cx) * n.w / 2, n.cy], side = (n, m) => away && (n.kind === 'uc' || (m.kind === 'actor' && n.kind === 'main')); if (side(A, B)) p1 = vx(A, B); if (side(B, A)) p2 = vx(B, A);
      const tA = p1 || [A.cx, A.kind === 'actor' ? A.cy - 9 : A.cy], tB = p2 || [B.cx, B.kind === 'actor' ? B.cy - 9 : B.cy]; p1 ||= edgeAt(A, ...tB); p2 ||= edgeAt(B, ...tA);
    // keep the lines of a goal that has neighbours above and below inside its middle band
      const band = (n, p) => { const col = C.find(c => c.includes(n)); if (n.kind !== 'main' || !away || !col || col.length < 2) return p; const lim = n.h / 2 * .5, dy = Math.max(-lim, Math.min(lim, p[1] - n.cy)), other = n === A ? B : A; return [n.cx + Math.sign(other.cx - n.cx) * n.w / 2 * Math.sqrt(1 - (dy * dy) / (n.h * n.h / 4)), n.cy + dy]; };
      p1 = band(A, p1); p2 = band(B, p2);
    }
    const [x1, y1] = p1, [x2, y2] = p2, act = A.kind === 'actor' ? A : B.kind === 'actor' ? B : null, c = act && l.k === '--' ? (o.colors?.[act.id] ? EDGE[o.colors[act.id]] : '#4b5866') : LINE;
    s += line(x1.toFixed(1), y1.toFixed(1), x2.toFixed(1), y2.toFixed(1), { s: c, sw: 1.2, d: l.k === 'inc' || l.k === 'ext' || l.k === 'dep' ? '5 3.5' : '' }); if (l.k === 'gen') s += head(x2, y2, x2 - x1, y2 - y1, 'tri'); if (l.k === 'inc' || l.k === 'ext' || l.k === 'dep') s += head(x2, y2, x2 - x1, y2 - y1, 'open');
    if (l.k === 'inc' || l.k === 'ext' || l.t) { const ls = [...(l.k === 'inc' ? ['«include»'] : l.k === 'ext' ? ['«extend»'] : []), ...(l.t ? wrap(l.t, o.tw || 112, 9.2) : [])]; lab.push({ x1, y1, x2, y2, ls, w: wide(ls, 9.4) + 4, h: ls.length * 11.4 }); }
  }
  const done = []; for (const b of lab) { let best; for (const t of [.5, .42, .58, .34, .66, .26, .74]) { const vert = Math.abs(b.x2 - b.x1) < 24, cx = b.x1 + (b.x2 - b.x1) * t + (vert ? b.w / 2 + 5 : 0), cy = b.y1 + (b.y2 - b.y1) * t, r = { x: cx - b.w / 2, y: cy - b.h / 2, w: b.w, h: b.h }; let c = Math.abs(t - .5) * 10; for (const d of done) if (hit(r, d, 2)) c += 100; for (const n of Object.values(items)) if (n.kind !== 'actor' && hit(r, { x: n.cx - n.w / 2 + 6, y: n.cy - n.h / 2 + 3, w: n.w - 12, h: n.h - 6 })) c += 60; if (!best || c < best.c) best = { ...r, c, cx, cy }; } if (best.c >= 60) warn(`use case label ${b.ls.join(' ')}`); done.push(best); over += `<rect x="${best.x}" y="${best.y}" width="${best.w}" height="${best.h}" fill="#fbfcfe" opacity=".94"/>` + TC(best.cx, best.cy, b.ls, { z: 9.4, lh: 11.4, c: '#3a4552' }); }
  for (const n of Object.values(items)) { if (n.kind === 'actor') { const c = o.colors?.[n.id] ? EDGE[o.colors[n.id]] : LINE; s += stick(n.cx, n.cy - n.h / 2, c) + n.lines.map((l, i) => T(n.cx, n.cy - n.h / 2 + 57 + i * 13, l, { z: 10.8, w: 700, halo: true })).join(''); } else { const t = n.kind === 'main' ? 'amber' : 'blue'; s += `<ellipse cx="${n.cx}" cy="${n.cy}" rx="${n.w / 2}" ry="${n.h / 2}" fill="${TINT[t]}" stroke="${EDGE[t]}" stroke-width="1.25"/>` + TC(n.cx, n.cy - (n.sub.length ? n.sub.length * 5.5 : 0), n.lines, { z, w: n.kind === 'main' ? 700 : 500, lh: 13.4 }) + (n.sub.length ? TC(n.cx, n.cy + n.lines.length * 6.7 + 1, n.sub, { z: 9, lh: 11, c: SOFT }) : ''); } }
  return frame(s + over, W, H, 'uc', o.name);
}

/* =====================================================================
   communication(): objects at given spots, numbered messages on links
   ===================================================================== */
function communication(o) {
  const nodes = {}, list = []; const [sx, sy] = o.scale || [230, 150];
  for (const raw of o.nodes) { const [id, kind, name, px, py] = raw.split('|').map(s => s.trim()), lines = name.split('\\n'), n = { id, kind, lines, cx: +px * sx, cy: +py * sy }; if (kind === 'a') { n.w = Math.max(44, wide(lines, 10.8, 700)); n.h = 48 + lines.length * 13; } else { n.w = Math.max(96, wide(lines, 10.8, 700) + 18); n.h = 22 + lines.length * 13.4; } n.x = n.cx - n.w / 2; n.y = n.cy - n.h / 2; nodes[id] = n; list.push(n); }
  const links = {}; let no = 0; for (const raw of o.msgs.trim().split('\n')) { const m = raw.trim().match(/^(\w+)\s*(-->|>)\s*(\w+)\s*:\s*(?:(\d[\w.]*)\s+)?(.*)$/); if (!m || !nodes[m[1]] || !nodes[m[3]]) { warn('msg ' + raw); continue; } const num = m[4] || String(++no); if (m[4]) no = parseInt(m[4]); const key = [m[1], m[3]].sort().join('~'); (links[key] ||= { a: m[1], b: m[3], ms: [] }).ms.push({ from: m[1], to: m[3], ret: m[2] === '-->', t: `${num}: ${m[5]}` }); }
  const segs = [], cut = (n, tx, ty) => { const dx = tx - n.cx, dy = ty - n.cy, k = Math.min((n.w / 2 + 2) / Math.abs(dx || 1e-6), (n.h / 2 + 2) / Math.abs(dy || 1e-6)); return [n.cx + dx * k, n.cy + dy * k]; }; let s = '';
  for (const l of Object.values(links)) { const A = nodes[l.a], B = nodes[l.b]; if (A === B) { l.self = 1; continue; } l.p = cut(A, B.cx, B.cy); l.q = cut(B, A.cx, A.cy); segs.push(l); }
  const lineHit = (l, r) => { let c = 0; for (let t = 0; t <= 1.001; t += .025) { const x = l.p[0] + (l.q[0] - l.p[0]) * t, y = l.p[1] + (l.q[1] - l.p[1]) * t; if (x > r.x - 2 && x < r.x + r.w + 2 && y > r.y - 2 && y < r.y + r.h + 2) c++; } return c; };
  const far = (g, x, y) => { const dx = g.q[0] - g.p[0], dy = g.q[1] - g.p[1], t = Math.max(0, Math.min(1, ((x - g.p[0]) * dx + (y - g.p[1]) * dy) / (dx * dx + dy * dy))); return Math.hypot(x - g.p[0] - t * dx, y - g.p[1] - t * dy); };
  const taken = [], texts = []; let minX = Math.min(...list.map(n => n.x)), minY = Math.min(...list.map(n => n.y)), maxX = Math.max(...list.map(n => n.x + n.w)), maxY = Math.max(...list.map(n => n.y + n.h));
  for (const l of Object.values(links).sort((a, b) => b.ms.length - a.ms.length)) {
    const rows = l.ms.flatMap(m => wrap(m.t, o.mw || 178, 10.2).map((t, i) => ({ t, m: i ? null : m }))), w = wide(rows.map(r => r.t), 10.2) + 24, h = rows.length * 13.2; let best; const A = nodes[l.a], B = nodes[l.b], c = [];
    if (l.self) { for (const up of [-1, 1]) for (const f of [0, 1, -1]) { const sx = A.cx + f * (A.w / 2 - 20), loopR = { x: sx - 17, y: up < 0 ? A.y - 20 : A.y + A.h + 2, w: 34, h: 18 }, pen = segs.reduce((v, g) => v + lineHit(g, loopR), 0) * 20; for (const d of [0, f * w / 2 || w / 3, -(w / 3)]) c.push([sx + d, A.cy + up * (A.h / 2 + 24 + h / 2), pen + Math.abs(d) * .04 + (f ? 1 : 0) + (up > 0 ? 1 : 0), { up, sx }]); } }
    else { const dx = l.q[0] - l.p[0], dy = l.q[1] - l.p[1], n = Math.hypot(dx, dy), px = -dy / n, py = dx / n; for (let t = .2; t <= .81; t += .05) for (const sd of [1, -1]) for (const e of [0, 6, 14, 26, 40, 60]) { const off = Math.abs(px) * w / 2 + Math.abs(py) * h / 2 + 7 + e; c.push([l.p[0] + dx * t + px * off * sd, l.p[1] + dy * t + py * off * sd, Math.abs(t - .5) * 24 + e * .9]); } }
    for (const [cx, cy, k, lp] of c) { const r = { x: cx - w / 2, y: cy - h / 2, w, h, lp }; let sc = k; for (const n of list) if (hit(r, n, 5)) sc += 400; for (const q of taken) if (hit(r, q, 5)) sc += 400; for (const g of segs) sc += lineHit(g, r) * (g === l ? 12 : 22); if (!l.self) { const own = far(l, cx, cy); for (const g of segs) if (g !== l && far(g, cx, cy) < own * 1.25) sc += 24; } if (r.x < minX - 60 || r.x + r.w > maxX + 60 || r.y < minY - 70 || r.y + r.h > maxY + 70) sc += 60; if (!best || sc < best.sc) best = { ...r, sc }; }
    if (l.self) Object.assign(l, best.lp);
    if (best.sc >= 100) warn(`messages on ${l.a}~${l.b} collide (${best.sc.toFixed(0)})`); taken.push(best);
    rows.forEach((r, i) => { const y = best.y + i * 13.2 + 10; if (r.m) { let ang; if (l.self) ang = l.up < 0 ? 90 : -90; else { const f = nodes[r.m.from], t = nodes[r.m.to]; ang = Math.atan2(t.cy - f.cy, t.cx - f.cx) * 180 / Math.PI; } texts.push(`<g transform="translate(${best.x + 9} ${y - 3.6}) rotate(${ang.toFixed(1)})">${line(-7, 0, 6, 0, { s: EDGE.blue, sw: 1.3, d: r.m.ret ? '3 2' : '' })}${head(7.5, 0, 1, 0, r.m.ret ? 'open' : 'solid', EDGE.blue).replace(/9\.5|9/g, m => m)}</g>`); } texts.push(T(best.x + 22, y, r.t, { z: 10.2, a: 'start', c: r.m?.ret ? '#4a5663' : INK })); });
    if (l.self) { const x = l.sx, y = A.cy + l.up * A.h / 2; s += `<path d="M${x - 16} ${y}v${l.up * 18}h32v${-l.up * 18}" fill="none" stroke="${LINE}" stroke-width="1.2"/>`; }
  }
  for (const l of segs) s += line(l.p[0], l.p[1], l.q[0], l.q[1], { sw: 1.25 });
  for (const n of list) { if (n.kind === 'a') s += stick(n.cx, n.y) + n.lines.map((l, i) => T(n.cx, n.y + 57 + i * 13, l, { z: 10.8, w: 700 })).join(''); else { const [st, t] = STEREO[n.kind]; s += rect(n.x, n.y, n.w, n.h, { f: TINT[t], s: EDGE[t], sw: 1.2 }) + T(n.cx, n.y + 12.5, `«${st}»`, { z: 9.3, c: SOFT }) + n.lines.map((l, i) => T(n.cx, n.y + 26.5 + i * 13.4, l, { z: 10.8, w: 700 })).join(''); } }
  s += texts.join(''); for (const b of taken) { minX = Math.min(minX, b.x); minY = Math.min(minY, b.y); maxX = Math.max(maxX, b.x + b.w); maxY = Math.max(maxY, b.y + b.h); } const m = 14;
  return frame(`<g transform="translate(${m - minX} ${m - minY})">${s}</g>`, maxX - minX + 2 * m, maxY - minY + 2 * m, 'comm', o.name);
}
