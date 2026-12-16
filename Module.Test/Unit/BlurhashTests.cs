using BlurHashSharp;
using Module.Infrastructure.Media;
using SkiaSharp;

namespace Module.Test.Unit;

public class BlurhashTests
{
    [Fact]
    [Trait("Category", "positive")]
    public void Library_matches_the_reference_implementation_used_by_the_frontends()
    {
        // Valores generados con la librería oficial de Wolt (npm blurhash 2.0.5) para los mismos píxeles.
        const int width = 4, height = 3;
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var i = (y * width + x) * 4;
                pixels[i] = (byte)(x * 60);
                pixels[i + 1] = (byte)(y * 80);
                pixels[i + 2] = 128;
                pixels[i + 3] = 255;
            }

        Assert.Equal("LNDI|V3rA=}^@pIwN]#GdLeXfQeX",
            CoreBlurHashEncoder.Encode(4, 3, width, height, pixels, width * 4, PixelFormat.RGB888x));
        Assert.Equal("L~TSUA~qfQ~q~q~qfQ~qfQfQfQfQ",
            CoreBlurHashEncoder.Encode(4, 3, 2, 2, Enumerable.Repeat((byte)255, 16).ToArray(), 8, PixelFormat.RGB888x));
        Assert.Equal("00M^z|",
            CoreBlurHashEncoder.Encode(1, 1, 1, 1, new byte[] { 200, 30, 30, 255 }, 4, PixelFormat.RGB888x));
    }

    [Fact]
    [Trait("Category", "positive")]
    public void Generator_computes_a_blurhash_from_an_encoded_image()
    {
        var generator = new SkiaImagePlaceholderGenerator();

        var hash = generator.ComputeBlurhash(PngStream(640, 480));

        Assert.NotNull(hash);
        Assert.Equal(28, hash.Length);
    }

    [Fact]
    [Trait("Category", "positive")]
    public void Generator_leaves_the_stream_open_so_it_can_still_be_uploaded()
    {
        var generator = new SkiaImagePlaceholderGenerator();
        using var stream = PngStream(64, 64);

        generator.ComputeBlurhash(stream);
        stream.Position = 0;

        Assert.True(stream.CanRead);
        Assert.Equal(stream.Length, stream.ToArray().Length);
    }

    [Fact]
    [Trait("Category", "negative")]
    public void Generator_returns_null_for_content_that_is_not_an_image()
    {
        var generator = new SkiaImagePlaceholderGenerator();

        Assert.Null(generator.ComputeBlurhash(new MemoryStream("no es una imagen"u8.ToArray())));
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public void Generator_skips_images_whose_declared_size_exceeds_the_decode_limit()
    {
        var generator = new SkiaImagePlaceholderGenerator(maxDecodePixels: 100 * 100);

        Assert.Null(generator.ComputeBlurhash(PngStream(101, 100)));
        Assert.NotNull(generator.ComputeBlurhash(PngStream(100, 100)));
    }

    [Fact]
    [Trait("Category", "positive")]
    public void Generator_downscales_large_jpegs_while_decoding()
    {
        var generator = new SkiaImagePlaceholderGenerator();

        var hash = generator.ComputeBlurhash(EncodedStream(2000, 1500, SKEncodedImageFormat.Jpeg));

        Assert.NotNull(hash);
        Assert.Equal(28, hash.Length);
    }

    private static MemoryStream PngStream(int width, int height) =>
        EncodedStream(width, height, SKEncodedImageFormat.Png);

    private static MemoryStream EncodedStream(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(30, 120, 200));
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 100);
        return new MemoryStream(data.ToArray());
    }
}
