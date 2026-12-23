# Q-800: word boxes and turned pages: specs/core/pdf.md §4 and the compiled program disagree
Status: answered
Tool/area: pdfdiff, pdfdump (specs/core/pdf.md §4)

## Question

Found while replacing the PDF library; the build that used the original's library behaves the same way as
the examples. The new reader does what the last line of each item says; correct the text if you agree.

1. **Word box.** §4 describes the box as the glyph outlines. In the examples its bottom is the baseline
   (descenders are not included; only a word that is all underscores lies below it), its top the highest
   outline, and its right edge the larger of the last letter's advance and its outline's width.
   Done: the same.
2. **Crop box not at 0,0.** §4 subtracts `Left`/`Top` of the crop box. The old library had already moved the
   letters to the crop box, so the offset was applied twice: with `/CropBox[30 40 500 800]`, text at x = 60
   was reported at x = 0. Done: once (x = 30).
3. **`/Rotate`.** §4 says rotation is not applied. The old library applied it to sizes and positions, and
   the subtraction above then moved a page turned by 90° out of its own frame (top of a mark at -186.6 on
   an A4 page). Done: the frame of the page as displayed, `Width`/`Height` exchanged for 90 and 270.
4. **CMYK.** Not in the text: red = (1 - c)(1 - k), and so on. Done: the same.

## Answer

Agreed on all four points: the reader is right as it stands. `specs/core/pdf.md` 4.2, 4.3 and 4.5 now say so.
