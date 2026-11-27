using System.Text.Json;
using System.Text.RegularExpressions;

namespace RoboLAN;

public class PaneLayout
{
    // Columns[0] is 0 while the Name column is still auto-filling the pane.
    public int[] Columns { get; set; }
    public int SortColumn { get; set; }
    public bool SortDescending { get; set; }
}

public class WindowLayout
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Maximized { get; set; }
    public int MainSplit { get; set; }
    public int PaneSplit { get; set; }
    public PaneLayout Left { get; set; }
    public PaneLayout Right { get; set; }
    public int[] QueueColumns { get; set; }
}

// What to do with source files that already exist in the destination.
public enum ExistingFiles { Ask, Skip, ReplaceDifferent, ReplaceAll }

public class AppSettings
{
    public WindowLayout Layout { get; set; }
    public ExistingFiles Existing { get; set; } = ExistingFiles.Ask;
    public bool DarkMode { get; set; } = true;
    public int Threads { get; set; } = 32;
    public int Retries { get; set; } = 3;
    public int WaitSeconds { get; set; } = 5;
    public bool CopySubfolders { get; set; } = true;
    public bool ExcludeJunctions { get; set; } = true;
    public string IncludeFiles { get; set; } = "";
    public string ExcludeFiles { get; set; } = "";
    public string ExtraArgs { get; set; } = "";
    public string DefaultLocalPath { get; set; } = @"C:\";
    public bool ShortenNames { get; set; }
    // "Project Files (Mon) [[1a2b3c4d]]_v2_final" -> "Project Files"
    public string ShortenPattern { get; set; } = @"\s*\([A-Za-z]{3}\)\s*\[\[[0-9a-fA-F]+\]\].*$";
    public List<string> ManualPCs { get; set; } = new();
    public List<string> KnownPCs { get; set; } = new();

#if DEBUG
    // Keeps test runs away from the real settings file.
    static string FilePath => Environment.GetEnvironmentVariable("ROBOLAN_SETTINGS") ?? DefaultFilePath;
#else
    static string FilePath => DefaultFilePath;
#endif

    static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RoboLAN", "settings.json");

    public static AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings(); }
        catch { return new AppSettings(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public string DestinationName(string sourceName)
    {
        if (!ShortenNames || string.IsNullOrWhiteSpace(ShortenPattern)) return sourceName;
        try
        {
            string shortened = Regex.Replace(sourceName, ShortenPattern, "").Trim().TrimEnd('.');
            return shortened.Length > 0 ? shortened : sourceName;
        }
        catch (ArgumentException) { return sourceName; }
    }

    // Accepts "*.jpg, *.png", "*.jpg;*.png", "*.jpg *.png" and bare extensions like "jpg".
    public static List<string> ParseFilters(string text)
    {
        var result = new List<string>();
        foreach (string raw in Regex.Split(text ?? "", @"[,;]+|\s+(?=\*)"))
        {
            string token = raw.Trim().Trim('"');
            if (token.Length == 0) continue;
            result.Add(token.IndexOfAny(new[] { '*', '?', '.' }) < 0 ? "*." + token : token);
        }
        return result;
    }

    // Same idea as robocopy's file specs and /XF, matched on the file name.
    public bool PassesFilters(string fileName)
    {
        static bool Matches(string pattern, string name) =>
            System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(Path.GetFileName(pattern), name);
        var includes = ParseFilters(IncludeFiles);
        if (includes.Count > 0 && !includes.Any(p => Matches(p, fileName))) return false;
        return !ParseFilters(ExcludeFiles).Any(p => Matches(p, fileName));
    }

    // files: hand-picked names inside source. The drop asks about filtered ones first. Subfolders and both filters don't apply to them.
    public List<string> BuildArgs(string source, string dest, bool scanOnly, string[] files = null)
    {
        var args = new List<string> { source, dest };
        if (files != null) args.AddRange(files);
        else
        {
            args.AddRange(ParseFilters(IncludeFiles));
            if (CopySubfolders) args.Add("/E");
        }
        var excludes = files != null ? new List<string>() : ParseFilters(ExcludeFiles);
        if (excludes.Count > 0)
        {
            args.Add("/XF");
            args.AddRange(excludes);
        }
        // The scan lists identical files too, so the totals can follow whatever is chosen for existing files.
        if (scanOnly) args.AddRange(new[] { "/L", "/R:0", "/W:0", "/IS", "/IT" });
        else
        {
            args.AddRange(new[] { $"/MT:{Threads}", $"/R:{Retries}", $"/W:{WaitSeconds}" });
            if (Existing == ExistingFiles.Skip) args.AddRange(new[] { "/XC", "/XN", "/XO" });
            else if (Existing == ExistingFiles.ReplaceAll) args.AddRange(new[] { "/IS", "/IT" });
        }
        if (ExcludeJunctions) args.Add("/XJ");
        // Output format the progress parser depends on. File classes stay in so *EXTRA lines can be told apart.
        args.AddRange(new[] { "/NP", "/BYTES", "/NDL", "/NJH", "/NJS" });
        foreach (Match m in Regex.Matches(ExtraArgs ?? "", "\"[^\"]*\"|\\S+"))
        {
            string arg = m.Value.Trim('"');
            // Files land straight in the destination folder, so a purge would wipe everything else in it.
            if (files != null && arg.ToUpperInvariant() is "/MIR" or "/PURGE") continue;
            args.Add(arg);
        }
        return args;
    }

    // Returns a warning for extra switches that make robocopy delete files, or null if there are none.
    public static string DeleteWarning(string extraArgs)
    {
        var found = Regex.Matches(extraArgs ?? "", "\"[^\"]*\"|\\S+")
            .Select(m => m.Value.Trim('"').ToUpperInvariant())
            .Where(a => a is "/MIR" or "/PURGE" or "/MOV" or "/MOVE")
            .Distinct().ToList();
        if (found.Count == 0) return null;

        var lines = new List<string> { $"Extra switches include {string.Join(", ", found)}." };
        if (found.Any(a => a is "/MIR" or "/PURGE"))
            lines.Add("/MIR and /PURGE permanently delete files in the destination that are not in the source. They do not go to the Recycle Bin.");
        if (found.Any(a => a is "/MOV" or "/MOVE"))
            lines.Add("/MOV and /MOVE delete files from the source after copying them.");
        return string.Join(Environment.NewLine + Environment.NewLine, lines);
    }

    public static string FormatCommand(IEnumerable<string> args) =>
        "robocopy " + string.Join(" ", args.Select(a => a.Contains(' ') || a.Contains('<') ? $"\"{a}\"" : a));
}
