using System.Runtime.InteropServices.WindowsRuntime;
using PoeDialogTrans.Capture;
using PoeDialogTrans.Detect;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace PoeDialogTrans.Ocr;

/// <summary>Reads the text of a dialog with the text recognition of Windows (<c>Windows.Media.Ocr</c>).</summary>
public sealed class DialogReader
{
    // A pixel with a text amount of AmountFloor or less becomes white.
    // A pixel with a text amount of AmountFloor + AmountRange or more becomes black.
    private const double AmountFloor = 0.25;
    private const double AmountRange = 0.6;

    private readonly OcrEngine engine;

    /// <summary>Makes a reader for one language.</summary>
    /// <param name="languageTag">The BCP 47 tag of the language on the screen. The default is English, because the game must run in English.</param>
    /// <exception cref="InvalidOperationException">Windows has no text recognition installed for the language.</exception>
    public DialogReader(string languageTag = "en-US")
    {
        engine = OcrEngine.TryCreateFromLanguage(new Language(languageTag))
            ?? throw new InvalidOperationException(
                $"Windows has no text recognition installed for '{languageTag}'. Add it under Settings > Time & language > Language & region.");
    }

    /// <summary>Reads the dialog text in one region of a frame.</summary>
    /// <param name="frame">The picture that contains the dialog.</param>
    /// <param name="region">The area of the dialog in the frame.</param>
    /// <returns>The lines of the text with one space between them, or an empty string when the engine finds no text.</returns>
    public async Task<string> ReadAsync(Frame frame, DialogRegion region)
    {
        byte[] mask = BuildTextMask(frame, region);
        using SoftwareBitmap bitmap = SoftwareBitmap.CreateCopyFromBuffer(
            mask.AsBuffer(),
            BitmapPixelFormat.Bgra8,
            region.Width,
            region.Height,
            BitmapAlphaMode.Ignore);

        OcrResult result = await engine.RecognizeAsync(bitmap);
        return string.Join(' ', result.Lines.Select(line => line.Text.Trim()).Where(text => text.Length > 0));
    }

    /// <summary>Returns the region as a BGRA picture with black text on a white background.</summary>
    /// <remarks>
    /// Only pixels in the dialog text color become dark.
    /// Thus the picture does not contain the scene behind the panel or the Continue button, which has a different color.
    /// </remarks>
    private static byte[] BuildTextMask(Frame frame, DialogRegion region)
    {
        var mask = new byte[region.Width * region.Height * 4];
        int o = 0;

        for (int y = region.Top; y <= region.Bottom; y++)
        {
            ReadOnlySpan<byte> row = frame.Bgra.AsSpan(y * frame.Stride, frame.Stride);
            for (int x = region.Left; x <= region.Right; x++)
            {
                int i = x * 4;
                double amount = DialogPalette.TextAmount(row[i + 2], row[i + 1], row[i]);
                double ink = Math.Clamp((amount - AmountFloor) / AmountRange, 0.0, 1.0);
                byte value = (byte)(255 - (int)(ink * 255));

                mask[o] = value;
                mask[o + 1] = value;
                mask[o + 2] = value;
                mask[o + 3] = 255;
                o += 4;
            }
        }

        return mask;
    }
}
