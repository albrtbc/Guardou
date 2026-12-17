using System.ComponentModel.DataAnnotations;

namespace Guardou.Api.Models;

public sealed record NewSpaceRequest([Required] string Name, [Required] string Icon, [Required] string Color, string? Passphrase);
