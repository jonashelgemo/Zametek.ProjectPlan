using Microsoft.Extensions.Logging;
using System.ComponentModel;
using System.Security.Cryptography;
using Zametek.Contract.ProjectPlan;

namespace Zametek.ViewModel.ProjectPlan
{
    /// <summary>
    /// Loads the open project again when another program changes its file: an agent that writes the file, or zpp. The open
    /// asks first when the window has unsaved edits, as each open does.
    /// </summary>
    /// <remarks>
    /// The application writes the file too, with Save and with auto save. Thus the reloader keeps a hash of the content
    /// that the application read or wrote last, and a change to the file that gives the same content is no change.
    /// </remarks>
    public sealed class FileReloader
        : IDisposable
    {
        /// <summary>
        /// The time without a change to the file after which the reloader looks at it: a program can write a file in parts.
        /// </summary>
        public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(500);

        private readonly IMainViewModel m_MainViewModel;
        private readonly ISettingService m_SettingService;
        private readonly IUIDispatcher m_UIDispatcher;
        private readonly ILogger<FileReloader> m_Logger;
        private readonly ITimer m_Timer;
        private FileSystemWatcher? m_Watcher;
        private string? m_Path;
        private byte[]? m_KnownHash;
        private bool m_HasStarted;
        private bool m_IsReloading;

        public FileReloader(
            IMainViewModel mainViewModel,
            ISettingService settingService,
            IUIDispatcher uiDispatcher,
            TimeProvider timeProvider,
            ILogger<FileReloader> logger)
        {
            ArgumentNullException.ThrowIfNull(mainViewModel);
            ArgumentNullException.ThrowIfNull(settingService);
            ArgumentNullException.ThrowIfNull(uiDispatcher);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(logger);
            m_MainViewModel = mainViewModel;
            m_SettingService = settingService;
            m_UIDispatcher = uiDispatcher;
            m_Logger = logger;
            m_Timer = timeProvider.CreateTimer(_ => m_UIDispatcher.Defer(() => _ = ReloadIfChangedAsync()), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Start()
        {
            if (m_HasStarted)
            {
                return;
            }
            m_HasStarted = true;
            if (m_MainViewModel is INotifyPropertyChanged main)
            {
                main.PropertyChanged += OnPropertyChanged;
            }
            Track();
        }

        /// <summary>
        /// The file of the open project, or null when the project has no file.
        /// </summary>
        public string? ProjectFile =>
            m_SettingService.IsTitleBoundToFilename && !string.IsNullOrWhiteSpace(m_SettingService.ProjectTitle)
                ? $@"{Path.Combine(m_SettingService.ProjectDirectory, m_SettingService.ProjectTitle)}.{Resource.ProjectPlan.Filters.Filter_ProjectFileExtension}"
                : null;

        private bool IsBusy =>
            m_MainViewModel.IsOpening || m_MainViewModel.IsSaving || m_MainViewModel.IsSavingAs || m_MainViewModel.IsBusy;

        /// <summary>
        /// Watches the file of the open project, and takes its content as known. The reloader calls it after each open and
        /// save of the application. Public for the tests.
        /// </summary>
        public void Track()
        {
            string? path = ProjectFile;
            if (path != m_Path)
            {
                m_Watcher?.Dispose();
                m_Watcher = null;
                m_Path = path;
                if (path is not null && Path.GetDirectoryName(path) is { Length: > 0 } directory && Directory.Exists(directory))
                {
                    // An editor or an agent can write a new file and rename it over the old one, and so the reloader
                    // watches the name in the folder, not the file.
                    m_Watcher = new FileSystemWatcher(directory, Path.GetFileName(path))
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime,
                    };
                    m_Watcher.Changed += OnFileEvent;
                    m_Watcher.Created += OnFileEvent;
                    m_Watcher.Renamed += OnFileEvent;
                    m_Watcher.EnableRaisingEvents = true;
                }
            }
            m_KnownHash = path is null ? null : HashOf(path);
        }

        /// <summary>
        /// Loads the project again when its file has content that the application did not read or write. The timer calls
        /// it on the UI thread, as the command Open runs. Public for the tests.
        /// </summary>
        public async Task ReloadIfChangedAsync()
        {
            if (m_IsReloading || m_Path is null || m_Path != ProjectFile)
            {
                return;
            }
            if (IsBusy)
            {
                m_Timer.Change(Delay, Timeout.InfiniteTimeSpan);
                return;
            }
            byte[]? hash = HashOf(m_Path);
            if (hash is null || (m_KnownHash is not null && hash.AsSpan().SequenceEqual(m_KnownHash)))
            {
                return;
            }

            // Once for each content: an answer of no to the question of the open is not asked again.
            m_KnownHash = hash;
            m_IsReloading = true;
            try
            {
                m_Logger.LogInformation("Another program changed {ProjectFile}: loading it again", m_Path);
                await m_MainViewModel.OpenProjectFileAsync(m_Path);
            }
            finally
            {
                m_IsReloading = false;
            }
        }

        // A file that is gone, or that another program holds, has no hash for now: its next change brings the reloader back.
        private static byte[]? HashOf(string path)
        {
            try
            {
                using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return SHA256.HashData(stream);
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        private void OnFileEvent(object sender, FileSystemEventArgs e) => m_Timer.Change(Delay, Timeout.InfiniteTimeSpan);

        // After an open or a save of the application, its content is the known content.
        private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(IMainViewModel.IsOpening) or nameof(IMainViewModel.IsSaving) or nameof(IMainViewModel.IsSavingAs)
                && !IsBusy)
            {
                m_UIDispatcher.Defer(Track);
            }
        }

        public void Dispose()
        {
            if (m_MainViewModel is INotifyPropertyChanged main)
            {
                main.PropertyChanged -= OnPropertyChanged;
            }
            m_Watcher?.Dispose();
            m_Timer.Dispose();
        }
    }
}
