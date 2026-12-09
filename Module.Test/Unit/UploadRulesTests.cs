using Module.Application.Common;

namespace Module.Test.Unit;

public class UploadRulesTests
{
    [Theory]
    [Trait("Category", "positive")]
    [InlineData(null, new[] { "general" })]
    [InlineData(new string[0], new[] { "general" })]
    [InlineData(new[] { " , " }, new[] { "general" })]
    [InlineData(new[] { "fotos,perfil" }, new[] { "fotos", "perfil" })]
    [InlineData(new[] { "fotos", " perfil ", "FOTOS" }, new[] { "fotos", "perfil" })]
    public void NormalizeTags_accepts_lists_and_comma_separated_values(string[]? input, string[] expected)
    {
        var tags = UploadRules.NormalizeTags(input);

        Assert.Equal(expected, tags);
    }

    [Theory]
    [Trait("Category", "security")]
    [InlineData("application/pdf", "%PDF-1.7 contenido", true)]
    [InlineData("application/pdf", "<html><script></script></html>", false)]
    [InlineData("application/pdf", "%PD", false)]
    [InlineData("image/png", "cualquier cosa", true)]
    public void HasValidSignature_checks_pdf_magic_bytes_and_restores_the_position(
        string contentType, string content, bool expected)
    {
        using var stream = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(content)) { Position = 2 };

        Assert.Equal(expected, UploadRules.HasValidSignature(contentType, stream));
        Assert.Equal(2, stream.Position);
    }

    [Theory]
    [Trait("Category", "positive")]
    [InlineData("image/png", true)]
    [InlineData("video/mp4", true)]
    [InlineData("application/pdf", true)]
    [InlineData("application/x-msdownload", false)]
    [InlineData("text/html", false)]
    public void Only_images_videos_and_pdf_are_allowed(string contentType, bool allowed)
    {
        Assert.Equal(allowed, UploadRules.AllowedMimeTypes.Contains(contentType));
    }

    [Fact]
    [Trait("Category", "positive")]
    public void BuildPlaceholderUrl_adds_a_tiny_blurred_cloudinary_transformation()
    {
        Assert.Equal(
            "https://res.cloudinary.com/demo/image/upload/w_40,e_blur:1000,q_auto:low,f_auto/v1712345678/carpeta/foto.jpg",
            UploadRules.BuildPlaceholderUrl("https://res.cloudinary.com/demo/image/upload/v1712345678/carpeta/foto.jpg", "image"));
    }

    [Theory]
    [Trait("Category", "negative")]
    [InlineData("https://res.cloudinary.com/demo/raw/upload/v1/doc.pdf", "raw")]
    [InlineData("https://otro.cdn/foto.jpg", "image")]
    [InlineData(null, "image")]
    public void BuildPlaceholderUrl_returns_null_when_it_does_not_apply(string? secureUrl, string resourceType)
    {
        Assert.Null(UploadRules.BuildPlaceholderUrl(secureUrl, resourceType));
    }
}
