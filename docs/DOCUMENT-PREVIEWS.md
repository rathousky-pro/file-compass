# Document previews

The panel and standalone preview window share `DocumentPreview`. Rendering never changes the source document. Preview scripts, e-book assets, ExcelJS and the two B2XTranslator assemblies are resources in `preview/preview.dll`; WebView2 SDK/loader and shared image/PDF tools keep their existing layout.

## Formats and fidelity

| Format | Reader and display |
| --- | --- |
| DOCX | docx-preview 0.4.1; document page size, explicit/rendered page breaks, headers, footers, footnotes and endnotes |
| DOC | B2XTranslator 1.0.2 to a temporary non-macro DOCX, then the same DOCX renderer |
| RTF | WPF read-only RichTextBox; text formatting, native images/tables where supported, zoom and text search |
| XLSX/XLSM | ExcelJS 4.4.0 styling plus SheetJS formatted/cached values; a shared bounded HTML renderer |
| XLS | SheetJS plus bounded BIFF8 font/XF/palette enrichment |
| XLSB | SheetJS values, merges, sizes and available formatting metadata |
| ODS | SheetJS values/formats plus inherited ODF cell, font, row and column styles |

Spreadsheets retain merged cells, available row/column dimensions, hidden regions, number formats, basic font/fill/border/alignment and rich text. XLSX embedded PNG/JPEG/GIF images are positioned using their anchors. A sheet uses at most 2,000 rows, 100 columns and 10,000 merges. Hidden sheets are excluded from tabs unless every sheet is hidden. Existing stored formula results are displayed; formulas and macros are not evaluated. Charts, conditional-format evaluation, exact print pagination, all drawing types and pixel-identical Microsoft Office output are not claimed. Complex DOC layout is also dependent on converter and HTML renderer support.

Preview resource requests use a per-document local virtual origin. External requests, popups, downloads and permissions remain blocked. Cell values use DOM text nodes, not document-provided HTML. DOC conversion uses an isolated child process with a 512 MiB job limit and 20-second timeout; cancellation terminates it and temporary output is removed. Formatted documents are capped at 64 MiB input and ZIPs at 128 MiB expanded/10,000 entries. RTF is capped at 16 MiB.

## Verification

- `node source/tests/preview-render.cjs work/preview-render-tests/node_modules work/preview-fixtures` uses jsdom 26.0.0 to verify styled XLSX, merged/hidden regions, cached formulas, dates, images, escaped text, XLS/XLSB/ODS and bounded rendering.
- Debug builds expose `--document-upgrade-test <result directory> <fixture directory> <sample.doc>` for embedded-resource, real WebView2 rendering, DOC conversion, RTF Unicode/search and cancellation checks.
- `tools/check-dependency-notices.py` verifies original input hashes and distributed license texts. The temporary Node test dependencies are not shipped with File Compass.
