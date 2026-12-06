using System.Buffers;
using PoeDialogTrans.Capture;

namespace PoeDialogTrans.Detect;

/// <summary>The area between the two border lines of a dialog, in frame pixels, with all four edges inclusive.</summary>
public readonly record struct DialogRegion(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left + 1;

    public int Height => Bottom - Top + 1;
}

/// <summary>Finds an open lore dialog in a frame.</summary>
/// <remarks>
/// The game draws a dialog panel between two thin, almost black horizontal lines.
/// The area between the lines is mostly dark and contains pixels in the dialog text color.
/// </remarks>
public static class DialogDetector
{
    // A pixel is part of a border line when no color channel is above this value, on a scale of 0 to 255.
    // The background of the overlay is lighter than this limit, so the detector does not find the overlay.
    private const int BorderDarkMax = 24;
    // A border line continues across this many adjacent pixels that are not dark.
    private const int BorderGapMax = 3;
    // The limits for the area between the lines. The luma scale is 0 to 255.
    // The share and the count are in samples. SampleGrid takes one sample for each SampleStep pixels in x and in y.
    private const int PanelLumaMax = 80;
    private const double PanelDarkShareMin = 0.75;
    private const int TextPixelsMin = 30;
    private const int SampleStep = 3;
    // A pair competes on height when it has at least this share of the text samples of the pair with the most text.
    // The sample grid is fixed to the frame, so two regions around the same text have the same count.
    // A region that cuts off a short last line has less. In a dark scene, the last line was 9% of the text samples.
    // Extra text-colored pixels inside one region can still make a difference. In one screenshot, the outer pair has 1067 samples and the inner pair has 1043 (97.8%).
    private const double TextShareOfBestMin = 0.99;

    // A possible border line: a group of adjacent rows, and the longest dark run in those rows.
    private readonly record struct Bar(int Top, int Bottom, int Left, int Right);

