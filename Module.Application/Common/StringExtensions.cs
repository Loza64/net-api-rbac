namespace Module.Application.Common;

public static class StringExtensions
{
    public static string TrimLower(this string value) => value.Trim().ToLowerInvariant();
}
