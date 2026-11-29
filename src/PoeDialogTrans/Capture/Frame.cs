namespace PoeDialogTrans.Capture;

/// <summary>One picture of the screen or of a file as BGRA bytes, with its position on the screen.</summary>
public sealed class Frame
{
    /// <summary>Makes a frame on a pixel buffer, which the frame does not copy.</summary>
    /// <param name="bgra">The pixels, top row first, four bytes for each pixel: blue, green, red, alpha.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="originX">The screen x coordinate of the left pixel column.</param>
    /// <param name="originY">The screen y coordinate of the top pixel row.</param>
    /// <exception cref="ArgumentException">The buffer has fewer than width * height * 4 bytes.</exception>
    public Frame(byte[] bgra, int width, int height, int originX = 0, int originY = 0)
    {
        if (bgra.Length < width * height * 4)
        {
            throw new ArgumentException("Pixel buffer is smaller than width * height * 4.", nameof(bgra));
        }

        Bgra = bgra;
        Width = width;
        Height = height;
        OriginX = originX;
        OriginY = originY;
    }

    /// <summary>The pixel buffer from the constructor, which its owner can overwrite at the next capture.</summary>
    public byte[] Bgra { get; }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The screen x coordinate of the left pixel column, which is 0 for a picture from a file.</summary>
    public int OriginX { get; }

    /// <summary>The screen y coordinate of the top pixel row, which is 0 for a picture from a file.</summary>
    public int OriginY { get; }

    /// <summary>The number of bytes in one pixel row.</summary>
    public int Stride => Width * 4;
}
