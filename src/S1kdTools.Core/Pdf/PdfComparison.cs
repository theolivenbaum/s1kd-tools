// SPDX-License-Identifier: MIT

using System.Globalization;

using S1kdTools.IO;

namespace S1kdTools.Pdf;

/// <summary>Options for a whole-document comparison.</summary>
public sealed class PdfCompareOptions
{
    public InkDiffOptions Ink { get; set; } = new();
    public double MovementTolerancePt { get; set; } = 0.75;

    /// <summary>How many divergent pages are taken apart; 0 or less means every one.</summary>
    public int DetailPages { get; set; } = 1;

    public int MaxLineEntries { get; set; } = 80;

    /// <summary>Where per-page PNGs go; null for none.</summary>
    public string? ImageDirectory { get; set; }

    /// <summary>The file system <see cref="ImageDirectory"/> is written to; null: the machine's disk.</summary>
    public IS1kdFileSystem? FileSystem { get; set; }
}

/// <summary>One page slot of the comparison.</summary>
public sealed class PageComparison
{
    public required int Number { get; init; }
    public required bool InActual { get; init; }
    public required bool InReference { get; init; }
    public InkPageDiff? Ink { get; init; }
    public PageStructureDiff? Structure { get; init; }
    public required int ActualWords { get; init; }
    public required int ReferenceWords { get; init; }
    public required double Score { get; init; }
    public required string Verdict { get; init; }
    public required bool HasDifference { get; init; }
    public bool Detailed { get; set; }
}

/// <summary>The result of comparing a rendering against a reference.</summary>
public sealed class PdfComparison
{
    public required PdfDocumentModel Actual { get; init; }
    public required PdfDocumentModel Reference { get; init; }
    public required DocumentStyleFacts ActualStyle { get; init; }
    public required DocumentStyleFacts ReferenceStyle { get; init; }
    public required IReadOnlyList<PageComparison> Pages { get; init; }
    public required IReadOnlyList<StyleFinding> StyleFindings { get; init; }
    public required int? FirstDivergentPage { get; init; }
    public required double TextAgreement { get; init; }
    public required double PageTextAgreement { get; init; }
    public required double InkAmountAgreement { get; init; }
    public required double InkPlacementAgreement { get; init; }
    public required double PageCountAgreement { get; init; }
    public required double ParityScore { get; init; }
    public bool Identical => FirstDivergentPage is null && StyleFindings.Count == 0;

    public string ProgressLine => FormattableString.Invariant(
        $"parity={ParityScore:F1} pages={Actual.PageCount}/{Reference.PageCount} words={Actual.WordCount}/{Reference.WordCount} text={TextAgreement:F3} pagetext={PageTextAgreement:F3} ink={InkAmountAgreement:F3} place={InkPlacementAgreement:F3} firstdiff=") +
        (FirstDivergentPage is { } n ? n.ToString(CultureInfo.InvariantCulture) : "none");
}

/// <summary>Compares two PDFs page by page and as wholes.</summary>
public static class PdfComparer
{
    public const double PageCountWeight = 20, TextWeight = 30, PageTextWeight = 10, InkAmountWeight = 10, InkPlacementWeight = 30;

    /// <summary>Compares two PDF files of <paramref name="fileSystem"/>.</summary>
    public static PdfComparison Compare(IS1kdFileSystem fileSystem, string actualPath, string referencePath, PdfCompareOptions? options = null) =>
        Compare(PdfExtractor.Load(fileSystem, actualPath), PdfExtractor.Load(fileSystem, referencePath), options);

    /// <summary>1 − |ratio − 1|, clamped to 0..1; 0 for an infinite or undefined ratio.</summary>
    public static double AmountAgreement(double ratio) =>
        double.IsInfinity(ratio) || double.IsNaN(ratio) ? 0 : PdfMath.Clamp01(1 - Math.Abs(ratio - 1));

