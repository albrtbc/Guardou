using System.ComponentModel.DataAnnotations;

namespace Guardou.Api.Models;

public sealed record PassphraseRequest([Required] string Passphrase);
