chapter(10, 'Other UML diagrams', 'Other UML diagrams', [
  'UML 2 has fourteen kinds of diagrams. Nine are shown in the chapters 1 to 9. This chapter adds the remaining five, so that the collection is complete:',
  '**Package diagram** (how the source code is divided), **composite structure diagram** (the inner parts of one class or program), **interaction overview diagram** (how several sequence diagrams follow each other), **timing diagram** (states along a time axis) and **profile diagram** (the stereotypes used in this document).']);

fig({
  title: 'Package diagram: source code', uc: ALL, kind: 'Package diagram', max: 1.1,
  text: 'The packages of the source code and which package uses which other one.',
  points: ['The Windows application knows only the contracts, never the infrastructure. It cannot skip the API by mistake.', 'The storefront is written in TypeScript and has no compile-time link to the .NET code. It uses the API over HTTP.', 'No two packages depend on each other in a circle.'],
  src: '`BotZone.slnx`, `src/*/*.csproj`, `src/app`, `src/components`, `src/lib`',
  draw: () => { const P = (name, tint, a) => ({ type: 'pkg', name, tint, a, minw: 132 }); return graph({ tag: 'pkg', name: 'BotZone source code', margin: 22, gx: [84, 40, 40, 64], gy: [58, 58, 44, 62], nodes: {
    ap: P('app', 'blue', ['routes, layout, proxy']), cp: P('components', 'blue', ['pages and controls']), lb: P('lib', 'blue', ['proxy, money, types']),
    wf: P('BotZone.Admin.WinForms', 'amber', ['forms, pages, controls']), api: P('BotZone.Api', 'violet', ['endpoints, sign in, worker']),
    sv: P('Services', 'violet', ['business rules']), iv: P('Invoices', 'violet', ['query, filter, export']), sd: P('Seeding', 'grey', ['demo data, photos']), dt: P('Data', 'green', ['database context']), en: P('Data.Entities', 'green', ['86 classes']), mg: P('Data.Migrations', 'green', ['database versions']), ct: P('BotZone.Contracts', 'teal', ['actor, commands, invoice types']) },
    grid: { ap: [0, 0], cp: [0, 1], lb: [0, 2], api: [2, 0], wf: [4, 0], sd: [1, 1], sv: [2, 1], iv: [3, 1], mg: [1, 2], dt: [2, 2], en: [3, 2], ct: [2, 3] },
    groups: { W: { name: 'Storefront (TypeScript)', of: ['ap', 'cp', 'lb'], tint: 'white', top: 34, pad: 16 }, INF: { name: 'BotZone.Infrastructure', of: ['sd', 'sv', 'iv', 'mg', 'dt', 'en'], tint: 'white', top: 34, pad: 18 } },
    edges: ['ap ..> cp : «import»', 'cp ..> lb : «import»', 'ap ..> api : «use» HTTP', 'wf ..> api : «use» HTTP', 'api ..> sv : «import»', 'api ..> iv : @RB>T', 'sd ..> sv', 'sv ..> dt', 'iv ..> dt : @B>TR', 'dt ..> en', 'mg ..> dt', 'dt ..> ct : «import»', 'wf ..> ct : «import» @B>R'] }); },
});

