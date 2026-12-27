chapter(8, 'Component diagrams', 'Component diagram', [
  'A component diagram shows the **large replaceable parts** of the software and the interfaces through which they work together.',
  'A circle is an interface that a component offers. A dashed arrow to the circle means that another component uses this interface. The first figure shows the whole system, the other three look inside its programs.'],
  () => graph({ tag: 'cmp', name: 'Notation', gx: 70, gy: 26, margin: 18, nodes: { A: { type: 'comp', name: 'Provider' }, I: { type: 'iface', name: 'Interface' }, B: { type: 'comp', name: 'User', tint: 'green' }, X: { type: 'comp', name: 'External part', tint: 'grey' } }, cols: [['A'], ['I'], ['B'], ['X']], edges: ['A -- I : offers', 'B ..> I : uses', 'B ..> X : depends on'] }));
const C = (name, tint, a, st) => ({ type: 'comp', name, tint, a, ...(st === undefined ? {} : { st }) }), I = (name, lp) => ({ type: 'iface', name, lp });
const cf = (title, uc, text, points, src, spec) => fig({ title, uc, text, points, src, max: 1.08, draw: () => graph({ tag: 'cmp', name: title, margin: 20, ...spec }) });
const ALL = Array.from({ length: 23 }, (_, i) => `UC-${String(i + 1).padStart(2, '0')}`);

cf('Whole system', ALL, 'BotZone consists of three programs of its own: storefront, Windows application and API.',
  ['Only the API can reach the database, the files and the mail server.', 'The browser never calls the API directly. The storefront passes `/api/*` on, so the session cookie belongs to one address.', 'The Windows application uses the same API with the same rules.', 'MoMo and Visa are simulated inside the API; there is no component of a real payment provider.'],
  '`src/app`, `src/BotZone.Api`, `src/BotZone.Admin.WinForms`, `compose.yaml`',
  { gx: 64, gy: 46, nodes: {
    br: C('Web browser', 'grey', ['HTML, CSS, JavaScript, WebGL'], 'external'), web: C('Storefront', 'blue', ['Next.js 16, React 19', 'pages in VI and EN']), adm: C('Windows admin application', 'amber', ['.NET 10, Windows Forms']), api: C('BotZone API', 'violet', ['ASP.NET Core, .NET 10', 'business rules', 'background worker']),
    db: C('PostgreSQL 18', 'green', ['tables, views, triggers'], 'database'), fs: C('File storage', 'green', ['public and private media,', 'exports, key files'], 'file system'), ml: C('Mailpit', 'grey', ['catches all mails'], 'external'), cn: C('BotZone.Contracts', 'teal', ['shared data types'], 'library'),
    ip: I('HTTP pages'), ia: I('REST /api (JSON)', 'l'), is: I('SQL', 't'), im: I('SMTP'), ifs: I('files') },
    grid: { br: [0, 0], ip: [1, 0], web: [2, 0], ia: [3, 1], adm: [2, 2], api: [4, 1], ifs: [5, 1], fs: [6, 1], is: [5, 0], db: [6, 0], im: [5, 2], ml: [6, 2], cn: [4, 2] }, gx: [56, 56, 60, 56, 62, 56],
    edges: ['web -- ip', 'br ..> ip', 'api -- ia', 'web ..> ia : proxy @R>T', 'adm ..> ia : @R>B', 'db -- is', 'api ..> is : @RT>B', 'fs -- ifs', 'api ..> ifs', 'ml -- im', 'api ..> im : @RB>T', 'api ..> cn', 'adm ..> cn'] });

