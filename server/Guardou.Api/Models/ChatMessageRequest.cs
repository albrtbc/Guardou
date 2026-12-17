using System.ComponentModel.DataAnnotations;
using Guardou.Domain.Chat;

namespace Guardou.Api.Models;

public sealed record ChatMessageRequest(
    [Required(AllowEmptyStrings = true)] string Text,
    [Required, MaxLength(ChatMessageRule.MaximumAttachments)] IReadOnlyList<string> AttachmentIds);