fig({
  title: 'Composite structure diagram: one command in the API', uc: ['UC-05', 'UC-06', 'UC-11', 'UC-12', 'UC-13', 'UC-14', 'UC-17', 'UC-18', 'UC-21'], kind: 'Composite structure diagram', max: 1.1,
  text: 'The objects that ASP.NET Core creates for one request to `/api/commands`, and how they are connected.',
  points: ['The small squares on the border are ports: here the request enters, here the API speaks to the database and to the file storage.', 'All services of one request share **the same** `SqlStore` and the same database context. This is why one command is one transaction.', 'The parts live as long as the request; the next request gets new ones.'],
  src: '`Program.cs` (`AddScoped`), constructors in `src/BotZone.Infrastructure/Services`',
  draw: () => { const P = (name, tint) => ({ name, tint, minw: 148, minh: 34 }), Q = (name, la) => ({ type: 'port', name, la }); return graph({ tag: 'composite structure', name: 'BotZone.Api, scope of one request', margin: 46, gx: [12, 84, 84, 72, 12], gy: 40, stretch: false, nodes: {
    p0: Q('HTTP', 'end'), p1: Q('SQL', 'start'), p2: Q('files', 'start'),
    ep: P('endpoint: /api/commands', 'violet'), cs: P('commands: CommandService', 'violet'), inv: P('inventory: InventoryService', 'blue'), co: P('commerce: CommerceService', 'blue'), as: P('afterSales: AfterSalesService', 'blue'), la: P('landing: LandingService', 'blue'), md: P('media: MediaService', 'blue'), sq: P('sql: SqlStore', 'green'), db: P('db: BotZoneDbContext', 'green') },
    grid: { p0: [0, 1], ep: [1, 1], cs: [1, 2], inv: [2, 0], co: [2, 1], as: [2, 2], la: [2, 3], md: [3, 3], sq: [3, 1], db: [4, 1], p1: [5, 1], p2: [5, 3] },
    groups: { B: { name: 'request scope: BotZone.Api', of: ['ep', 'cs', 'inv', 'co', 'as', 'la', 'md', 'sq', 'db'], tint: 'white', top: 36, pad: 20, bottom: 24 } },
    edges: ['p0 -- ep', 'ep -- cs', 'cs -- inv', 'cs -- co', 'cs -- as', 'cs -- la', 'cs -- sq : @B>B', 'as -- co', 'la -- md', 'inv -- sq', 'co -- sq', 'as -- sq', 'la -- sq : @RT>B', 'md -- sq', 'sq -- db', 'db -- p1', 'md -- p2'] }); },
});

fig({
  title: 'Interaction overview diagram: from order to completion', uc: ['UC-05', 'UC-06', 'UC-13', 'UC-14', 'UC-17'], kind: 'Interaction overview diagram', max: 1.1,
  text: 'The order in which the sequence diagrams of chapter 2 follow each other for one order.',
  points: ['Each frame with the word **ref** stands for a complete sequence diagram.', 'Between the frames the notation of the activity diagram is used: start, decision, end.', 'The only automatic step is the one of the background worker: it closes orders that are not paid in time.'],
  src: 'figures of chapter 2 with the same names',
  draw: () => { const R = name => ({ type: 'ref', name }), D = name => ({ type: 'dec', name }); return graph({ tag: 'interaction overview', name: 'From order to completion', margin: 20, gx: 66, gy: 40, nodes: {
    s: { type: 'start' }, a: R('UC-04 Manage Shopping Cart'), b: R('UC-05 Place Order (Checkout)'), d1: D('Prepaid?'), p: R('UC-06 Pay Order'), d2: D('Paid in time?'), w: R('Background worker: expire order'), x: { type: 'end' },
    c: R('UC-13 Process Orders: confirm, hand over'), d3: D('Delivered?'), r: R('UC-13 Process Orders: failed delivery'), d4: D('COD?'), m: R('UC-14 Record Payments'), d5: D('Problem within 14 days?'), rt: R('UC-17 Handle Returns & Refunds'), e: { type: 'end' }, y: { type: 'end' } },
    grid: { s: [0, 0], a: [1, 0], b: [2, 0], d1: [3, 0], p: [3, 1], d2: [2, 1], w: [1, 1], x: [0, 1], c: [2, 2], d3: [1, 2], r: [0, 2], y: [0, 3], d4: [1, 3], m: [2, 3], d5: [2, 4], rt: [3, 4], e: [2, 5] },
    edges: ['s --> a', 'a --> b', 'b --> d1', 'd1 --> p : [yes]', 'd1 --> c : [no] @R>R', 'p --> d2', 'd2 --> w : [no]', 'w --> x', 'd2 --> c : [yes]', 'c --> d3', 'd3 --> r : [no]', 'r --> y', 'd3 --> d4 : [yes]', 'd4 --> m : [yes]', 'd4 --> d5 : [no] @B>L', 'm --> d5', 'd5 --> rt : [yes]', 'd5 --> e : [no]', 'rt --> e : @B>R'] }); },
});

