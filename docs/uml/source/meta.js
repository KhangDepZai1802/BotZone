/* Cover, reading guide and traceability matrix of the book. */
const UCS = [
  ['UC-01', 'Authenticate Account', 'All'], ['UC-02', 'Search & Filter Products', 'Guest, Customer'], ['UC-03', 'View, Compare & Save Products', 'Guest, Customer'], ['UC-04', 'Manage Shopping Cart', 'Guest, Customer'],
  ['UC-05', 'Place Order (Checkout)', 'Customer'], ['UC-06', 'Pay Order (simulated gateway)', 'Customer, Order Staff'], ['UC-07', 'Track Orders & Invoices', 'Customer'], ['UC-08', 'Manage Customer Account', 'Customer'],
  ['UC-09', 'Request After-sales Service', 'Customer'], ['UC-10', 'Manage Products', 'Owner, Content Staff'], ['UC-11', 'Manage Suppliers & Purchasing', 'Owner, Warehouse Staff'], ['UC-12', 'Manage Stock & Adjustments', 'Owner, Warehouse Staff'],
  ['UC-13', 'Process Orders', 'Owner, Order Staff, Warehouse Staff'], ['UC-14', 'Record Payments', 'Owner, Order Staff'], ['UC-15', 'Manage Invoices', 'Owner, Order Staff'], ['UC-16', 'Manage Promotions', 'Owner'],
  ['UC-17', 'Handle Returns & Refunds', 'Owner, Order Staff, Warehouse Staff'], ['UC-18', 'Handle Trade-ins & BotZone Care', 'Owner, Order Staff, Warehouse Staff'], ['UC-19', 'Manage Customers & Loyalty', 'Owner, Order Staff'],
  ['UC-20', 'View Statistics & Reports', 'Owner, Order Staff, Warehouse Staff'], ['UC-21', 'Manage Home Page & Media', 'Content Staff'], ['UC-22', 'Administer Staff, Settings & Audit', 'Owner'], ['UC-23', 'View Dashboard & Work Queue', 'All staff']];
const count = (all, p) => all.filter(f => f.no.startsWith(p)).length;
const KINDS = [
  ['Use case diagram', 'Behaviour', '1.', 'Who uses the system, and for what?'], ['Sequence diagram', 'Behaviour', '2.', 'Which messages are sent, in which order?'], ['Collaboration (communication) diagram', 'Behaviour', '3.', 'Which objects work together?'],
  ['State chart (state machine) diagram', 'Behaviour', '4.', 'Which states does one object pass through?'], ['Activity diagram', 'Behaviour', '5.', 'Who does which step, and what is decided?'], ['Class diagram', 'Structure', '6.', 'Which classes exist, and how are they connected?'],
  ['Object diagram', 'Structure', '7.', 'What does real data look like at one moment?'], ['Component diagram', 'Structure', '8.', 'Which large parts make up the software?'], ['Deployment diagram', 'Structure', '9.', 'Where do the programs run?'],
  ['Package diagram', 'Structure', '10.1', 'How is the source code divided?'], ['Composite structure diagram', 'Structure', '10.2', 'What is inside one part, and how is it wired?'], ['Interaction overview diagram', 'Behaviour', '10.3', 'How do the sequence diagrams follow each other?'],
  ['Timing diagram', 'Behaviour', ['10.4', '10.5'], 'When do the states change?'], ['Profile diagram', 'Structure', '10.6', 'What do the stereotypes mean?']];
