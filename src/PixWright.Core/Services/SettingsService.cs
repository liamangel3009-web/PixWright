using System.Text.Json;
using System.Text.Json.Serialization;
using PixWright.Core.Models;

namespace PixWright.Core.Services;

public sealed class SettingsService
{
    private readonly object _gate = new();
    private readonly string _filePath;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string FilePath => _filePath;
    public AppSettings Current { get; private set; }
    public event EventHandler? Changed;

    public SettingsService(string? filePath = null)
    {
        _filePath = filePath ?? AppPaths.SettingsFile;
        Current = LoadFromDisk();
    }

    public static AppSettings CreateDefaults() => new()
    {
        OutputFolder = AppPaths.DefaultOutputFolder
    };

    private AppSettings LoadFromDisk()
    {
        AppSettings settings;
        try
        {
            if (File.Exists(_filePath))
            {
                string json = File.ReadAllText(_filePath);
                settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? CreateDefaults();
            }
            else
            {
                settings = CreateDefaults();
            }
        }
        catch (Exception)
        {
            TryBackUpCorruptFile();
            settings = CreateDefaults();
        }

        settings.Normalize();
        return settings;
    }

    private void TryBackUpCorruptFile()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                string backup = _filePath + ".corrupt";
                File.Copy(_filePath, backup, overwrite: true);
            }
        }
        catch
        {
            // Ignore backup issues: a corrupt settings file must never stop the application.
        }
    }

    public void Save()
    {
        lock (_gate)
        {
            Current.Normalize();
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string json = JsonSerializer.Serialize(Current, SerializerOptions);
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch
                    {
                        // Ignore best-effort temp cleanup.
                    }
                }
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Update(Action<AppSettings> mutate)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        lock (_gate)
        {
            mutate(Current);
            Current.Normalize();
        }

        Save();
    }

    public void Replace(AppSettings newSettings)
    {
        ArgumentNullException.ThrowIfNull(newSettings);
        lock (_gate)
        {
            Current = newSettings.Clone();
            Current.Normalize();
        }

        Save();
    }

    public void Reload()
    {
        lock (_gate)
        {
            Current = LoadFromDisk();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