/** Timing diagram: one band per lifeline, its states as lines, time from left to right. */
function timing(o) {
  const L = 190, W0 = 620, sx = W0 / o.max, rowH = 24, X = t => L + t * sx; let y = 34, s = ''; const pos = {};
  for (const l of o.lines) {
    const h = l.states.length * rowH + 16; s += rect(0, y, L + W0 + 26, h, { f: '#fff', s: '#aab3bd' }) + rect(0, y, 92, h, { f: TINT[l.tint], s: '#aab3bd' }) + TC(46, y + h / 2, l.name.split('\n'), { w: 700, z: 10.5 });
    const Y = st => y + 8 + (l.states.indexOf(st) + .5) * rowH; pos[l.id] = Y; for (const st of l.states) if (st.trim()) s += T(L - 10, Y(st) + 3.5, st, { a: 'end', z: 10 }) + line(L, Y(st), L + W0 + 10, Y(st), { s: '#e4e8ec' });
    let d = ''; l.path.forEach(([t, st], i) => { const end = l.path[i + 1]?.[0] ?? o.max; if (!st) return; if (l.path[i - 1]?.[1]) d += `L${X(t)} ${Y(st)}`; else d += `M${X(t)} ${Y(st)}`; d += `L${X(end)} ${Y(st)}`; }); s += `<path d="${d}" fill="none" stroke="${EDGE[l.tint]}" stroke-width="2.6" stroke-linejoin="round"/>`; y += h + 10;
  }
  const bottom = y; s += line(L, bottom, L + W0 + 16, bottom) + head(L + W0 + 18, bottom, 1, 0, 'solid'); for (let t = 0; t <= o.max; t += o.step) s += line(X(t), bottom - 4, X(t), bottom + 4) + T(X(t), bottom + 17, String(t), { z: 10 }); s += T(L + W0 + 12, bottom + 31, o.unit, { a: 'end', z: 10, c: SOFT });
  o.events.forEach(e => { s += line(X(e.t), 26, X(e.t), bottom, { s: e.c || '#8a95a1', d: '4 4' }) + TC(X(e.t) + (e.dx || 0), 12, wrap(e.name, e.w || 92, 9.5), { z: 9.5, c: '#333d49', lh: 11.5 }); });
  if (o.limit) { const [a, b, t] = o.limit, yy = bottom - 6 - 4; s += line(X(a) + 2, yy, X(b) - 2, yy, { s: '#ad4350' }) + head(X(b), yy, 1, 0, 'open', '#ad4350') + head(X(a), yy, -1, 0, 'open', '#ad4350') + T((X(a) + X(b)) / 2, yy - 5, t, { z: 10, c: '#ad4350', w: 600, halo: true }); }
  return frame(s, L + W0 + 26, bottom + 36, 'timing', o.name);
}
fig({
  title: 'Timing diagram: payment in time', uc: ['UC-05', 'UC-06'], kind: 'Timing diagram', max: 1.1,
  text: 'A MoMo or Visa order that is paid and confirmed within the hold time of 15 minutes.',
  points: ['The minutes are an example; the limit of 15 minutes is the real rule for MoMo and Visa (bank transfer: 30 minutes, cash on delivery: 24 hours).', 'The device stays reserved from the order until the handover.', 'The voucher is only consumed when the money has arrived.'],
  src: '`CommerceService.Place / Payment / Handle`',
  draw: () => timing({ name: 'Order paid in time', max: 20, step: 5, unit: 'minutes after the order', limit: [0, 15, '{hold time ≤ 15 min}'], events: [{ t: 0, name: 'place_order' }, { t: 2, name: 'start_payment', dx: 14 }, { t: 5, name: 'record_payment (success)', dx: 12 }, { t: 11, name: 'confirm_order' }, { t: 15, name: 'end of hold time', c: '#ad4350' }], lines: [
    { id: 'o', name: 'Order', tint: 'blue', states: ['confirmed', 'pending'], path: [[0, 'pending'], [11, 'confirmed']] }, { id: 'p', name: 'Payment\nattempt', tint: 'teal', states: ['success', 'pending'], path: [[0, null], [2, 'pending'], [5, 'success']] }, { id: 'v', name: 'Voucher\nuse', tint: 'violet', states: ['consumed', 'reserved'], path: [[0, 'reserved'], [5, 'consumed']] }, { id: 'd', name: 'Device', tint: 'green', states: ['reserved', 'available', ' '], path: [[0, 'reserved']] }] }),
});
fig({
  title: 'Timing diagram: payment too late', uc: ['UC-05', 'UC-06', 'UC-17'], kind: 'Timing diagram', max: 1.1,
  text: 'The same order, but the customer confirms the payment only after the hold time.',
  points: ['The worker looks every 10 seconds, so the order expires at most a few seconds after the limit.', 'With the expiry the device is free for other customers again.', 'The late money is written down, but does not revive the order. The Owner refunds it and the order becomes _cancelled_.'],
  src: '`LocalWorker`, `CommerceService.Expire / Payment`, `AfterSalesService.Refund`',
  draw: () => timing({ name: 'Order paid too late', max: 40, step: 5, unit: 'minutes after the order', limit: [0, 15, '{hold time ≤ 15 min}'], events: [{ t: 0, name: 'place_order' }, { t: 9, name: 'start_payment' }, { t: 15, name: 'worker: Expire', c: '#ad4350' }, { t: 22, name: 'record_payment (success)' }, { t: 33, name: 'execute_refund' }], lines: [
    { id: 'o', name: 'Order', tint: 'blue', states: ['cancelled', 'reconciliation', 'expired', 'pending'], path: [[0, 'pending'], [15, 'expired'], [22, 'reconciliation'], [33, 'cancelled']] }, { id: 'p', name: 'Payment\nattempt', tint: 'teal', states: ['reconciliation', 'pending'], path: [[0, null], [9, 'pending'], [22, 'reconciliation']] }, { id: 'v', name: 'Voucher\nuse', tint: 'violet', states: ['released', 'reserved'], path: [[0, 'reserved'], [15, 'released']] }, { id: 'd', name: 'Device', tint: 'green', states: ['reserved', 'available', ' '], path: [[0, 'reserved'], [15, 'available']] }] }),
});

