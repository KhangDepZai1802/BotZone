/* Turns the registered figures into A4 pages: cover, contents, chapters, one page per diagram, traceability matrix. */
const chapters = [], matrix = {};
const chapter = (no, title, kind, intro, legend) => chapters.push({ no, title, kind, intro, legend, figs: [] });
/** fig({id, title, draw, text, points, src, uc:[...]}) */
const fig = f => chapters[chapters.length - 1].figs.push(f);
const rich = s => esc(s).replace(/`([^`]+)`/g, '<code>$1</code>').replace(/\*\*([^*]+)\*\*/g, '<b>$1</b>').replace(/(^|[\s(])_([^\s_][^_]*(?:_[a-z]+)*)_(?=[\s.,;:)]|$)/g, '$1<i>$2</i>');
const el = (cls, html, tag = 'div') => { const d = document.createElement(tag); d.className = cls; d.innerHTML = html; return d; };
const LAND = { w: 1122.5, h: 793.7 }, PORT = { w: 793.7, h: 1122.5 }, MX = 38, HEAD = 74, FOOT = 34;

function noteHtml(f) {
  return `<p class="lead">${rich(f.text)}</p>${f.points?.length ? `<ul>${f.points.map(p => `<li>${rich(p)}</li>`).join('')}</ul>` : ''}${f.src ? `<p class="src"><b>In the code:</b> ${rich(f.src)}</p>` : ''}`;
}
function measure(html, cls, width) { const d = el('note ' + cls, html); d.style.cssText = `position:absolute;visibility:hidden;width:${width}px`; document.body.append(d); const h = d.getBoundingClientRect().height; d.remove(); return h; }

function figurePage(ch, f, no) {
  current = `${no} ${f.title}`; let g; try { g = f.draw(); } catch (e) { warn('FAILED ' + e.stack.split('\n').slice(0, 3).join(' ')); g = { w: 200, h: 100, svg: '' }; }
  const html = noteHtml(f), side = 226, opts = [], lw = LAND.w - 2 * MX, pw = PORT.w - 2 * MX, hWide = measure(html, 'below wide', lw), hPort = measure(html, 'below', pw);
  for (const v of [g].flat()) { // a drawing may offer several widths; the one that prints largest wins
    const add = (page, cls, aw, ah, bias) => opts.push({ g: v, page, cls, aw, ah, k: Math.min(aw / v.w, ah / v.h, f.max || 1.12), bias });
    if (f.page !== 'port') { add('land', 'below', lw, LAND.h - HEAD - FOOT - hWide - 14, 1); add('land', 'side', lw - side - 18, LAND.h - HEAD - FOOT - 6, .99); }
    if (f.page !== 'land') add('port', 'below', pw, PORT.h - HEAD - FOOT - hPort - 14, .97);
  }
  const best = opts.filter(o => !f.note || o.cls === f.note).sort((a, b) => b.k * b.bias - a.k * a.bias)[0]; g = best.g;
  if (best.k < .74) warn(`small: scale ${best.k.toFixed(2)} (${g.w.toFixed(0)}x${g.h.toFixed(0)})`);
  const p = el(`page ${best.page}`, `<header><span class="no">Figure ${no}</span><h2>${esc(f.title)}</h2><span class="kind">${esc(f.kind || ch.kind)}</span></header>
   <main class="${best.cls}"><div class="art" style="width:${best.aw}px;height:${best.cls === 'below' ? (g.h * best.k + (best.ah - g.h * best.k) * .35).toFixed(1) : best.ah}px">${g.svg.replace('<svg ', `<svg width="${(g.w * best.k).toFixed(1)}" height="${(g.h * best.k).toFixed(1)}" `)}</div><div class="note ${best.cls}${best.page === 'land' ? ' wide' : ''}">${html}</div></main>`, 'section');
  p.id = 'f' + no.replace('.', '-'); f.no = no; f.scale = best.k; f.size = [g.w, g.h]; return p;
}
function build(meta) {
  const root = document.getElementById('book'), pages = [], all = [];
  for (const c of chapters) { const cp = { chapter: c, node: null }; pages.push(cp); c.figs.forEach((f, i) => { const node = figurePage(c, f, `${c.no}.${i + 1}`); pages.push({ fig: f, node, chapter: c }); all.push(f); }); }
  // contents: how many pages will it take?
  const per = 47, rows = []; for (const c of chapters) { rows.push({ c }); for (const f of c.figs) rows.push({ f }); } if (meta.matrix) rows.push({ x: meta.matrix.title, id: 'matrix' });
  const cols = Math.ceil(rows.length / per), tocPages = Math.ceil(cols / 2), first = 1 + tocPages + 1; let n = first; if (meta.intro) { meta.introPage = n; n += meta.intro.length; }
  for (const p of pages) { p.page = n; if (p.fig) p.fig.page = n; else p.chapter.page = n; n++; } const matrixPage = n;
  const out = []; out.push(el('page port cover', typeof meta.cover === 'function' ? meta.cover(all) : meta.cover, 'section'));
  for (let t = 0; t < tocPages; t++) {
    const col = k => rows.slice((t * 2 + k) * per, (t * 2 + k + 1) * per).map(r => r.c ? `<a class="tc" href="#c${r.c.no}"><span>${r.c.no}</span><b>${esc(r.c.title)}</b><i></i><em>${r.c.page}</em></a>` : r.f ? `<a class="tf" href="#f${r.f.no.replace('.', '-')}"><span>${r.f.no}</span>${esc(r.f.title)}<i></i><em>${r.f.page}</em></a>` : `<a class="tc" href="#${r.id}"><span></span><b>${esc(r.x)}</b><i></i><em>${matrixPage}</em></a>`).join('');
    out.push(el('page port toc', `<header><h2>Contents${tocPages > 1 ? ` (${t + 1}/${tocPages})` : ''}</h2></header><main class="cols"><div>${col(0)}</div><div>${col(1)}</div></main>`, 'section'));
  }
  for (const h of meta.intro || []) out.push(el('page port text', typeof h === 'function' ? h(all) : h, 'section'));
  for (const p of pages) {
    if (p.node) { out.push(p.node); continue; } const c = p.chapter; current = 'chapter ' + c.no; const l = c.legend ? c.legend() : null;
    const s = el('page port chap', `<header><span class="no">Chapter ${c.no}</span><h2>${esc(c.title)}</h2></header><main><div class="intro">${c.intro.map(t => `<p>${rich(t)}</p>`).join('')}</div>${l ? `<h3>Notation used in this chapter</h3><div class="legend">${l.svg.replace('<svg ', `<svg width="${Math.min(716, l.w).toFixed(0)}" `)}</div>` : ''}<h3>Diagrams in this chapter</h3><table class="list${c.figs.length > 26 ? ' two' : ''}">${c.figs.map(f => `<tr><td><a href="#f${f.no.replace('.', '-')}">${f.no}</a></td><td>${esc(f.title)}</td><td>${f.page}</td></tr>`).join('')}</table></main>`, 'section'); s.id = 'c' + c.no; out.push(s);
  }
  if (meta.matrix) for (const [i, h] of meta.matrix.pages(all).entries()) { const s = el(`page ${meta.matrix.page || 'port'} matrix`, h, 'section'); if (!i) s.id = 'matrix'; out.push(s); }
  out.forEach((p, i) => { if (i) p.append(el('foot', `<span>${esc(meta.footer)}</span><span>${i + 1}</span>`, 'footer')); root.append(p); });
  for (const p of out) { const m = p.querySelector('main'); if (m && m.scrollHeight > m.clientHeight + 1) problems.push(`page overflow: ${p.id || p.className} ${m.scrollHeight}>${m.clientHeight}`); }
  return { pages: out.length, figures: all.map(f => ({ no: f.no, title: f.title, page: f.page, scale: +f.scale.toFixed(2), size: f.size.map(Math.round) })), problems: [...new Set(problems)] };
}
