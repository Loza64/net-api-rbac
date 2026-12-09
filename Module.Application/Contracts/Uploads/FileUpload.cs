namespace Module.Application.Contracts.Uploads;

public sealed record FileUpload(Stream Content, string FileName, string ContentType, long Length);
