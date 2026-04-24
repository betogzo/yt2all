using System.Diagnostics;

namespace Yt2All.Media;

internal static class Mp3TranscodeHelper
{
    /// <summary>
    /// Produces constant-bitrate MP3 (kbps) from any audio FFmpeg can decode.
    /// </summary>
    public static async Task EncodeAsync(
        string ffmpegExecutable,
        string inputPath,
        string outputMp3Path,
        int outputKbps,
        CancellationToken cancellationToken)
    {
        if (outputKbps is not (128 or 256))
            throw new ArgumentOutOfRangeException(nameof(outputKbps), "Use 128 or 256 kbps.");

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegExecutable,
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-hide_banner");
        psi.ArgumentList.Add("-nostdin");
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add(inputPath);
        psi.ArgumentList.Add("-vn");
        psi.ArgumentList.Add("-ar");
        psi.ArgumentList.Add("44100");
        psi.ArgumentList.Add("-ac");
        psi.ArgumentList.Add("2");
        psi.ArgumentList.Add("-c:a");
        psi.ArgumentList.Add("libmp3lame");
        psi.ArgumentList.Add("-b:a");
        psi.ArgumentList.Add($"{outputKbps}k");
        psi.ArgumentList.Add(outputMp3Path);

        using var proc = Process.Start(psi);
        if (proc is null)
            throw new InvalidOperationException("Could not start FFmpeg.");

        await proc.WaitForExitAsync(cancellationToken);
        if (proc.ExitCode != 0)
        {
            var err = await proc.StandardError.ReadToEndAsync(cancellationToken);
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(err) ? $"FFmpeg exited with code {proc.ExitCode}." : err.Trim());
        }
    }
}
