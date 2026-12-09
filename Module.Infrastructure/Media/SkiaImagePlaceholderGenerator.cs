using BlurHashSharp;
using Module.Application.Abstractions;
using SkiaSharp;

namespace Module.Infrastructure.Media;

public sealed class SkiaImagePlaceholderGenerator(long maxDecodePixels = SkiaImagePlaceholderGenerator.DefaultMaxDecodePixels)
    : IImagePlaceholderGenerator
{
    public const long DefaultMaxDecodePixels = 25_000_000;

    private const int SampleSize = 32;
    private const int ComponentsX = 4;
    private const int ComponentsY = 3;

    public string? ComputeBlurhash(Stream image)
    {
        try
        {
            using var data = SKData.CreateCopy(ReadAll(image));
            using var codec = SKCodec.Create(data);
            if (codec is null) return null;

            var (width, height) = (codec.Info.Width, codec.Info.Height);
            if (width <= 0 || height <= 0 || (long)width * height > maxDecodePixels) return null;

            var scale = (float)Math.Min(1.0, (double)SampleSize / Math.Max(width, height));
            var decodedSize = codec.GetScaledDimensions(scale);
            var decodedInfo = new SKImageInfo(decodedSize.Width, decodedSize.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

            using var decoded = new SKBitmap(decodedInfo);
            var result = codec.GetPixels(decodedInfo, decoded.GetPixels());
            if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) return null;

            var sampleScale = Math.Min(1.0, (double)SampleSize / Math.Max(decoded.Width, decoded.Height));
            var sampleInfo = new SKImageInfo(
                Math.Max(1, (int)Math.Round(decoded.Width * sampleScale)),
                Math.Max(1, (int)Math.Round(decoded.Height * sampleScale)),
                SKColorType.Rgba8888,
                SKAlphaType.Unpremul);

            using var sample = decoded.Resize(sampleInfo, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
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
