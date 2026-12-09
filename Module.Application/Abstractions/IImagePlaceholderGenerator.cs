namespace Module.Application.Abstractions;

public interface IImagePlaceholderGenerator
{
    string? ComputeBlurhash(Stream image);
}
