"""Inspect downloaded retail invoices; requires the project's local PyMuPDF."""
import json
from pathlib import Path
import pymupdf

folder = Path("artifacts/retail-invoice")
result = json.loads((folder / "result.json").read_text(encoding="utf-8"))
checks = []
for locale in ("vi", "en"):
    document = pymupdf.open(folder / f"{locale}.pdf")
    text = "\n".join(page.get_text() for page in document)
    for value in ("HÓA ĐƠN BÁN LẺ" if locale == "vi" else "RETAIL INVOICE", "BotZone", result["invoiceNo"], result["orderNo"], result["customerName"], "Email:"):
        assert value in text, (locale, value)
    assert ("Điện thoại" if locale == "vi" else "Phone") in text
    for index, page in enumerate(document):
        words = page.get_text("words")
        assert len(words) > 8, "Empty invoice page"
        assert not any(x0 < 0 or y0 < 0 or x1 > page.rect.width + 1 or y1 > page.rect.height + 1 for x0, y0, x1, y1, *_ in words), "Text outside page"
        assert "�" not in page.get_text(), "Missing Vietnamese glyph"
        page.get_pixmap(matrix=pymupdf.Matrix(1.4, 1.4)).save(folder / f"{locale}-page-{index + 1}.png")
    checks.append({"locale": locale, "pages": len(document), "passed": True})
(folder / "pdf-review.json").write_text(json.dumps(checks, indent=2), encoding="utf-8")
print(json.dumps(checks))
