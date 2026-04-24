namespace Yt2All.Media;

internal static class FfmpegLocator
{
    /// <summary>
    /// Returns the absolute path to the FFmpeg executable, or null so YoutubeExplode.Converter resolves "ffmpeg" from PATH.
    /// </summary>
    public static string? Resolve(IConfiguration configuration)
    {
        var configured = configuration["FFmpeg:Path"];
        if (string.IsNullOrWhiteSpace(configured))
            configured = Environment.GetEnvironmentVariable("FFMPEG_PATH");

        if (!string.IsNullOrWhiteSpace(configured))
        {
            var full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured.Trim()));
            if (File.Exists(full))
                return full;
        }

        var baseDir = AppContext.BaseDirectory;
        var exe = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";

        foreach (var relative in new[] { Path.Combine("ffmpeg", exe), Path.Combine("ffmpeg", "bin", exe) })
        {
            var candidate = Path.Combine(baseDir, relative);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }
}