cf('Inside the API', ALL, 'The parts of the API program and how a request passes through them.',
  ['Every request passes the pipeline first: error handling, session check and protection against forged requests.', 'Changes go through the command service, questions through the read services.', 'All parts reach the database through the same data access component. It keeps the connection and the transaction of the request.', 'The libraries in the last row are NuGet packages.'],
  '`src/BotZone.Api/Program.cs`, `src/BotZone.Infrastructure`',
  { gx: 34, gy: [40, 34, 50, 56, 50], bend: 9, nodes: {
    ia: I('REST /api (JSON)', 't'), pl: C('Request pipeline', 'grey', ['errors, session, CSRF token']), ep: C('Endpoints', 'violet', ['37 routes']),
    au: C('Accounts and sessions', 'amber', ['sign in, register, passwords']), rd: C('Read services', 'blue', ['catalogue, orders, lists,', 'reports']), cs: C('Command service', 'violet', ['roles, idempotency,', 'transaction']), md: C('Media', 'blue', ['upload, checks,', 'download']), iv: C('Invoices', 'blue', ['search, statistics,', 'export']), wk: C('Background worker', 'teal', ['every 10 seconds']),
    ca: C('Catalogue, promotions,\nstaff, settings', 'blue', ['owner commands']), inv: C('Inventory', 'blue', ['purchase, receipt,', 'adjustment']), la: C('Home page', 'blue', ['draft, preview,', 'versions']), as: C('After-sales', 'blue', ['returns, trade-in,', 'Care, refunds']), co: C('Commerce', 'blue', ['quote, order,', 'payment, delivery']),
    da: { ...C('Data access', 'green', ['SqlStore and Entity Framework context']), minw: 860 }, li: C('ASP.NET Core Identity', 'grey', ['accounts, password hash'], 'library'), np: C('Npgsql', 'grey', ['PostgreSQL driver'], 'library'), xl: C('ClosedXML, MigraDoc', 'grey', ['Excel and PDF files'], 'library'), mk: C('MailKit', 'grey', ['SMTP client'], 'library') },
    grid: { ia: [0, 0], pl: [1, 0], ep: [2, 0], au: [0, 1], rd: [1, 1], cs: [2, 1], md: [3, 1], iv: [4, 1], wk: [5, 2], ca: [0, 2], inv: [1, 2], la: [2, 2], as: [3, 2], co: [4, 2], da: [2.001, 3], li: [0, 4], np: [2, 4], xl: [4, 4], mk: [5, 4] },
    edges: ['pl -- ia', 'pl --> ep', 'ep --> au : @B>T', 'ep --> rd : @B>T', 'ep --> cs : @B>T', 'ep --> iv : @B>T', 'ep --> md : @B>T', 'cs --> ca : @B>T', 'cs --> inv : @B>T', 'cs --> la : @B>T', 'cs --> as : @B>T', 'cs --> co : @B>T', 'as --> co', 'la --> md : @R>B', 'wk --> co', 'wk --> as : @T>T', 'wk --> mk', 'au ..> li : @L>L', 'au --> da : @R>T', 'rd --> da : @R>T', 'md --> da : @R>T', 'iv --> da : @R>T', 'ca --> da', 'inv --> da', 'la --> da', 'as --> da', 'co --> da', 'iv ..> xl : @R>R', 'da ..> np'] });

