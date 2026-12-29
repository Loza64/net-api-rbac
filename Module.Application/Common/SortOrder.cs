namespace Module.Application.Common;

public readonly record struct SortOrder(string By, bool Descending)
{
    public static SortOrder Parse(string[]? sort, string defaultBy)
    {
        var value = sort?.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(value))
            return new SortOrder(defaultBy, false);

        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        var descending = parts.Length == 2 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase);
        return new SortOrder(parts[0], descending);
    }

    public bool Is(string field) => By.Equals(field, StringComparison.OrdinalIgnoreCase);
}
