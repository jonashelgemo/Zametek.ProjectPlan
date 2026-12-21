using Microsoft.Extensions.Logging;
using System.ComponentModel;
using Zametek.Contract.ProjectPlan;

namespace Zametek.ViewModel.ProjectPlan
{
    /// <summary>
    /// Saves the project when the edits come to rest, while the setting AutoSave is on. It saves only a project that has a
    /// file, with the command Save, and so it never asks for a file name. A project with no file keeps its recovery copy.
    /// </summary>
    public sealed class AutoSaver
        : IDisposable
    {
        /// <summary>
        /// The time without an edit after which the project is saved.
        /// </summary>
        public static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

        private readonly IMainViewModel m_MainViewModel;
        private readonly ICoreViewModel m_CoreViewModel;
        private readonly ISettingService m_SettingService;
        private readonly IUIDispatcher m_UIDispatcher;
        private readonly ILogger<AutoSaver> m_Logger;
        private readonly ITimer m_Timer;
        private bool m_HasStarted;
        private bool m_IsSaving;

        public AutoSaver(
            IMainViewModel mainViewModel,
            ICoreViewModel coreViewModel,
            ISettingService settingService,
            IUIDispatcher uiDispatcher,
            TimeProvider timeProvider,
            ILogger<AutoSaver> logger)
        {
            ArgumentNullException.ThrowIfNull(mainViewModel);
            ArgumentNullException.ThrowIfNull(coreViewModel);
            ArgumentNullException.ThrowIfNull(settingService);
            ArgumentNullException.ThrowIfNull(uiDispatcher);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(logger);
            m_MainViewModel = mainViewModel;
            m_CoreViewModel = coreViewModel;
            m_SettingService = settingService;
            m_UIDispatcher = uiDispatcher;
            m_Logger = logger;
            m_Timer = timeProvider.CreateTimer(_ => m_UIDispatcher.Defer(() => _ = SaveIfDueAsync()), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Start()
        {
            if (m_HasStarted)
            {
                return;
            }
            m_HasStarted = true;
            if (m_CoreViewModel is INotifyPropertyChanged core)
            {
                core.PropertyChanged += OnPropertyChanged;
            }
            if (m_MainViewModel is INotifyPropertyChanged main)
            {
                main.PropertyChanged += OnPropertyChanged;
            }
        }

        /// <summary>
        /// Whether a save is due now: the setting is on, the project has a file and changes, and nothing is busy.
        /// </summary>
        public bool IsDue =>
            m_SettingService.AutoSave
            && m_MainViewModel.ProjectHasChanges
            && !m_MainViewModel.IsBusy
            && !m_CoreViewModel.IsBusy
            && m_SettingService.IsTitleBoundToFilename
            && !string.IsNullOrWhiteSpace(m_SettingService.ProjectTitle);

        /// <summary>
        /// Saves when a save is due. The timer calls this on the UI thread, as the command Save runs. Public for the tests.
        /// </summary>
        public async Task SaveIfDueAsync()
        {
            if (m_IsSaving || !IsDue)
            {
                return;
            }
            m_IsSaving = true;
            try
            {
                m_Logger.LogInformation("Saving the project automatically");
                // The save shows its own error.
                await m_MainViewModel.SaveProjectFileAsync();
            }
            finally
            {
                m_IsSaving = false;
            }
        }

        private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(ICoreViewModel.ProjectScenarioUpdateRevision)
                or nameof(IMainViewModel.ProjectHasChanges)
                or nameof(IMainViewModel.IsBusy)
                or nameof(IMainViewModel.AutoSave))
            {
                m_Timer.Change(Delay, Timeout.InfiniteTimeSpan);
            }
        }

        public void Dispose()
        {
            if (m_CoreViewModel is INotifyPropertyChanged core)
            {
                core.PropertyChanged -= OnPropertyChanged;
            }
            if (m_MainViewModel is INotifyPropertyChanged main)
            {
                main.PropertyChanged -= OnPropertyChanged;
            }
            m_Timer.Dispose();
        }
    }
}
