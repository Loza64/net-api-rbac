namespace Module.Application.Contracts.Uploads;

public sealed record UploadAttachOptions(long? OwnerId = null, IReadOnlyCollection<string>? ResourceTypes = null)
{
    public static readonly IReadOnlyCollection<string> Images = ["image"];
}
