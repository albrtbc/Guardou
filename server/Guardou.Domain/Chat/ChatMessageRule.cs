namespace Guardou.Domain.Chat;

public static class ChatMessageRule
{
    public const int MaximumLength = 4000;

    public const int MaximumAttachments = 20;

    public const string FolderName = ".chatfiles";

    public static string? TryNormalize(string text, int attachmentCount)
    {
        string trimmed = text.Trim();
        bool valid = trimmed.Length <= MaximumLength
            && attachmentCount <= MaximumAttachments
            && (trimmed.Length > 0 || attachmentCount > 0);
        return valid ? trimmed : null;
    }
}
