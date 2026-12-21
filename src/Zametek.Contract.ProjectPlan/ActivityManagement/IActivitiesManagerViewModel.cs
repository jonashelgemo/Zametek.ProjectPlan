using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Zametek.Contract.ProjectPlan
{
    public interface IActivitiesManagerViewModel
        : IDisposable
    {
        bool IsBusy { get; }

        bool HasStaleOutputs { get; }

        bool ShowDates { get; }

        bool HasCompilationErrors { get; }

        bool HasSelectedActivity { get; }

        bool HasSelectedActivities { get; }

        bool HideCost { get; }

        bool HideBilling { get; }

        IReadOnlyList<IManagedActivityViewModel> RawActivities { get; }

        ReadOnlyObservableCollection<IManagedActivityViewModel> Activities { get; }

        ObservableCollection<IManagedActivityViewModel> OrderableActivities { get; }

        ICommand SetSelectedManagedActivitiesCommand { get; }

        ICommand AddManagedActivityCommand { get; }

        ICommand InsertManagedActivityCommand { get; }

        ICommand RemoveManagedActivitiesCommand { get; }

        ICommand EditManagedActivitiesCommand { get; }

        ICommand DuplicateManagedActivityCommand { get; }

        ICommand RenumberActivitiesCommand { get; }

        ICommand AddMilestoneCommand { get; }

        // Takes the optimistic and the pessimistic duration of the selected activities back to their most likely duration.
        ICommand ResetEstimatesCommand { get; }

        Task ReportErrorAsync(string message);

        // The selected activities, in the order of their ids.
        IReadOnlyList<IManagedActivityViewModel> GetSelectedActivities();

        // Whether each selected activity, other than the activity itself, depends on the activity.
        bool SelectedActivitiesDependOn(int dependencyId);

        // Removes the dependency from each selected activity when each of them has it; else adds it to each of them that
        // does not. An activity does not depend on itself. Each change is an edit, as a cell of the grid makes it.
        void ToggleDependencyOfSelectedActivities(int dependencyId);
    }
}
