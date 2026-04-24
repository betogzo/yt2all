using YoutubeExplode;

namespace Yt2All.YouTube;

/// <summary>
/// YoutubeExplode's default HttpClient uses a ~100s timeout; long videos or slow networks trigger TaskCanceledException.
/// </summary>
internal static class YouTubeClientFactory
{
    private static readonly TimeSpan HttpTimeout = TimeSpan.FromHours(4);

    public static YoutubeClient Create()
    {
        var http = new HttpClient { Timeout = HttpTimeout };
        return new YoutubeClient(http);
    }
}
