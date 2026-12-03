using Xplore.Core.Logging;

namespace Xplore.Core.Settings;

// Where the app opens: Default: the drive list; Restore: the tabs of the previous session; Custom: one tab at the custom folder.
public enum StartMode { Default, Restore, Custom }

// What the app opens at startup. Type: see StartMode; CustomPath: the folder for Type=Custom.
public sealed record StartLocation(StartMode Type = StartMode.Default, string? CustomPath = null)
{
    public StartLocation() : this(StartMode.Default) { }
}

// A bookmarked folder. Name: display name in the tree; Path: full folder path.
public sealed record Bookmark(string Name, string Path)
{
    public Bookmark() : this("", "") { }
}

// An application remembered for "Open with". Name: menu label; Path: executable, or the shell handler id for packaged apps; Icon: "file,index" icon location.
public sealed record OpenWithApp(string Name, string Path, string? Icon = null)
{
    public OpenWithApp() : this("", "") { }
}

// HistoryDepth: max length of the undo history path before its oldest action is dropped;
// ForwardSlashes: show and copy paths with "/" instead of "\";
// NewItemPrompt: ask for the name of a new folder or file before creating it instead of creating it and renaming in place;
// StartLocation: what the app opens at startup;
// PrefixTimeoutMs: max pause in milliseconds between typed characters of one prefix search in the details view;
// Language: culture name of the UI language such as "ru", null for the language of the operating system;
// FoldersFirst: list folders before files in the details view instead of sorting them together;
// DateFormat, LongTimeFormat, ShortTimeFormat: custom .NET patterns for dates and times, null for the regional settings of the operating system;
// LogLevel: the lowest severity written to the log files (Debug, Info, Warning, Error, Off);
// LogRetentionDays: log files older than this many days are deleted at startup.
public sealed record AppSettings(
    int HistoryDepth = AppSettings.DefaultHistoryDepth,
    bool ForwardSlashes = false,
    bool NewItemPrompt = false,
    StartLocation? StartLocation = null,
    int PrefixTimeoutMs = AppSettings.DefaultPrefixTimeoutMs,
    string? Language = null,
    bool FoldersFirst = true,
    string? DateFormat = null,
    string? LongTimeFormat = null,
    string? ShortTimeFormat = null,
    LogLevel LogLevel = LogLevel.Info,
    int LogRetentionDays = AppSettings.DefaultLogRetentionDays)
{
    public const int DefaultHistoryDepth = 100;
    public const int DefaultPrefixTimeoutMs = 1000;
    public const int DefaultLogRetentionDays = 14;

    public AppSettings() : this(DefaultHistoryDepth) { }

    public static string OpenWithKey(string path) =>
        (Path.GetExtension(path) is { Length: > 0 } ext ? ext : Path.GetFileName(path)).ToLowerInvariant();

    public static AppSettings Default { get; } = new();
}
