using System.ComponentModel.DataAnnotations;

namespace Guardou.Api.Models;

public sealed record PassphraseChangeRequest([Required] string Passphrase, [Required] string NewPassphrase);
