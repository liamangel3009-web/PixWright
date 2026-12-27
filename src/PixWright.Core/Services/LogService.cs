namespace PixWright.Core.Services;

public static class LogService
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? ex = null)
    {
        Write("ERROR", ex == null ? message : $"{message}: {ex.GetType().Name}: {ex.Message}");
    }

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.LogsDirectory);
                string file = Path.Combine(AppPaths.LogsDirectory, "pixwright.log");
                string line = $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(file, line);
            }
        }
        catch
        {
            // Logging must never break image processing or UI flows.
        }
    }
}
