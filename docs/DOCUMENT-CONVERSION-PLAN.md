# Document conversion proposal

Status: design only. Folder-aware batch image/audio conversion is implemented separately; the document export commands described here are not yet exposed in the application.

## Small built-in core

Reuse a batch source manifest, relative output directories, collision-safe target planning, staging, cancellation and undo receipts. Separate discovery/planning from the conversion engines so the media UI does not acquire document-specific settings. Register supported source/target pairs per engine rather than presenting every format as interchangeable.

| Source | Proposed outputs | Implementation and limits |
| --- | --- | --- |
| DOC | DOCX | Existing B2XTranslator worker already returns a non-macro DOCX for previews. Add a validated, atomic export path. Converter fidelity is not identical to Word. |
| DOC/DOCX | PDF, HTML, TXT | DOC first passes through DOCX. Reuse the DOCX renderer for HTML/PDF and structured XML parsing for text. PDF needs a dedicated print stylesheet, resource readiness checks, page setup and header/footer handling; saving a preview screenshot is insufficient. HTML export must package referenced images/fonts. |
| RTF | TXT | WPF already reads RTF. Export Unicode text without retaining layout. |
| TXT/HTML/RTF/DOCX | DOCX, RTF, HTML, EPUB, PDF | A future common block model can preserve headings, paragraphs, runs, lists, basic tables and images. This requires new readers/writers and explicit loss reporting; the current preview libraries are not universal writers. EPUB packaging uses ZIP/XML APIs, but metadata, spine, navigation and resource validation still need implementation. |
| EPUB | HTML, TXT; later DOCX/PDF | Read the spine in order. Editable output and paginated PDF require the shared document model and layout policy; rendering chapters in the e-book viewer alone does not provide these exports. |
| Text PDF | TXT | Existing PdfPig can extract text. Reading order can be imperfect, and scanned documents require a separate OCR engine. |
| XLS/XLSX/ODS | CSV/TSV, HTML; optionally PDF/DOCX table | CSV is a selected-sheet value export. HTML/PDF retain only the supported preview presentation; DOCX tables lose spreadsheet behavior. No formula recalculation, macro execution or full chart fidelity. XLS/ODS to XLSX would require reconstructing a workbook with an explicit feature-loss report. |

The recommended first built-in release is DOC to DOCX, DOC/DOCX/HTML to PDF, DOC/DOCX/RTF/HTML to TXT, and selected spreadsheet ranges to CSV/HTML. Expand structured DOCX/EPUB/RTF exports only after representative round-trip tests. All these pairs still require export implementation; existing preview support is only a starting point.

## Optional installed engines

Calibre's `ebook-convert` supports DOCX, RTF, ODT, HTML, TXT, EPUB, MOBI, AZW3 and FB2 among its inputs, with DOCX, RTF, TXT, EPUB, MOBI, AZW3, FB2, HTMLZ and PDF among its outputs. The selected subsets can be combined as source/target pairs, excluding a no-op pair. DOC needs our DOC-to-DOCX preprocessing step. Conversion is intended to preserve readable book structure; page layout can change significantly. Files protected by DRM are outside the proposed scope.

Discover a locally installed executable, show its path/version, and invoke it with structured arguments in an isolated temporary working directory. Do not bundle the full Calibre installation into the small core. Handle timeouts, cancellation of the process tree, output validation, source access zones, per-file errors and atomic final placement. Batch conversion does not need to add books to the user's Calibre library.

LibreOffice is an optional alternative for office documents and spreadsheets when installed locally, especially DOC/DOCX/RTF/ODT to PDF and XLS/XLSX/ODS conversions. Use a separate temporary user profile and explicit import/export filters. Do not replace the small portable core with a bundled LibreOffice distribution. Any future redistribution of external engines requires its own license/notices review.

## Constraints

Never execute document macros, formulas, embedded programs, external links or e-book scripts as part of conversion. For our readers, preserve the current ZIP expansion and file-size limits. Apply a supported-pair-specific fidelity notice before starting, not a generic promise of exact conversion. Reflowed book formats and fixed-layout PDF are not lossless inverses. PDF-to-DOCX/EPUB is a separate reconstruction task; scans require optional OCR.

## Primary references (checked 2026-12-05)

- https://manual.calibre-ebook.com/faq.html (input/output lists)
- https://manual.calibre-ebook.com/generated/en/ebook-convert.html (CLI)
- https://manual.calibre-ebook.com/conversion.html (conversion pipeline and PDF limitations)
- https://learn.microsoft.com/en-us/microsoft-edge/webview2/how-to/print (PDF export)
- https://help.libreoffice.org/latest/en-US/text/shared/guide/convertfilters.html (office import/export filters)
