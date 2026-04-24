using Microsoft.AspNetCore.Http.Timeouts;
using Yt2All.Media;
using Yt2All.YouTube;
using YoutubeExplode;
using YoutubeExplode.Converter;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.Streams;

namespace Yt2All.Api;

public static class DownloadApiExtensions
{
    public static WebApplication MapYouTubeDownloadApi(this WebApplication app)
    {
        app.MapGet("/api/video-info", HandleVideoInfoAsync);
        app.MapGet("/api/download", HandleDownloadAsync).DisableRequestTimeout();
        return app;
    }

    private static async Task<IResult> HandleVideoInfoAsync(
        string url,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("YouTubeVideoInfo");

        if (string.IsNullOrWhiteSpace(url))
            return Results.BadRequest(new { error = "Provide the video link." });

        if (VideoId.TryParse(url) is not { } videoId)
            return Results.BadRequest(new { error = "Invalid YouTube link." });

        using var youtube = YouTubeClientFactory.Create();

        try
        {
            var video = await youtube.Videos.GetAsync(videoId, cancellationToken);
            var manifest = await youtube.Videos.Streams.GetManifestAsync(videoId, cancellationToken);

            var thumb = video.Thumbnails
                .OrderByDescending(t => t.Resolution.Width * t.Resolution.Height)
                .FirstOrDefault()
                ?.Url;

            var duration = video.Duration is { } d ? d.ToString(@"hh\:mm\:ss") : null;

            var response = new VideoInfoResponse(
                video.Id.Value,
                video.Title,
                video.Author.ChannelTitle,
                duration,
                thumb ?? string.Empty,
                YouTubeStreamCatalog.BuildMp4Options(manifest),
                YouTubeStreamCatalog.BuildMp3Options(manifest));

            if (response.Mp4Qualities.Count == 0 && response.Mp3Qualities.Count == 0)
                return Results.Json(new { error = "No download formats are available for this video." }, statusCode: 422);

            return Results.Json(response);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch video information.");
            return Results.Json(
                new { error = "Could not analyze the video. Check the link or try another one." },
                statusCode: 502);
        }
    }

    private static async Task<IResult> HandleDownloadAsync(
        string url,
        string format,
        string? quality,
        ILoggerFactory loggerFactory,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("YouTubeDownload");

        if (string.IsNullOrWhiteSpace(url))
            return Results.BadRequest("Provide the video link.");

        if (!string.Equals(format, "mp4", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(format, "mp3", StringComparison.OrdinalIgnoreCase))
            return Results.BadRequest("Format must be mp4 or mp3.");

        var ext = format.ToLowerInvariant();

        if (VideoId.TryParse(url) is not { } videoId)
            return Results.BadRequest("Invalid YouTube link.");

        using var youtube = YouTubeClientFactory.Create();

        Video video;
        StreamManifest manifest;
        try
        {
            video = await youtube.Videos.GetAsync(videoId, cancellationToken);
            manifest = await youtube.Videos.Streams.GetManifestAsync(videoId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch video metadata.");
            return Results.Text(
                "Could not access the video. Check the link and try again.",
                statusCode: 502);
        }

        if (string.IsNullOrWhiteSpace(quality))
        {
            quality = string.Equals(format, "mp3", StringComparison.OrdinalIgnoreCase)
                ? "mp3-256"
                : YouTubeStreamCatalog.BuildMp4Options(manifest).FirstOrDefault()?.QualityKey;
        }

        if (string.IsNullOrWhiteSpace(quality))
            return Results.BadRequest("Could not determine output quality.");

        var tempPath = Path.Combine(Path.GetTempPath(), $"yt2all_{Guid.NewGuid():N}.{ext}");
        var ffmpegPath = FfmpegLocator.Resolve(configuration);
        var ffmpegExe = string.IsNullOrEmpty(ffmpegPath) ? "ffmpeg" : ffmpegPath;

        try
        {
            if (string.Equals(ext, "mp3", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryParseMp3OutputKbps(quality, out var kbps))
                    return Results.BadRequest("Invalid MP3 quality.");

                var audio = manifest
                    .GetAudioOnlyStreams()
                    .MaxBy(s => s.Bitrate.BitsPerSecond);

                if (audio is null)
                    return Results.BadRequest("No audio is available for this video.");

                var rawPath = Path.Combine(Path.GetTempPath(), $"yt2all_raw_{Guid.NewGuid():N}.bin");
                try
                {
                    await youtube.Videos.Streams.DownloadAsync(
                        audio,
                        rawPath,
                        cancellationToken: cancellationToken);

                    await Mp3TranscodeHelper.EncodeAsync(
                        ffmpegExe,
                        rawPath,
                        tempPath,
                        kbps,
                        cancellationToken);
                }
                finally
                {
                    TryDelete(rawPath);
                }
            }
            else
            {
                IReadOnlyList<IStreamInfo> streamInfos;
                try
                {
                    streamInfos = YouTubeStreamCatalog.ResolveDownloadStreams(manifest, format, quality);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Invalid or unavailable quality.");
                    return Results.BadRequest(ex.Message);
                }

                var builder = new ConversionRequestBuilder(tempPath).SetPreset(ConversionPreset.Medium);
                if (ffmpegPath is not null)
                    builder.SetFFmpegPath(ffmpegPath);

                await youtube.Videos.DownloadAsync(
                    streamInfos,
                    builder.Build(),
                    cancellationToken: cancellationToken);
            }
        }
        catch (OperationCanceledException ex)
        {
            TryDelete(tempPath);
            if (cancellationToken.IsCancellationRequested)
                logger.LogWarning("Download canceled (client closed the connection or navigated away).");
            else
                logger.LogWarning(ex, "Download interrupted (network timeout or read canceled).");

            return Results.Text(
                "Download interrupted or timed out. Try again and keep this tab open while processing.",
                statusCode: 504);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Download or conversion failed.");
            TryDelete(tempPath);
            return Results.Text(
                "Failed to download or convert. Verify FFmpeg on the server. " + ex.Message,
                statusCode: 500);
        }

        var downloadName = SanitizeFileName(video.Title) + "." + ext;
        var contentType = ext == "mp4" ? "video/mp4" : "audio/mpeg";

        var stream = new FileStream(
            tempPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.DeleteOnClose);

        return Results.File(stream, contentType, fileDownloadName: downloadName);
    }

    private static bool TryParseMp3OutputKbps(string quality, out int kbps)
    {
        kbps = 0;
        var q = quality.Trim();
        if (q.Equals("mp3-128", StringComparison.OrdinalIgnoreCase))
        {
            kbps = 128;
            return true;
        }

        if (q.Equals("mp3-256", StringComparison.OrdinalIgnoreCase))
        {
            kbps = 256;
            return true;
        }

        return false;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // ignore
        }
    }

    private static string SanitizeFileName(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = title.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        var s = new string(chars).Trim();
        if (string.IsNullOrEmpty(s))
            return "video";

        return s.Length > 120 ? s[..120] : s;
    }
}
