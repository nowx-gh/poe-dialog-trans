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
/// The game draws a dialog panel between two thin, almost black horizontal lines of the same width.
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
    // The share and the count are in samples. LooksLikePanel takes one sample for each SampleStep pixels in x and in y.
    private const int PanelLumaMax = 80;
    private const double PanelDarkShareMin = 0.75;
    private const int TextPixelsMin = 30;
    private const int SampleStep = 3;

    // A possible border line: a group of adjacent rows, and the longest dark run in those rows.
    private readonly record struct Bar(int Top, int Bottom, int Left, int Right);

    /// <summary>Finds the two border lines that have a dialog panel between them.</summary>
    /// <param name="frame">The picture to search.</param>
    /// <returns>The area between the lines, or null when the frame shows no dialog.</returns>
    /// <remarks>When more than one pair of lines fits, the pair with the smallest height wins.</remarks>
    public static DialogRegion? Find(Frame frame)
    {
        List<Bar> bars = FindBars(frame);
        // The two lines of a dialog start and end at the same x. The tolerance is in pixels.
        int tolerance = Math.Max(12, frame.Width / 50);
        int minHeight = frame.Height / 12;
        int maxHeight = frame.Height * 6 / 10;

        DialogRegion? best = null;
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

                if (Math.Abs(top.Left - bottom.Left) > tolerance || Math.Abs(top.Right - bottom.Right) > tolerance)
                {
                    continue;
                }

                if (best is { } current && current.Height <= height)
                {
                    continue;
                }

                var region = new DialogRegion(
                    Math.Max(top.Left, bottom.Left),
                    top.Bottom + 1,
                    Math.Min(top.Right, bottom.Right),
                    bottom.Top - 1);
                if (LooksLikePanel(frame, region))
                {
                    best = region;
                }
            }
        }

        return best;
    }

    /// <summary>Returns each group of adjacent rows that has a long dark run and is thin enough for a border line.</summary>
    private static List<Bar> FindBars(Frame frame)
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

    /// <summary>Returns true when the region is mostly dark and contains pixels in the dialog text color.</summary>
    private static bool LooksLikePanel(Frame frame, DialogRegion region)
    {
        int samples = 0;
        int dark = 0;
        int text = 0;

        for (int y = region.Top; y <= region.Bottom; y += SampleStep)
        {
            ReadOnlySpan<byte> row = frame.Bgra.AsSpan(y * frame.Stride, frame.Stride);
            for (int x = region.Left; x <= region.Right; x += SampleStep)
            {
                int i = x * 4;
                byte b = row[i];
                byte g = row[i + 1];
                byte r = row[i + 2];
                samples++;

                // The luma weights 0.299, 0.587, and 0.114 of ITU-R BT.601, as integers.
                if ((r * 299 + g * 587 + b * 114) / 1000 < PanelLumaMax)
                {
                    dark++;
                }
                else if (DialogPalette.IsText(r, g, b))
                {
                    text++;
                }
            }
        }

        return samples > 0 && dark >= samples * PanelDarkShareMin && text >= TextPixelsMin;
    }
}
