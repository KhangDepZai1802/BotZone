// Reads the entity classes of the backend, so that the class diagrams always show the real attributes and relations.
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
export function readModel(root) {
  const dir = join(root, 'src/BotZone.Infrastructure/Data/Entities'), model = {}, src = readdirSync(dir).filter(f => f.endsWith('.cs')).map(f => readFileSync(join(dir, f), 'utf8'));
  src.push(readFileSync(join(root, 'src/BotZone.Infrastructure/Data/IdentityMapping.cs'), 'utf8').split('public partial class BotZoneDbContext')[0]);
  src.push(readFileSync(join(root, 'src/BotZone.Infrastructure/Data/IdentityMapping.cs'), 'utf8').match(/public sealed class InventoryQuarantine\{.*/)[0]);
  for (const text of src) for (const part of text.split(/(?=public (?:sealed |partial )*class )/).filter(v => /^public (?:sealed |partial )*class /.test(v))) {
    const name = part.match(/class (\w+)/)[1], c = model[name] = { attrs: [], navs: [], many: [] };
    for (const m of part.matchAll(/public (?:virtual )?([\w<>?]+) (\w+) ?\{ ?get;/g)) { const [, type, prop] = m, col = type.match(/^ICollection<(\w+)>$/); if (col) c.many.push({ name: prop, to: col[1] }); else c.attrs.push({ name: prop, type: type.replace('?', ''), opt: type.endsWith('?') }); }
  }
  for (const c of Object.values(model)) { c.navs = c.attrs.filter(a => model[a.type]); c.attrs = c.attrs.filter(a => !model[a.type]); }
  return model;
}
