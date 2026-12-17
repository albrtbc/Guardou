using System.ComponentModel.DataAnnotations;

namespace Guardou.Application.Spaces;

public sealed class EncryptedSpaceLimits
{
    public const string Section = "EncryptedSpaces";

    [Range(1, 1440)]
    public int IdleMinutes { get; set; } = 15;
}
