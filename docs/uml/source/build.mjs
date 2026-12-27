// Draws every UML figure in Chromium and prints docs/uml/BotZone_UML_Diagrams.pdf.
// Run from the repository root: node docs/uml/source/build.mjs [--only 3.2,4] [--out file.pdf]
import { chromium } from '@playwright/test';
import { existsSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readModel } from './model.mjs';
const here = dirname(fileURLToPath(import.meta.url)), arg = n => { const i = process.argv.indexOf(n); return i < 0 ? null : process.argv[i + 1]; };
const read = f => readFileSync(join(here, f), 'utf8'), out = arg('--out') || join(here, '..', 'BotZone_UML_Diagrams.pdf');
const files = readdirSync(join(here, 'diagrams')).filter(f => f.endsWith('.js')).sort(), only = arg('--files');
const scripts = ['engine.js', 'book.js', ...files.filter(f => !only || only.split(',').some(p => f.startsWith(p))).map(f => 'diagrams/' + f), 'meta.js'];
// Names on the cover come from authors.local.json, which stays out of the repository.
const local = join(here, 'authors.local.json'), authors = existsSync(local) ? JSON.parse(readFileSync(local, 'utf8')) : null;
const html = `<!doctype html><html lang="en"><meta charset="utf-8"><title>BotZone – UML Diagrams</title><style>${read('book.css')}</style><body><div id="book"></div><script>const MODEL = ${JSON.stringify(readModel(join(here, '../../..')))}, AUTHORS = ${JSON.stringify(authors)};</script>${scripts.map(f => `<script>${read(f).replace(/<\/script/g, '<\\/script')}\n//# sourceURL=${f}</script>`).join('\n')}</body></html>`;
// The installed Chrome prints the pages; nothing is downloaded.
const browser = await chromium.launch({ channel: process.env.UML_BROWSER || 'chrome' }), page = await browser.newPage();
page.on('pageerror', e => console.error('PAGE ERROR', e.stack || e)); page.on('console', m => console.log(m.text()));
await page.setContent(html); await page.evaluate(() => document.fonts.ready);
const report = await page.evaluate(() => build(META));
await page.pdf({ path: out, preferCSSPageSize: true, printBackground: true, outline: true, tagged: true });
await browser.close();
if (arg('--report')) writeFileSync(arg('--report'), JSON.stringify(report, null, 1));
console.log(`${report.figures.length} figures, ${report.pages} pages -> ${out}`);
const small = report.figures.filter(f => f.scale < .8); if (small.length) console.log('scale < 0.80: ' + small.map(f => `${f.no} (${f.scale}, ${f.size.join('x')})`).join(', '));
console.log(report.problems.length ? `${report.problems.length} layout problems:\n` + report.problems.join('\n') : 'no layout problems');
