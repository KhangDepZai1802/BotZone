// Reads the Playwright JSON report (and optional UxChecks flow results), then
//  1) sets the "Trạng thái" cell of every case row in cases/**/*.md whose ID ran,
//  2) rewrites the auto section of PROGRESS.md (counts per case file),
//  3) appends one line to RUNS.md.
// Usage: node tests/business-flows/tools/summarize.mjs [--note "text"] [--no-run-log]
import { readFileSync, writeFileSync, existsSync, readdirSync, statSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const suite = path.resolve(here, '..');
const root = path.resolve(suite, '..', '..');
const args = process.argv.slice(2);
const note = args.includes('--note') ? args[args.indexOf('--note') + 1] : '';
const reportPath = path.join(root, 'test-results', 'business-flows', 'results.json');
const uxPath = path.join(root, 'test-results', 'business-flows', 'ux-flows.json');

const ICON = { pass: '✅', fail: '❌', skip: '⛔', flaky: '⚠️' };
const results = new Map(); // id -> { status, projects: Set, error }
function record(id, status, project, error) {
  const cur = results.get(id) ?? { status: 'pass', projects: new Set(), error: '' };
  cur.projects.add(project);
  const rank = { pass: 0, flaky: 1, skip: 2, fail: 3 };
  if (rank[status] > rank[cur.status]) { cur.status = status; if (error) cur.error = error; }
  results.set(id, cur);
}

let stats = null, started = '';
if (existsSync(reportPath)) {
  const report = JSON.parse(readFileSync(reportPath, 'utf8'));
  stats = report.stats; started = report.stats?.startTime ?? '';
  const walk = suiteNode => {
    for (const spec of suiteNode.specs ?? []) {
      const id = spec.title.match(/\[([A-Z0-9-]+)\]/)?.[1];
      if (!id) continue;
      for (const t of spec.tests) {
        const last = t.results.at(-1);
        const status = t.status === 'expected' ? 'pass' : t.status === 'skipped' ? 'skip' : t.status === 'flaky' ? 'flaky' : 'fail';
        record(id, status, t.projectName, (last?.error?.message ?? '').split('\n')[0].slice(0, 160));
      }
    }
    for (const child of suiteNode.suites ?? []) walk(child);
  };
  for (const s of report.suites ?? []) walk(s);
}
if (existsSync(uxPath)) {
  // UxChecks --flows-* writes [{ id, passed, detail }]
  for (const r of JSON.parse(readFileSync(uxPath, 'utf8'))) record(r.id, r.passed ? 'pass' : 'fail', 'winforms', r.detail ?? '');
}

const caseFiles = [];
const collect = dir => { for (const f of readdirSync(dir)) { const p = path.join(dir, f); if (statSync(p).isDirectory()) collect(p); else if (f.endsWith('.md')) caseFiles.push(p); } };
collect(path.join(suite, 'cases'));

const perFile = [];
const seen = new Set();
for (const file of caseFiles.sort()) {
  const text = readFileSync(file, 'utf8');
  const nl = text.includes('\r\n') ? '\r\n' : '\n';
  const lines = text.split(/\r?\n/);
  let statusCol = -1;
  const counts = { total: 0, pass: 0, fail: 0, skip: 0, todo: 0, written: 0 };
  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    if (!line.startsWith('|')) { statusCol = line.trim() === '' ? statusCol : -1; continue; }
    const cells = line.split('|').slice(1, -1).map(c => c.trim());
    if (cells.includes('Trạng thái')) { statusCol = cells.indexOf('Trạng thái'); continue; }
    if (statusCol < 0 || /^-+$/.test(cells[0].replace(/:/g, ''))) continue;
    const id = cells[0].replace(/`/g, '');
    if (!/^[A-Z0-9]+(-[A-Z0-9]+)+$/.test(id)) continue;
    counts.total++; seen.add(id);
    const r = results.get(id);
    if (r) cells[statusCol] = ICON[r.status];
    const cell = cells[statusCol];
    if (cell.startsWith('✅')) counts.pass++; else if (cell.startsWith('❌')) counts.fail++;
    else if (cell.startsWith('⛔')) counts.skip++; else if (cell.startsWith('🟨')) counts.written++; else counts.todo++;
    lines[i] = '| ' + cells.join(' | ') + ' |';
  }
  writeFileSync(file, lines.join(nl));
  perFile.push({ file: path.relative(suite, file).replace(/\\/g, '/'), ...counts });
}

const notDocumented = [...results.keys()].filter(id => !seen.has(id));
const failing = [...results.entries()].filter(([, r]) => r.status === 'fail');

const total = perFile.reduce((a, f) => ({ total: a.total + f.total, pass: a.pass + f.pass, fail: a.fail + f.fail, skip: a.skip + f.skip, todo: a.todo + f.todo, written: a.written + f.written }), { total: 0, pass: 0, fail: 0, skip: 0, todo: 0, written: 0 });
const table = [
  `Cập nhật tự động lúc ${new Date().toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' })} từ lần chạy ${started ? new Date(started).toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' }) : '—'}.`,
  '',
  `**Tổng: ${total.total} case · ✅ ${total.pass} · ❌ ${total.fail} · ⛔ ${total.skip} · 🟨 ${total.written} · ⬜ ${total.todo}**`,
  '',
  '| File case | Tổng | ✅ | ❌ | ⛔ | 🟨 | ⬜ |',
  '| --- | --- | --- | --- | --- | --- | --- |',
  ...perFile.map(f => `| [${f.file}](${f.file}) | ${f.total} | ${f.pass} | ${f.fail} | ${f.skip} | ${f.written} | ${f.todo} |`),
  '',
  failing.length ? '**Case đang fail:**' : '**Không có case fail trong lần chạy gần nhất.**',
  ...failing.map(([id, r]) => `- \`${id}\` (${[...r.projects].join(', ')}): ${r.error.replace(/\|/g, '/')}`),
  ...(notDocumented.length ? ['', `**Có trong code nhưng chưa có dòng trong file case:** ${notDocumented.map(i => '`' + i + '`').join(', ')}`] : []),
].join('\n');

const progressPath = path.join(suite, 'PROGRESS.md');
const progress = readFileSync(progressPath, 'utf8');
const updated = progress.replace(/<!-- auto:start -->[\s\S]*<!-- auto:end -->/, `<!-- auto:start -->\n${table}\n<!-- auto:end -->`);
writeFileSync(progressPath, updated);

if (!args.includes('--no-run-log') && stats) {
  const runsPath = path.join(suite, 'RUNS.md');
  const envJson = path.join(root, '.tmp', 'e2e', 'env.json');
  const env = existsSync(envJson) ? JSON.parse(readFileSync(envJson, 'utf8').replace(/^﻿/, '')) : {};
  const projects = [...new Set([...results.values()].flatMap(r => [...r.projects]))].join(', ');
  const line = `| ${new Date(started).toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' })} | ${projects} | ${stats.expected} | ${stats.unexpected} | ${stats.flaky} | ${stats.skipped} | ${Math.round(stats.duration / 1000)} s | API ${env.apiInfrastructureSha ?? '—'} | ${note.replace(/\|/g, '/')} |`;
  writeFileSync(runsPath, readFileSync(runsPath, 'utf8').replace(/\s*$/, '') + '\n' + line + '\n');
}
console.log(`Summarized ${results.size} case ids; ${failing.length} failing; ${notDocumented.length} not documented.`);
