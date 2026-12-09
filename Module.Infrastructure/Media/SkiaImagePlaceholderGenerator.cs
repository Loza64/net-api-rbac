using BlurHashSharp;
using Module.Application.Abstractions;
using SkiaSharp;

namespace Module.Infrastructure.Media;

public sealed class SkiaImagePlaceholderGenerator : IImagePlaceholderGenerator
{
    private const int SampleSize = 32;
    private const int ComponentsX = 4;
    private const int ComponentsY = 3;

    public string? ComputeBlurhash(Stream image)
    {
        try
        {
            using var original = SKBitmap.Decode(ReadAll(image));
            if (original is null || original.Width == 0 || original.Height == 0) return null;

            var scale = Math.Min(1.0, (double)SampleSize / Math.Max(original.Width, original.Height));
            var info = new SKImageInfo(
                Math.Max(1, (int)Math.Round(original.Width * scale)),
                Math.Max(1, (int)Math.Round(original.Height * scale)),
                SKColorType.Rgba8888,
                SKAlphaType.Unpremul);

            using var sample = original.Resize(info, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            if (sample is null) return null;

            return CoreBlurHashEncoder.Encode(
                ComponentsX, ComponentsY, sample.Width, sample.Height,
                sample.GetPixelSpan(), sample.RowBytes, PixelFormat.RGB888x);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
