using Guardou.Application.Authentication;
using Guardou.Application.Settings;
using Guardou.Application.Spaces;

namespace Guardou.Api.Configuration;

internal static class EnvironmentVariableMap
{
    public static IReadOnlyDictionary<string, string> Keys { get; } = new Dictionary<string, string>
    {
        [SettingsVariables.ExternalUrl] = Override(nameof(SettingsOverrides.ExternalUrl)),
        [SettingsVariables.TrashRetentionDays] = Override(nameof(SettingsOverrides.TrashRetentionDays)),
        [SettingsVariables.UploadConcurrency] = Override(nameof(SettingsOverrides.UploadConcurrency)),
        [SettingsVariables.UploadChunkSizeMb] = Override(nameof(SettingsOverrides.UploadChunkSizeMb)),
        [SettingsVariables.MaxFileSizeMb] = Override(nameof(SettingsOverrides.MaxFileSizeMb)),
        [SettingsVariables.MinFreeSpaceMb] = Override(nameof(SettingsOverrides.MinFreeSpaceMb)),
        [SettingsVariables.SignupEnabled] = Override(nameof(SettingsOverrides.SignupEnabled)),
        [SettingsVariables.UpdateCheckEnabled] = Override(nameof(SettingsOverrides.UpdateCheckEnabled)),
        [SettingsVariables.OidcIssuer] = Override(nameof(SettingsOverrides.OidcIssuer)),
        [SettingsVariables.OidcClientId] = Override(nameof(SettingsOverrides.OidcClientId)),
        [SettingsVariables.OidcClientSecret] = Override(nameof(SettingsOverrides.OidcClientSecret)),
        [SettingsVariables.OidcScopes] = Override(nameof(SettingsOverrides.OidcScopes)),
        [SettingsVariables.OidcUserClaim] = Override(nameof(SettingsOverrides.OidcUserClaim)),
        [TrustedProxies.Variable] = TrustedProxies.Key,
        [AuthenticationVariables.RateLimit] = Limit(nameof(AuthenticationLimits.RateLimit)),
        [AuthenticationVariables.LockoutMaxAttempts] = Limit(nameof(AuthenticationLimits.LockoutMaxAttempts)),
        [AuthenticationVariables.LockoutMinutes] = Limit(nameof(AuthenticationLimits.LockoutMinutes)),
        [EncryptedSpaceVariables.IdleMinutes] = $"{EncryptedSpaceLimits.Section}:{nameof(EncryptedSpaceLimits.IdleMinutes)}",
    };

    private static string Limit(string property)
    {
        return $"{AuthenticationLimits.Section}:{property}";
    }

    private static string Override(string property)
    {
        return $"{SettingsOverrides.Section}:{property}";
    }
}
