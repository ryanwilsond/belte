
namespace CommandLine;

/// <summary>
/// Flags that tell the <see cref="BuckleCommandLine" /> what dialogs to display.
/// </summary>
public struct ShowDialogs {
    /// <summary>
    /// Display help dialog.
    /// </summary>
    public bool help;

    /// <summary>
    /// Display machine information dialog.
    /// </summary>
    public bool machine;

    /// <summary>
    /// Display compiler version information dialog.
    /// </summary>
    public bool version;

    /// <summary>
    /// Display cleared submission information dialog.
    /// </summary>
    public bool clearSubmissions;

    /// <summary>
    /// Display cleared cache information dialog.
    /// </summary>
    public bool clearCache;

    /// <summary>
    /// Display cache info.
    /// </summary>
    public bool cacheInfo;

    /// <summary>
    /// Display error help.
    /// </summary>
    public string error;

    /// <summary>
    /// Displays a message when starting and finishing compilation.
    /// </summary>
    public bool startStop;
}