fig({
  title: 'Profile diagram: stereotypes of this document', uc: [], kind: 'Profile diagram', max: 1.1,
  text: 'A stereotype is a name in «guillemets» that gives a UML element a more exact meaning. This profile lists the ones used here.',
  points: ['The filled arrow means “extends”: the stereotype adds a meaning to this kind of UML element.', '`boundary`, `control` and `entity` come from the classic analysis model: screen or interface, flow of work, stored data.', 'The other stereotypes describe .NET and deployment details of BotZone.', 'Words such as «include», «extend», «import», «use», «manifest» and «deploy» on arrows are fixed UML keywords and not part of the profile.'],
  src: 'chapters 2, 3, 6, 8 and 9',
  draw: () => { const M = (name) => ({ name, st: 'metaclass', tint: 'grey', minw: 130 }), S = (name, a) => ({ name, st: 'stereotype', tint: 'violet', a, minw: 130 }); return graph({ tag: 'profile', name: 'BotZone notation', margin: 22, gx: 26, gy: [34, 34, 58, 34, 58, 34], stretch: false, nodes: {
    px: S('proxy', ['passes requests on']), wo: S('worker', ['works in the background']), db: S('database', ['stores the data']), fs: S('file system', ['stores the files']),
    cl: M('Class'), cm: M('Component'), nd: M('Node'), ar: M('Artifact'),
    bo: S('boundary', ['screen or interface']), co: S('control', ['flow of work']), en: S('entity', ['stored data']), st: S('static', ['no instance needed']), re: S('record', ['value type of C#']), vi: S('view', ['database view']), bg: S('background service', ['runs without a user']),
    li: S('library', ['ready-made package']), ex: S('external', ['not part of BotZone']), dv: S('device', ['computer']), ee: S('execution environment', ['runs programs']), ct: S('container', ['isolated server']), fo: S('folder', ['directory with files']) },
    grid: { bo: [0, 0], co: [1, 0], en: [2, 0], px: [3, 0], wo: [4, 0], cl: [2, 1], bg: [0, 2], st: [1, 2], re: [3, 2], vi: [4, 2], cm: [2.001, 3], li: [0, 4], ex: [1, 4], db: [3, 4], fs: [4, 4], nd: [1, 5], dv: [0, 6], ee: [1, 6], ct: [2, 6], ar: [4, 5], fo: [4, 6] },
    edges: ['bo |> cl : @B>T', 'co |> cl : @B>T', 'en |> cl : @B>T', 'px |> cl : @B>T', 'wo |> cl : @B>T', 'bg |> cl : @T>B', 're |> cl : @T>B', 'st |> cl : @T>B', 'vi |> cl : @T>B', 'li |> cm : @T>B', 'ex |> cm : @T>B', 'db |> cm : @T>B', 'fs |> cm : @T>B', 'dv |> nd : @T>B', 'ee |> nd : @T>B', 'ct |> nd : @T>B', 'fo |> ar : @T>B'] }); },
});
