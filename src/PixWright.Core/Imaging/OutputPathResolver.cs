using System.Text;
using PixWright.Core.Models;

namespace PixWright.Core.Imaging;

/// <summary>
/// Generates safe, collision-free output paths. Never returns the input path and never
/// returns a path that already exists or has been reserved earlier in the same batch.
/// </summary>
public static class OutputPathResolver
{
    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string SanitizeBaseName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "image";
        }

        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (char c in name.Trim())
        {
            if (char.IsControl(c) || Array.IndexOf(invalid, c) >= 0)
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(c);
            }
        }

        string cleaned = sb.ToString().Trim().TrimEnd('.', ' ');
        if (cleaned.Length > 100)
        {
            cleaned = cleaned[..100].TrimEnd('.', ' ');
        }

        if (string.IsNullOrWhiteSpace(cleaned) || cleaned is "." or "..")
        {
            cleaned = "image";
        }

        if (ReservedDeviceNames.Contains(cleaned))
        {
            cleaned = "_" + cleaned;
        }

        return cleaned;
    }

    public static string Resolve(
        string inputPath,
        ImageFormat outputFormat,
        string outputDirectory,
        ISet<string> reservedOutputPaths)
    {
        string fullInput = Path.GetFullPath(inputPath);
        string fullOutputDir = Path.GetFullPath(outputDirectory);
        string extension = outputFormat.Extension();
        string baseName = SanitizeBaseName(Path.GetFileNameWithoutExtension(fullInput));

        string stem = baseName;
        string candidate = Path.Combine(fullOutputDir, stem + extension);

        if (IsBlocked(candidate, fullInput, reservedOutputPaths))
        {
            stem = baseName + "_pixwright";
            candidate = Path.Combine(fullOutputDir, stem + extension);
            int counter = 2;
            while (IsBlocked(candidate, fullInput, reservedOutputPaths))
            {
                candidate = Path.Combine(fullOutputDir, $"{stem} ({counter}){extension}");
                counter++;
            }
        }

        reservedOutputPaths.Add(candidate);
        return candidate;
    }

    private static bool IsBlocked(string candidate, string fullInput, ISet<string> reservedOutputPaths)
    {
        if (string.Equals(candidate, fullInput, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (reservedOutputPaths.Contains(candidate))
        {
            return true;
        }

        return File.Exists(candidate) || Directory.Exists(candidate);
    }
}
