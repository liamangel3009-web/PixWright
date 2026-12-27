using PixWright.Core.Models;

namespace PixWright.Core.Services;

public sealed class ImportExpansion
{
    public List<string> Files { get; } = [];
    public List<string> Warnings { get; } = [];
    public int UnsupportedFileCount { get; set; }
}

public interface IImportService
{
    ImportExpansion ExpandPaths(IEnumerable<string> droppedOrSelectedPaths, bool includeSubfolders);
    IReadOnlyList<string> GetFilesFromFolder(string folder, bool includeSubfolders);
}

public sealed class ImportService : IImportService
{
    public ImportExpansion ExpandPaths(IEnumerable<string> droppedOrSelectedPaths, bool includeSubfolders)
    {
        var result = new ImportExpansion();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string rawPath in droppedOrSelectedPaths)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                continue;
            }

            string path;
            try
            {
                path = Path.GetFullPath(rawPath.Trim().Trim('"'));
            }
            catch (Exception)
            {
                result.Warnings.Add($"Skipped an invalid path: {rawPath}");
                continue;
            }

            if (File.Exists(path))
            {
                if (ImageFormatExtensions.IsSupportedExtension(path))
                {
                    if (seen.Add(path))
                    {
                        result.Files.Add(path);
                    }
                }
                else
                {
                    result.UnsupportedFileCount++;
                }
            }
            else if (Directory.Exists(path))
            {
                foreach (string file in GetFilesFromFolder(path, includeSubfolders))
                {
                    if (seen.Add(file))
                    {
                        result.Files.Add(file);
                    }
                }
            }
            else
            {
                result.Warnings.Add($"Skipped a path that no longer exists: {Path.GetFileName(path)}");
            }
        }

        result.Files.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    public IReadOnlyList<string> GetFilesFromFolder(string folder, bool includeSubfolders)
    {
        var files = new List<string>();
        string fullFolder;
        try
        {
            fullFolder = Path.GetFullPath(folder);
        }
        catch (Exception)
        {
            return files;
        }

        if (!Directory.Exists(fullFolder))
        {
            return files;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = true,
            // Never traverse junctions/symlinks into unrelated locations and skip system files.
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
            MatchCasing = MatchCasing.CaseInsensitive
        };

        try
        {
            foreach (string file in Directory.EnumerateFiles(fullFolder, "*", options))
            {
                if (ImageFormatExtensions.IsSupportedExtension(file))
                {
                    files.Add(Path.GetFullPath(file));
                }
            }
        }
        catch (Exception)
        {
            // Return whatever could be enumerated safely.
        }

        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }
}