const ref = f => `<a href="#f${f.no.replace('.', '-')}">${f.no}</a>`;
const META = {
  footer: 'BotZone – UML diagrams',
  cover: all => `${AUTHORS ? `<div class="org">${AUTHORS.org.map(esc).join('<br>')}</div>` : '<div class="org">BotZone project documentation</div>'}
    <h1>UML Diagrams</h1><p class="sub">BotZone – sales and after-sales management system for an electronics store</p><div class="rule"></div>
    <table><tr><td>Content</td><td>${all.length} diagrams of all 14 UML kinds, for 23 use cases</td></tr>
    ${AUTHORS ? `<tr><td>Students (${esc(AUTHORS.group)})</td><td>${AUTHORS.students.map(esc).join('<br>')}</td></tr><tr><td>Instructor</td><td>${esc(AUTHORS.instructor)}</td></tr>` : ''}</table>
    <div class="date">${esc(AUTHORS?.place || 'December 2026')}</div>`,
  intro: [
    all => `<header><h2>About this document</h2></header><main>
      <p>${rich('**BotZone** is a store for phones, laptops and accessories. Customers use a website (the _storefront_). Staff use a Windows application. Both programs talk to one API, which holds all business rules and the database.')}</p>
      <p>${rich('Every diagram was drawn from the source code of the project. The attributes and relations of the class diagrams are read from the code automatically. The line **In the code** below a figure names the files or methods to compare it with.')}</p>
      <h3>Kinds of diagrams</h3><table class="grid"><tr><th>UML diagram</th><th>Group</th><th>Question it answers</th><th>Figures</th><th>Number</th></tr>${KINDS.map(([n, g, p, q]) => { const l = all.filter(f => [].concat(p).some(x => x.endsWith('.') ? f.no.startsWith(x) : f.no === x)); return `<tr><td>${n}</td><td>${g}</td><td>${q}</td><td>${l.length > 1 ? `${ref(l[0])} – ${ref(l.at(-1))}` : l.length ? ref(l[0]) : ''}</td><td class="c">${l.length}</td></tr>`; }).join('')}<tr><th colspan="4">Total</th><th class="c" style="text-align:center">${all.length}</th></tr></table>
      <h3>How to read a page</h3><ul><li>Each diagram has its own page with a short explanation. The chapter page before it explains the symbols.</li><li>${rich('Names in `this font` are taken from the code: commands, classes, tables and states.')}</li><li>${rich('Colours only help to tell parts apart; they have no meaning in UML.')}</li><li>${rich('All amounts are in VND. MoMo, Visa and bank transfer are **simulated**; no real money moves.')}</li></ul></main>`,
    all => `<header><h2>Actors and use cases</h2></header><main>
      <p>${rich('BotZone has six human actors: **Guest**, **Customer**, **Owner**, **Order Staff**, **Warehouse Staff** and **Content Staff**. The background worker acts as a system actor.')}</p>
      <table class="grid"><tr><th>Code</th><th>Use case</th><th>Main actors</th><th>Use case diagram</th></tr>${UCS.map(([c, n, a]) => `<tr><td>${c}</td><td>${esc(n)}</td><td>${a}</td><td>${all.filter(f => f.no.startsWith('1.') && f.uc?.length === 1 && f.uc[0] === c).map(ref).join(', ')}</td></tr>`).join('')}</table>
      <p style="margin-top:9px">Some roles may only look at a screen, for example the price list or the promotions. The use case diagrams show these limits; the table lists the actors who do the main work.</p>
      <p>The matrix on the last page shows for every use case all diagrams in which it appears.</p></main>`],
  matrix: { title: 'Traceability matrix', page: 'land', pages(all) {
    const heads = [['Use case', '1.'], ['Sequence', '2.'], ['Collaboration', '3.'], ['State chart', '4.'], ['Activity', '5.'], ['Class', '6.'], ['Object', '7.'], ['Component', '8.'], ['Deployment', '9.'], ['Other', '10.']];
    return [`<header><h2>Traceability matrix</h2><span class="kind">Use cases and their diagrams</span></header><main><p>Figure numbers per use case. Overview figures that cover all use cases (1.1 to 1.3) are not repeated in the rows.</p><table class="grid"><tr><th>Use case</th>${heads.map(h => `<th>${h[0]}</th>`).join('')}</tr>${UCS.map(([c, n]) => `<tr><td><b>${c}</b> ${esc(n.replace(/ \(.*/, ''))}</td>${heads.map(([, p]) => `<td>${all.filter(f => f.no.startsWith(p) && f.uc?.includes(c)).map(ref).join(', ')}</td>`).join('')}</tr>`).join('')}</table></main>`];
  } },
};