    /// <summary>Finds the two border lines that have a dialog panel between them.</summary>
    /// <param name="frame">The picture to search.</param>
    /// <returns>The area between the lines, or null when the frame shows no dialog.</returns>
    /// <remarks>
    /// When more than one pair of lines fits, the pair with the most text samples wins.
    /// Of the pairs with at least 99% of that text, the pair with the smallest height wins.
    /// A dialog can have two frame lines at the top and at the bottom, and the smallest pair is the inner one.
    /// A pair needs only one end of its lines at the same x, because a line can continue into a dark scene.
    /// </remarks>
    public static DialogRegion? Find(Frame frame)
    {
        // The two lines of a dialog start or end at the same x, within this tolerance in pixels.
        int tolerance = Math.Max(12, frame.Width / 50);
        List<Bar> bars = FindBars(frame, tolerance);
        int minHeight = frame.Height / 12;
        int maxHeight = frame.Height * 6 / 10;

        var candidates = new List<(DialogRegion Region, int Text)>();
        // In a dark scene there can be thousands of pairs (4302 in one screenshot), so the samples are counted once for each frame.
        using var grid = new SampleGrid(frame);
        for (int i = 0; i < bars.Count; i++)
        {
            for (int j = i + 1; j < bars.Count; j++)
            {
                Bar top = bars[i];
                Bar bottom = bars[j];
                int height = bottom.Top - top.Bottom - 1;
                if (height < minHeight || height > maxHeight)
                {
                    continue;
                }

                // A line can continue into a dark scene beside the panel, so one matching end is enough.
                if (Math.Abs(top.Left - bottom.Left) > tolerance && Math.Abs(top.Right - bottom.Right) > tolerance)
                {
                    continue;
                }

                var region = new DialogRegion(
                    Math.Max(top.Left, bottom.Left),
                    top.Bottom + 1,
                    Math.Min(top.Right, bottom.Right),
                    bottom.Top - 1);
                int text = grid.PanelTextSamples(region);
                if (text > 0)
                {
                    candidates.Add((region, text));
                }
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        // In a dark scene, a dark row between two text lines can pass as a border line.
        // A pair with such a row cuts through the text, so it has less text than the pair around the full dialog.
        int most = candidates.Max(candidate => candidate.Text);
        return candidates
            .Where(candidate => candidate.Text >= most * TextShareOfBestMin)
            .MinBy(candidate => candidate.Region.Height)
            .Region;
    }

    /// <summary>Returns each group of adjacent rows that has a long dark run and is thin enough for a border line.</summary>
    /// <param name="frame">The picture to search.</param>
    /// <param name="tolerance">A row joins a group only when both ends of its dark run are within this distance of the ends of the group, in pixels.</param>
    private static List<Bar> FindBars(Frame frame, int tolerance)
    {
        int minRun = Math.Max(300, frame.Width / 5);
        int maxThickness = Math.Max(8, frame.Height / 100);
        var bars = new List<Bar>();

        int groupTop = -1;
        int groupBottom = -1;
        int groupLeft = 0;
        int groupRight = 0;

        void Flush()
        {
            if (groupTop >= 0 && groupBottom - groupTop + 1 <= maxThickness)
            {
                bars.Add(new Bar(groupTop, groupBottom, groupLeft, groupRight));
            }

            groupTop = -1;
        }

        for (int y = 0; y < frame.Height; y++)
        {
            (int left, int right) = LongestDarkRun(frame, y);
            if (right - left + 1 < minRun)
            {
                Flush();
                continue;
            }

            // In a dark scene, the rows next to a border line also have long dark runs, with other ends.
            // Without this split, the line and those rows make one group that is too thick for a line.
            if (groupTop >= 0 && (Math.Abs(left - groupLeft) > tolerance || Math.Abs(right - groupRight) > tolerance))
            {
                Flush();
            }

            if (groupTop < 0)
            {
                groupTop = y;
                groupLeft = left;
                groupRight = right;
            }
            else if (right - left > groupRight - groupLeft)
            {
                groupLeft = left;
                groupRight = right;
            }

            groupBottom = y;
        }

        Flush();
        return bars;
    }

    /// <summary>Returns the first and the last x of the longest dark run in row <paramref name="y"/>.</summary>
    /// <returns>The two x values, inclusive. Right is less than Left when the row has no dark pixel.</returns>
    private static (int Left, int Right) LongestDarkRun(Frame frame, int y)
    {
        ReadOnlySpan<byte> row = frame.Bgra.AsSpan(y * frame.Stride, frame.Stride);
        int bestLeft = 0;
        int bestRight = -1;
        int start = -1;
        int lastDark = -1;

        for (int x = 0; x < frame.Width; x++)
        {
            int i = x * 4;
            if (row[i] > BorderDarkMax || row[i + 1] > BorderDarkMax || row[i + 2] > BorderDarkMax)
            {
                continue;
            }

            if (start < 0 || x - lastDark - 1 > BorderGapMax)
            {
                start = x;
            }

            lastDark = x;
            if (x - start > bestRight - bestLeft)
            {
                bestLeft = start;
                bestRight = x;
            }
        }

        return (bestLeft, bestRight);
    }

    /// <summary>The dark samples and the text samples of a frame, as summed-area tables.</summary>
    /// <remarks>
    /// The samples are the pixels whose x and y are multiples of SampleStep.
    /// The grid is fixed to the frame, not to a region.
    /// A region sum costs four reads for each table.
    /// The tables come from the shared array pool. Dispose returns them.
    /// </remarks>
    private readonly struct SampleGrid : IDisposable
    {
        private readonly int[] dark;
        private readonly int[] text;
        // The entries in one table row: the sample columns plus one.
        private readonly int stride;

        public SampleGrid(Frame frame)
        {
            int columns = (frame.Width + SampleStep - 1) / SampleStep;
            int rows = (frame.Height + SampleStep - 1) / SampleStep;
            stride = columns + 1;
            dark = ArrayPool<int>.Shared.Rent(stride * (rows + 1));
            text = ArrayPool<int>.Shared.Rent(stride * (rows + 1));
            // Entry (column, row) is the count of the samples left of the column and above the row, so row 0 and column 0 are 0.
            Array.Clear(dark, 0, stride);
            Array.Clear(text, 0, stride);

            for (int gy = 0; gy < rows; gy++)
            {
                ReadOnlySpan<byte> row = frame.Bgra.AsSpan(gy * SampleStep * frame.Stride, frame.Stride);
                int above = gy * stride;
                int here = above + stride;
                int darkInRow = 0;
                int textInRow = 0;
                dark[here] = 0;
                text[here] = 0;

                for (int gx = 0; gx < columns; gx++)
                {
                    int i = gx * SampleStep * 4;
                    byte b = row[i];
                    byte g = row[i + 1];
                    byte r = row[i + 2];

                    // The luma weights 0.299, 0.587, and 0.114 of ITU-R BT.601, as integers.
                    if ((r * 299 + g * 587 + b * 114) / 1000 < PanelLumaMax)
                    {
                        darkInRow++;
                    }
                    else if (DialogPalette.IsText(r, g, b))
                    {
                        textInRow++;
                    }

                    dark[here + gx + 1] = dark[above + gx + 1] + darkInRow;
                    text[here + gx + 1] = text[above + gx + 1] + textInRow;
                }
            }
        }

        /// <summary>Counts the samples in the dialog text color in a region that can be a dialog panel.</summary>
        /// <returns>The number of text samples, or 0 when the region is not mostly dark or has too few text samples.</returns>
        public int PanelTextSamples(DialogRegion region)
        {
            // The first and the last sample column and row inside the region.
            int left = (region.Left + SampleStep - 1) / SampleStep;
            int right = region.Right / SampleStep;
            int top = (region.Top + SampleStep - 1) / SampleStep;
            int bottom = region.Bottom / SampleStep;
            if (right < left || bottom < top)
            {
                return 0;
            }

            int samples = (right - left + 1) * (bottom - top + 1);
            int darkCount = Sum(dark, left, top, right, bottom);
            int textCount = Sum(text, left, top, right, bottom);
            return darkCount >= samples * PanelDarkShareMin && textCount >= TextPixelsMin ? textCount : 0;
        }

        public void Dispose()
        {
            ArrayPool<int>.Shared.Return(dark);
            ArrayPool<int>.Shared.Return(text);
        }

        private int Sum(int[] table, int left, int top, int right, int bottom)
        {
            return table[(bottom + 1) * stride + right + 1]
                - table[top * stride + right + 1]
                - table[(bottom + 1) * stride + left]
                + table[top * stride + left];
        }
    }
}
