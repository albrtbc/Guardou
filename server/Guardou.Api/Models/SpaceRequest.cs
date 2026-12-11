using System.ComponentModel.DataAnnotations;

namespace Guardou.Api.Models;

public sealed record SpaceRequest([Required] string Name, [Required] string Icon, [Required] string Color);