cf('Inside the storefront', ['UC-01', 'UC-02', 'UC-03', 'UC-04', 'UC-05', 'UC-06', 'UC-07', 'UC-08', 'UC-09', 'UC-21'], 'The storefront is one Next.js program with a server part and a browser part.',
  ['One route receives all page addresses and shows the right view. The language is the first part of the address.', 'The store context keeps session, cart, wishlist and comparison for all views.', 'The 3D scene is only loaded on the home page.', 'All data comes through the proxy; the storefront has no database access.'],
  '`src/app/[locale]/[[...path]]/page.tsx`, `src/components`, `src/app/api/[...path]/route.ts`',
  { gx: [62, 62, 62, 56, 56], gy: 24, maxStretch: 40, nodes: {
    ip: I('HTTP pages', 't'), pg: C('Page route', 'violet', ['[locale]/[[...path]]']), sh: C('Store shell', 'violet', ['header, menu, footer, language']), sf: C('StorefrontPage', 'violet', ['chooses the view']),
    au: C('Account pages', 'blue', ['sign in, register, email']), ct: C('Catalogue and product', 'blue', ['search, filter, compare']), cm: C('Cart, checkout, payment', 'blue', ['commerce.tsx']), ac: C('Account and after-sales', 'blue', ['orders, requests, photos']), ln: C('Home page renderer', 'blue', ['blocks, preview']), sc: C('3D product scene', 'teal', ['three.js, React Three Fiber']),
    st: C('Store context', 'green', ['session, cart, wishlist']), ui: C('UI parts', 'grey', ['Radix, Tailwind CSS']), px: C('API proxy route', 'violet', ['/api/[...path]']), ia: I('REST /api (JSON)'), api: C('BotZone API', 'grey', [], 'external') },
    cols: [['ip', 'pg', 'sh', 'sf'], ['au', 'ct', 'cm', 'ac', 'ln'], ['ui', 'st', 'sc'], ['px'], ['ia'], ['api']],
    edges: ['pg -- ip', 'pg --> sh', 'sh --> sf', 'sf --> au', 'sf --> ct', 'sf --> cm', 'sf --> ac', 'sf --> ln', 'au --> st', 'ct --> st', 'cm --> st', 'ac --> st', 'ln --> sc', 'ct ..> ui', 'st --> px : fetch', 'px ..> ia', 'api -- ia'] });

cf('Inside the Windows application', ['UC-10', 'UC-11', 'UC-12', 'UC-13', 'UC-14', 'UC-15', 'UC-16', 'UC-17', 'UC-18', 'UC-19', 'UC-20', 'UC-21', 'UC-22', 'UC-23'], 'The program for staff has one component per working area.',
  ['The main window opens a page only if the role of the user allows it. The API checks the role again.', 'Pages share one set of controls (tables, charts, timelines), so all areas look alike.', 'Only the API client opens network connections.'],
  '`src/BotZone.Admin.WinForms`',
  { gx: [62, 66, 62, 56], gy: 22, maxStretch: 40, nodes: {
    lg: C('Sign-in and session', 'amber', ['LoginForm, SessionRecoveryForm']), mw: C('Main window', 'violet', ['menu, roles, navigation']),
    ov: C('Overview', 'blue', ['figures, open tasks']), sa: C('Sales', 'blue', ['orders, payments, invoices, customers']), go: C('Goods', 'blue', ['products, purchase, stock']), af: C('After-sales', 'blue', ['returns, refunds, trade-in, Care']), cn: C('Content and promotions', 'blue', ['home page, media, promotions']), re: C('Reports', 'blue', ['statistics, operational reports']), sy: C('Administration', 'blue', ['staff, settings, audit log']),
    kit: C('Page kit', 'green', ['PageView, WorkspacePage, controls']), dl: C('Dialogs', 'green', ['details, steps, filter']), ap: C('API client', 'violet', ['cookie, token, command keys']), ct: C('BotZone.Contracts', 'teal', [], 'library'), ia: I('REST /api (JSON)', 't'), api: C('BotZone API', 'grey', [], 'external') },
    cols: [['lg', 'mw'], ['ov', 'sa', 'go', 'af', 'cn', 're', 'sy'], ['dl', 'kit'], ['ap', 'ct'], ['ia', 'api']],
    edges: ['lg --> ap : @T>T', 'mw --> lg', 'mw --> ov', 'mw --> sa', 'mw --> go', 'mw --> af', 'mw --> cn', 'mw --> re', 'mw --> sy', 'ov ..> kit', 'sa ..> kit', 'go ..> kit', 'af ..> kit', 'cn ..> kit', 're ..> kit', 'sy ..> kit', 'sa --> dl', 'go --> dl', 'kit --> ap', 'dl --> ap', 'ap ..> ct', 'ap ..> ia', 'api -- ia'] });
