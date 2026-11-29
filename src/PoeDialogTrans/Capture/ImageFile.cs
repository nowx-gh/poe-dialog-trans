using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;

namespace PoeDialogTrans.Capture;

/// <summary>Reads a picture file, so that a screenshot can replace the screen for a check with <c>--image</c>.</summary>
public static class ImageFile
{
    /// <summary>Decodes a picture file into a frame with the origin 0, 0.</summary>
    /// <param name="path">The path of the picture file.</param>
    /// <returns>The frame with the pixels of the picture.</returns>
    public static async Task<Frame> LoadAsync(string path)
    {
        using FileStream file = File.OpenRead(path);
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(file.AsRandomAccessStream());
        using SoftwareBitmap bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);

        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyToBuffer(pixels.AsBuffer());
        return new Frame(pixels, bitmap.PixelWidth, bitmap.PixelHeight);
    }
}
