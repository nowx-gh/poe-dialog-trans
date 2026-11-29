namespace PoeDialogTrans.Detect;

/// <summary>The color of the dialog text in the game, and the two tests for that color.</summary>
public static class DialogPalette
{
    // The color of the dialog text in the game.
    // The Continue button and the scene behind the panel have other colors.
    public const byte TextR = 196;
    public const byte TextG = 186;
    public const byte TextB = 143;

    // IsText accepts a channel that is at most this far from the text color, on a scale of 0 to 255.
    private const int TextTolerance = 14;
    // TextAmount accepts a pixel when its three channel ratios differ by at most this share of the largest ratio.
    private const double HueSpreadMax = 0.18;

    /// <summary>Returns true when a pixel has almost the full text color.</summary>
    /// <remarks>The detector uses this strict test to count text pixels.</remarks>
    public static bool IsText(byte r, byte g, byte b)
    {
        return Math.Abs(r - TextR) <= TextTolerance
            && Math.Abs(g - TextG) <= TextTolerance
            && Math.Abs(b - TextB) <= TextTolerance;
    }

    /// <summary>Returns how much of the text color a pixel has.</summary>
    /// <returns>
    /// A value from 0 to 1. A pixel with the full text color gets 1.
    /// A darker pixel with the same ratio between the channels gets less. A pixel with a different ratio gets 0.
    /// </returns>
    /// <remarks>The reader uses this graded test to make the picture for the text recognition.</remarks>
    public static double TextAmount(byte r, byte g, byte b)
    {
        double rr = (double)r / TextR;
        double gg = (double)g / TextG;
        double bb = (double)b / TextB;
        double max = Math.Max(rr, Math.Max(gg, bb));
        double min = Math.Min(rr, Math.Min(gg, bb));

        if (max <= 0 || (max - min) / max > HueSpreadMax)
        {
            return 0;
        }

        return Math.Min(1.0, min);
    }
}
