namespace Zametek.Common.ProjectPlan
{
    [Serializable]
    public record AppSettingsModel
    {
        // Referenced by the command line tool as well, so its --compile-timeout
        // option and this setting cannot drift apart.
        public const int DefaultCompilationTimeoutMilliseconds = 5_000;

        public string Version { get; init; } = string.Empty;

        public string ProjectDirectory { get; init; } = string.Empty;

        public bool DefaultShowDates { get; init; } = false;

        public bool DefaultUseClassicDates { get; init; } = false;

        public NonWorkingDayMode DefaultNonWorkingDayMode { get; init; } = default;

        public bool DefaultHideCost { get; init; } = false;

        public bool DefaultHideBilling { get; init; } = false;

        public string SelectedTheme { get; init; } = string.Empty;

        public int MaxRecentProjectFilePaths { get; init; } = 10;

        public List<string> RecentProjectFilePaths { get; init; } = [];

        // How long a graph compilation is allowed to run before it is cancelled, in
        // milliseconds. Zero or less means no limit. There is no UI for this - like
        // the recent file cap above, it is an escape hatch for the settings file, for
        // the rare plan that legitimately needs longer than the default.
        public int CompilationTimeoutMilliseconds { get; init; } = DefaultCompilationTimeoutMilliseconds;

        // Whether the application writes a recovery copy of a plan with changes, at an interval. A settings file
        // from before this setting has no word of it, and so the copies are on.
        public bool KeepRecoveryCopy { get; init; } = true;

        // Whether the application saves a project that has a file after each edit. It is off until the user turns it
        // on, and a settings file from before this setting has no word of it.
        public bool AutoSave { get; init; } = false;

        // The size of the text, in pixels. A settings file from before this setting has the size of the theme.
        public double FontSize { get; init; } = DefaultFontSize;

        public const double DefaultFontSize = 13;

        // The name of the culture that formats the dates and the numbers, such as nb-NO. Empty for the culture of the
        // system. It does not change the language of the text.
        public string Locale { get; init; } = string.Empty;

        public const double MinFontSize = 10;

        public const double MaxFontSize = 24;

        // Whether the application takes agents (MCP) on its socket, so that an agent can work with the open plan. It is
        // off until the user turns it on, and a settings file from before this setting has no word of it.
        public bool AllowAgentConnections { get; init; } = false;
    }
}
