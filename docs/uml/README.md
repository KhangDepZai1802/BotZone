# UML diagrams

`source/` holds the text descriptions of 142 UML diagrams (all 14 UML 2 kinds, 23 use cases) and the small drawing engine that turns them into one PDF.

Build from the repository root:

```powershell
node docs/uml/source/build.mjs
```

- Result: `docs/uml/BotZone_UML_Diagrams.pdf` (not committed, it can be built at any time).
- The build uses Playwright from `node_modules` and the installed Google Chrome. Another browser channel can be chosen with the environment variable `UML_BROWSER`.
- `--files 02,05` builds only these chapters, `--out file.pdf` writes to another place, `--report file.json` saves size and page of every figure.
- Attributes and relations of the class diagrams are read from `src/BotZone.Infrastructure/Data/Entities` during the build.
- Names on the cover come from the optional file `source/authors.local.json` (not committed):

```json
{ "org": ["School", "Faculty"], "group": "Group", "instructor": "Name", "students": ["Name – ID"], "place": "City, month year" }
```

| File | Content |
| --- | --- |
| `source/diagrams/01-usecase.js` … `10-other.js` | one file per chapter: figures, explanations, code references |
| `source/engine.js` | layout, line routing and shapes |
| `source/book.js`, `book.css`, `meta.js` | pages, contents, cover, traceability matrix |
| `source/model.mjs` | reads the C# entity classes |