    public static PdfComparison Compare(PdfDocumentModel actual, PdfDocumentModel reference, PdfCompareOptions? options = null)
    {
        options ??= new PdfCompareOptions();
        int pageCount = Math.Max(actual.PageCount, reference.PageCount);
        var pages = new List<PageComparison>();
        for (int i = 0; i < pageCount; i++)
            pages.Add(ComparePage(i + 1, i < actual.PageCount ? actual.Pages[i] : null, i < reference.PageCount ? reference.Pages[i] : null, options));

        var divergent = pages.Where(p => p.HasDifference).ToList();
        foreach (var p in options.DetailPages <= 0 ? divergent : divergent.Take(options.DetailPages))
            p.Detailed = true;

        if (options.ImageDirectory is { } dir)
            foreach (var p in pages.Where(p => p.Detailed && p.InActual && p.InReference))
                InkDiff.WriteImages(options.FileSystem ?? PhysicalFileSystem.Default, dir, p.Number, actual.Pages[p.Number - 1], reference.Pages[p.Number - 1], p.Ink!, options.Ink);

        var actualStyle = StyleAnalyser.Analyse(actual);
        var referenceStyle = StyleAnalyser.Analyse(reference);
        var findings = StyleDelta.Compare(actualStyle, referenceStyle);

        double pageCountAgreement = pageCount == 0 ? 1.0 : (double)Math.Min(actual.PageCount, reference.PageCount) / pageCount;
        double denominator = Math.Max(1, pageCount);
        double pageText = pages.Sum(p => p.Structure?.TextSimilarity ?? 0) / denominator;
        double inkAmount = pages.Sum(p => p.Ink is { } ink ? AmountAgreement(ink.InkRatio) : 0) / denominator;
        double inkPlacement = pages.Sum(p => p.Ink?.InkIoU ?? 0) / denominator;
        double text = StructureDiff.SequenceSimilarity(actual.Words, reference.Words);
        double parity = Math.Round(PageCountWeight * pageCountAgreement + TextWeight * text + PageTextWeight * pageText +
                                   InkAmountWeight * inkAmount + InkPlacementWeight * inkPlacement, 2);

        return new PdfComparison
        {
            Actual = actual,
            Reference = reference,
            ActualStyle = actualStyle,
            ReferenceStyle = referenceStyle,
            Pages = pages,
            StyleFindings = findings,
            FirstDivergentPage = divergent.Count > 0 ? divergent[0].Number : null,
            TextAgreement = text,
            PageTextAgreement = pageText,
            InkAmountAgreement = inkAmount,
            InkPlacementAgreement = inkPlacement,
            PageCountAgreement = pageCountAgreement,
            ParityScore = parity,
        };
    }

    private static PageComparison ComparePage(int number, PdfPageModel? actual, PdfPageModel? reference, PdfCompareOptions options)
    {
        if (actual is null || reference is null)
            return new PageComparison
            {
                Number = number,
                InActual = actual is not null,
                InReference = reference is not null,
                ActualWords = actual?.WordCount ?? 0,
                ReferenceWords = reference?.WordCount ?? 0,
                Score = 0,
                HasDifference = true,
                Verdict = actual is null
                    ? "PAGE MISSING \u2014 the reference has this page and this rendering stops earlier"
                    : "PAGE EXTRA \u2014 this rendering produces a page the reference does not have",
            };

        var ink = InkDiff.Compare(actual, reference, options.Ink);
        var structure = StructureDiff.Compare(actual, reference, options.MovementTolerancePt);
        return new PageComparison
        {
            Number = number,
            InActual = true,
            InReference = true,
            Ink = ink,
            Structure = structure,
            ActualWords = actual.WordCount,
            ReferenceWords = reference.WordCount,
            HasDifference = ink.HasDifference || structure.HasDifference,
            Score = 0.5 * ink.InkIoU + 0.3 * structure.TextSimilarity + 0.2 * AmountAgreement(ink.InkRatio),
            Verdict = Verdict(ink, structure),
        };
    }

    private static string Verdict(InkPageDiff ink, PageStructureDiff s)
    {
        string Inv(FormattableString f) => f.ToString(CultureInfo.InvariantCulture);
        if (!ink.GeometryMatches)
            return Inv($"PAGE GEOMETRY DIFFERS \u2014 {ink.ActualWidth:F0}x{ink.ActualHeight:F0}pt against {ink.ReferenceWidth:F0}x{ink.ReferenceHeight:F0}pt. Fix the page master first; every other measurement on this page is downstream of it.");
        if (!ink.HasDifference && !s.HasDifference)
            return "MATCH \u2014 the same ink in the same places, set the same way.";
        if (s.TextSimilarity < 0.5)
            return Inv($"DIFFERENT CONTENT \u2014 only {s.TextSimilarity:P0} of the words agree. This is probably not the same page: check pagination before reading anything below.");
        if (s.Rewrapped)
            return "REWRAPPED \u2014 the same words, broken into different lines. Suspect the measure (region width, indents) or the font metrics, not the content.";
        if (ink.InkRatio < 0.92)
            return Inv($"CONTENT MISSING \u2014 {(1 - ink.InkRatio) * 100:F0}% less ink than the reference. Look for something the stylesheet never emits.");
        if (ink.InkRatio > 1.08)
            return Inv($"EXTRA CONTENT \u2014 {(ink.InkRatio - 1) * 100:F0}% more ink than the reference. Something is visible that should not be.");
        if (Math.Abs(s.PageShiftPt) > 1.0)
            return Inv($"REFLOW CASCADE \u2014 the content is present but the whole page sits {Math.Abs(s.PageShiftPt):F1}pt {(s.PageShiftPt > 0 ? "lower" : "higher")}. One upstream measurement (a margin, a leading, a space-before) moved everything.");
        if (s.Restyled > 0 && s.Moved == 0 && s.Missing == 0)
            return Inv($"RESTYLED \u2014 {s.Restyled} line(s) in the right place, set differently.");
        if (s.Missing > 0 || s.Extra > 0)
            return Inv($"CONTENT DIFFERS \u2014 {s.Missing} line(s) missing, {s.Extra} extra.");
        return "DIFFERS \u2014 no single signature dominates; read the regions and the line table below.";
    }
}
