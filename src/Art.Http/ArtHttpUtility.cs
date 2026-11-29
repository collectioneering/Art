using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Web;

namespace Art.Http;

/// <summary>
/// Provides utility functions for working with HTTP.
/// </summary>
public static partial class ArtHttpUtility
{
    [GeneratedRegex(@"^attachment(?:;\s*filename\*=UTF-8''(?<nameUrlEncoded>.+?)|;\s*filename=(?:(?<name>\S+?)|""(?<name>.+?)""))+$")]
    private static partial Regex GetContentDispositionRegex();

    /// <summary>
    /// Attempts to process new filename indicated by Content-Disposition in HTTP response headers.
    /// </summary>
    /// <param name="contentHeaders">HTTP content headers.</param>
    /// <param name="fileName">Filename if available.</param>
    /// <returns>True if filename was found.</returns>
    public static bool TryGetFilenameFromContentHeaders(HttpContentHeaders contentHeaders, [NotNullWhen(true)] out string? fileName)
    {
        if (contentHeaders.TryGetValues("Content-Disposition", out var contentDispositionValues)
            && contentDispositionValues.LastOrDefault() is { } contentDispositionValue)
        {
            if (GetContentDispositionRegex().Match(contentDispositionValue) is { Success: true } fileNameMatch)
            {
                if (fileNameMatch.Groups["nameUrlEncoded"].Captures.LastOrDefault()?.Value is { } urlEncodedValue)
                {
                    fileName = HttpUtility.UrlDecode(urlEncodedValue);
                    return true;
                }
                if (fileNameMatch.Groups["name"].Captures.LastOrDefault()?.Value is { } value)
                {
                    fileName = value;
                    return true;
                }
            }
        }
        fileName = null;
        return false;
    }
}
