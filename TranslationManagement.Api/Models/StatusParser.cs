using System;

namespace TranslationManagement.Api.Models;

internal static class StatusParser
{
    public static TStatus? Parse<TStatus>(string value) where TStatus : struct, Enum =>
        Enum.TryParse<TStatus>(value, out var status) && Enum.GetName(status) == value
            ? status
            : null;
}
