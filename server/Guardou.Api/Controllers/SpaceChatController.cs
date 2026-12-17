using System.Net.Mime;
using Guardou.Api.Authentication;
using Guardou.Api.Models;
using Guardou.Application.Chat;
using Guardou.Application.Files;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Guardou.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/spaces/{id}/chat")]
public sealed class SpaceChatController(ChatService chat) : ControllerBase
{
    private const int DefaultPageSize = 50;

    [HttpGet("messages", Name = "ListChatMessages")]
    [ProducesResponseType<IReadOnlyList<ChatMessageEntry>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public Task<IReadOnlyList<ChatMessageEntry>> List(string id, long? before, int limit = DefaultPageSize, CancellationToken cancellationToken = default)
    {
        return chat.ListAsync(User.UserId(), id, before, limit, cancellationToken);
    }

    [HttpPost("messages", Name = "SendChatMessage")]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType<ChatMessageEntry>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<IActionResult> Send(string id, ChatMessageRequest request, CancellationToken cancellationToken)
    {
        ChatMessageEntry message = await chat.SendAsync(User.UserId(), id, request.Text, request.AttachmentIds, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, message);
    }

    [HttpDelete("messages/{messageId:long}", Name = "DeleteChatMessage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<IActionResult> Delete(string id, long messageId, CancellationToken cancellationToken)
    {
        await chat.DeleteAsync(User.UserId(), id, messageId, cancellationToken);
        return NoContent();
    }

    [HttpPost("read", Name = "MarkChatRead")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<IActionResult> MarkRead(string id, CancellationToken cancellationToken)
    {
        await chat.MarkReadAsync(User.UserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpPost("typing", Name = "SendChatTyping")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<IActionResult> Typing(string id, CancellationToken cancellationToken)
    {
        await chat.TypingAsync(User.UserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpPost("folder", Name = "GetChatFolder")]
    [ProducesResponseType<ItemEntry>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public Task<ItemEntry> Folder(string id, CancellationToken cancellationToken)
    {
        return chat.FolderAsync(User.UserId(), id, cancellationToken);
    }
}
