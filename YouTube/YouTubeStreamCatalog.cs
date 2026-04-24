using YoutubeExplode.Videos.Streams;

namespace Yt2All.YouTube;

internal static class YouTubeStreamCatalog
{
    /// <summary>144p, 240p, and 260p tiers are omitted from the picker.</summary>
    private static bool IsExcludedMp4Tier(VideoQuality quality)
    {
        if (quality.MaxHeight is 144 or 240 or 260)
            return true;

        return quality.Label.Equals("144p", StringComparison.OrdinalIgnoreCase)
            || quality.Label.Equals("240p", StringComparison.OrdinalIgnoreCase)
            || quality.Label.Equals("260p", StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<Mp4QualityDto> BuildMp4Options(StreamManifest manifest)
    {
        var list = new List<Mp4QualityDto>();

        var videoOnly = manifest
            .GetVideoOnlyStreams()
            .Where(s => !IsExcludedMp4Tier(s.VideoQuality))
            .GroupBy(s => s.VideoQuality.Label)
            .Select(g => g.MaxBy(s => s.Bitrate)!)
            .OrderByDescending(s => s.VideoQuality.MaxHeight)
            .ThenByDescending(s => s.VideoQuality.Framerate)
            .ToList();

        foreach (var s in videoOnly)
        {
            var res = s.VideoResolution;
            var fpsNote = s.VideoQuality.Framerate > 30 ? $" · {s.VideoQuality.Framerate} fps" : "";
            var ytLabel = s.VideoQuality.Label;
            list.Add(
                new Mp4QualityDto(
                    "merge",
                    $"{ytLabel} · MP4",
                    $"{res.Width}×{res.Height}{fpsNote}",
                    $"merge:{ytLabel}"));
        }

        var mergeLabels = new HashSet<string>(videoOnly.Select(v => v.VideoQuality.Label), StringComparer.Ordinal);
        var muxed = manifest
            .GetMuxedStreams()
            .Where(s => !IsExcludedMp4Tier(s.VideoQuality))
            .GroupBy(s => s.VideoQuality.Label)
            .Select(g => g.MaxBy(s => s.Bitrate)!)
            .OrderByDescending(s => s.VideoQuality.MaxHeight)
            .ToList();

        foreach (var s in muxed)
        {
            if (mergeLabels.Contains(s.VideoQuality.Label))
                continue;

            var mr = s.VideoResolution;
            var ytLabel = s.VideoQuality.Label;
            list.Add(
                new Mp4QualityDto(
                    "muxed",
                    $"{ytLabel} · MP4",
                    $"{mr.Width}×{mr.Height} · single file",
                    $"muxed:{ytLabel}"));
        }

        if (list.Count == 0)
        {
            foreach (var s in muxed)
            {
                var mr = s.VideoResolution;
                var ytLabel = s.VideoQuality.Label;
                list.Add(
                    new Mp4QualityDto(
                        "muxed",
                        $"{ytLabel} · MP4",
                        $"{mr.Width}×{mr.Height} · single file",
                        $"muxed:{ytLabel}"));
            }
        }

        return list;
    }

    /// <summary>
    /// Two fixed options (128 / 256 kbps MP3 output) when at least one audio-only stream exists.
    /// </summary>
    public static IReadOnlyList<Mp3QualityDto> BuildMp3Options(StreamManifest manifest)
    {
        if (!manifest.GetAudioOnlyStreams().Any())
            return [];

        return
        [
            new Mp3QualityDto(256, "256kbps · MP3", "mp3-256"),
            new Mp3QualityDto(128, "128kbps · MP3", "mp3-128"),
        ];
    }

    public static IReadOnlyList<IStreamInfo> ResolveDownloadStreams(
        StreamManifest manifest,
        string format,
        string qualityKey)
    {
        var q = qualityKey.Trim();

        var idx = q.IndexOf(':');
        if (idx <= 0 || idx == q.Length - 1)
            throw new InvalidOperationException("Invalid quality parameter.");

        var mode = q[..idx];
        var token = q[(idx + 1)..];

        if (mode.Equals("merge", StringComparison.OrdinalIgnoreCase))
        {
            var video = manifest
                .GetVideoOnlyStreams()
                .Where(s => s.VideoQuality.Label == token)
                .OrderByDescending(s => s.Bitrate)
                .FirstOrDefault();

            if (video is null)
                throw new InvalidOperationException($"Video quality \"{token}\" was not found.");

            var audio = manifest.GetAudioOnlyStreams().TryGetWithHighestBitrate();
            if (audio is null)
                throw new InvalidOperationException("Could not obtain audio to mux with the video.");

            return [video, audio];
        }

        if (mode.Equals("muxed", StringComparison.OrdinalIgnoreCase))
        {
            var muxed = manifest
                .GetMuxedStreams()
                .Where(s => s.VideoQuality.Label == token)
                .OrderByDescending(s => s.Bitrate)
                .FirstOrDefault();

            if (muxed is null)
                throw new InvalidOperationException($"Quality \"{token}\" is not available as a single file.");

            return [muxed];
        }

        throw new InvalidOperationException("Unknown quality mode.");
    }
}

public record Mp4QualityDto(string Mode, string Label, string Description, string QualityKey);

public record Mp3QualityDto(int OutputKbps, string Label, string QualityKey);

public record VideoInfoResponse(
    string VideoId,
    string Title,
    string Author,
    string? Duration,
    string ThumbnailUrl,
    IReadOnlyList<Mp4QualityDto> Mp4Qualities,
    IReadOnlyList<Mp3QualityDto> Mp3Qualities);
