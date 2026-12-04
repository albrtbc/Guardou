namespace Guardou.Application.Files;

public sealed record StorageUsage(long UsedBytes, long TotalBytes, long? QuotaBytes, long AvailableBytes);
