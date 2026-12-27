using System.Globalization;

namespace PixWright.Core.Utilities;

public static class Formatting
{
    public static string FormatBytes(long bytes)
    {
        long abs = Math.Abs(bytes);
        if (abs < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        double value = bytes;
        string[] units = ["KB", "MB", "GB", "TB"];
        int unitIndex = -1;
        do
        {
            value /= 1024.0;
            unitIndex++;
        } while (Math.Abs(value) >= 1024.0 && unitIndex < units.Length - 1);

        string format = Math.Abs(value) >= 100 ? "0" : Math.Abs(value) >= 10 ? "0.0" : "0.00";
        return value.ToString(format, CultureInfo.InvariantCulture) + " " + units[unitIndex];
    }

    public static string FormatSaved(long bytesSaved, double percent)
    {
        // The UI is English, so percentages use a dot decimal separator regardless of Windows regional settings.
        string percentText = Math.Abs(percent).ToString("0.#", CultureInfo.InvariantCulture);

        if (bytesSaved > 0)
        {
            return $"Saved {FormatBytes(bytesSaved)} ({percentText}%)";
        }

        if (bytesSaved < 0)
        {
            return $"Size increased by {FormatBytes(-bytesSaved)} ({percentText}%)";
        }

        return "No size change";
    }

    public static string FormatDimensions(int width, int height) => $"{width} × {height}";
}
