using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using ReactiveUI;
using System.ComponentModel;
using System.Windows.Input;
using Zametek.Common.ProjectPlan;
using Zametek.Contract.ProjectPlan;

namespace Zametek.ViewModel.ProjectPlan
{
    /// <summary>
    /// Undo and redo for the scenario on show, with copies of the whole scenario. When the edits come to rest, the history
    /// takes a copy (BuildProjectScenarioCopy, as the recovery copy does). An undo loads the copy before, in the way that an
    /// import that fails goes back to the scenario that it replaced. Thus each kind of edit has an undo: the grids, the
    /// dialogs, the dates and the settings of the scenario. A compilation marks the scenario too, so a copy whose inputs are
    /// the same as those of the copy before (see Fingerprint) is no step.
    /// </summary>
    public sealed class UndoViewModel
        : ViewModelBase, IUndoViewModel, IDisposable
    {
        /// <summary>
        /// The most steps that the history keeps.
        /// </summary>
        public const int Capacity = 100;

        /// <summary>
        /// The time without an edit after which the edits before are one step.
        /// </summary>
        public static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(400);

        private readonly ICoreViewModel m_CoreViewModel;
        private readonly ISettingService m_SettingService;
        private readonly IDialogService m_DialogService;
        private readonly ILogger<UndoViewModel> m_Logger;
        private readonly Lock m_Lock = new();
        private readonly LinkedList<ProjectScenarioModel> m_Undo = new();
        private readonly Stack<ProjectScenarioModel> m_Redo = new();
        private readonly ITimer m_Timer;
        private ProjectScenarioModel? m_Current;
        private string? m_CurrentText;
        private int m_ScenarioRevision = -1;
        private int m_UpdateRevision;

        public UndoViewModel(
            ICoreViewModel coreViewModel,
            ISettingService settingService,
            IDialogService dialogService,
            TimeProvider timeProvider,
            ILogger<UndoViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(coreViewModel);
            ArgumentNullException.ThrowIfNull(settingService);
            ArgumentNullException.ThrowIfNull(dialogService);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(logger);
            m_CoreViewModel = coreViewModel;
            m_SettingService = settingService;
            m_DialogService = dialogService;
            m_Logger = logger;

            UndoCommand = ReactiveCommand.CreateFromTask(() => StepAsync(isUndo: true), this.WhenAnyValue(x => x.CanUndo));
            RedoCommand = ReactiveCommand.CreateFromTask(() => StepAsync(isUndo: false), this.WhenAnyValue(x => x.CanRedo));

            m_Timer = timeProvider.CreateTimer(_ => Settle(), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            if (m_CoreViewModel is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged += OnCorePropertyChanged;
            }

            // The scenario on show when the history begins is its start.
            m_Timer.Change(SettleTime, Timeout.InfiniteTimeSpan);
        }

        #region IUndoViewModel Members

        private bool m_CanUndo;
        public bool CanUndo
        {
            get => m_CanUndo;
            private set => this.RaiseAndSetIfChanged(ref m_CanUndo, value);
        }

        private bool m_CanRedo;
        public bool CanRedo
        {
            get => m_CanRedo;
            private set => this.RaiseAndSetIfChanged(ref m_CanRedo, value);
        }

        public ICommand UndoCommand { get; }

        public ICommand RedoCommand { get; }

        #endregion

        /// <summary>
        /// Takes the edits since the last step as a new step, and a scenario that was loaded since as the start of a new
        /// history. The timer calls this when the edits come to rest. Public for the tests.
        /// </summary>
        public void Settle()
        {
            lock (m_Lock)
            {
                if (m_CoreViewModel.IsBusy || m_CoreViewModel.IsBulkUpdating)
                {
                    m_Timer.Change(SettleTime, Timeout.InfiniteTimeSpan);
                    return;
                }

                int scenarioRevision = m_CoreViewModel.ProjectScenarioRevision;
                int updateRevision = m_CoreViewModel.ProjectScenarioUpdateRevision;

                if (scenarioRevision != m_ScenarioRevision)
                {
                    m_Undo.Clear();
                    m_Redo.Clear();
                    if (m_SettingService.ScenarioId == Guid.Empty)
                    {
                        m_Current = null;
                        m_CurrentText = null;
                    }
                    else
                    {
                        TakeCurrent();
                    }
                }
                else if (updateRevision != m_UpdateRevision && m_Current is not null)
                {
                    ProjectScenarioModel previous = m_Current;
                    string? previousText = m_CurrentText;
                    TakeCurrent();
                    if (m_CurrentText != previousText)
                    {
                        m_Undo.AddLast(previous);
                        if (m_Undo.Count > Capacity)
                        {
                            m_Undo.RemoveFirst();
                        }
                        m_Redo.Clear();
                    }
                }

                m_ScenarioRevision = scenarioRevision;
                m_UpdateRevision = updateRevision;
                UpdateCans();
            }
        }

        /// <summary>
        /// One step back, or one step forward again. Public for the tests.
        /// </summary>
        public void Step(bool isUndo)
        {
            lock (m_Lock)
            {
                // Edits that have not come to rest yet are a step of their own, so that the undo takes them back first.
                Settle();
                if (m_Current is null
                    || (isUndo ? m_Undo.Count == 0 : m_Redo.Count == 0))
                {
                    return;
                }

                ProjectScenarioModel target;
                if (isUndo)
                {
                    target = m_Undo.Last!.Value;
                    m_Undo.RemoveLast();
                    m_Redo.Push(m_Current);
                }
                else
                {
                    target = m_Redo.Pop();
                    m_Undo.AddLast(m_Current);
                }

                try
                {
                    m_CoreViewModel.ProcessProjectScenario(target, m_SettingService.ScenarioId, m_SettingService.ScenarioTitle);
                }
                catch (GraphCompilationTimeoutException)
                {
                    // The scenario is whole, with no outputs.
                }

                m_CoreViewModel.IsProjectScenarioUpdated = true;

                // The load is a step of this history, and not the start of a new one.
                TakeCurrent();
                m_ScenarioRevision = m_CoreViewModel.ProjectScenarioRevision;
                m_UpdateRevision = m_CoreViewModel.ProjectScenarioUpdateRevision;
                UpdateCans();
            }
        }

        private async Task StepAsync(bool isUndo)
        {
            try
            {
                await Task.Run(() => Step(isUndo));
            }
            catch (Exception ex)
            {
                m_Logger.LogError(ex, "The undo history could not take a step");
                await m_DialogService.ShowErrorAsync(Resource.ProjectPlan.Titles.Title_Error, string.Empty, ex.Message);
            }
        }

        private void TakeCurrent()
        {
            m_Current = m_CoreViewModel.BuildProjectScenarioCopy();
            m_CurrentText = Fingerprint(m_Current);
        }

        // The scenario without what a compilation gives: the metrics, the times and slacks of the activities, the resource
        // dependencies and allocations, the successors and the layouts of the graphs. What remains is what a person edits.
        private static string Fingerprint(ProjectScenarioModel model) =>
            JsonConvert.SerializeObject(model with
            {
                EffectiveProjectStart = null,
                Metrics = new(),
                ResourceMetrics = [],
                SimulationSummary = null,
                ArrowGraphLayout = new(),
                VertexGraphLayout = new(),
                DependentActivities =
                [
                    .. model.DependentActivities.Select(x => x with
                    {
                        ResourceDependencies = [],
                        Successors = [],
                        Activity = x.Activity with
                        {
                            AllocatedToResources = [],
                            CanBeRemoved = false,
                            FreeSlack = null,
                            TotalSlack = null,
                            EarliestStartTime = null,
                            LatestStartTime = null,
                            EarliestFinishTime = null,
                            LatestFinishTime = null,
                            MinimumEarliestStartTime = null,
                            MaximumLatestFinishTime = null,
                        },
                    }),
                ],
            });

        private void UpdateCans()
        {
            CanUndo = m_Current is not null && m_Undo.Count > 0;
            CanRedo = m_Current is not null && m_Redo.Count > 0;
        }

        private void OnCorePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(ICoreViewModel.ProjectScenarioRevision)
                or nameof(ICoreViewModel.ProjectScenarioUpdateRevision)
                or nameof(ICoreViewModel.IsBusy))
            {
                m_Timer.Change(SettleTime, Timeout.InfiniteTimeSpan);
            }
        }

        public void Dispose()
        {
            if (m_CoreViewModel is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged -= OnCorePropertyChanged;
            }
            m_Timer.Dispose();
        }
    }
}
