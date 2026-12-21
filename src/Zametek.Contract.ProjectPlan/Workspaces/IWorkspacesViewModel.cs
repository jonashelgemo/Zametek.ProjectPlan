using System.Windows.Input;

namespace Zametek.Contract.ProjectPlan
{
    /// <summary>
    /// The workspaces of the main window: a list of a few, each with a few pages, in place of a dock of
    /// every tool at once. Exactly one workspace, and one page of it, is on show.
    /// </summary>
    public interface IWorkspacesViewModel
    {
        IReadOnlyList<IWorkspaceViewModel> Workspaces { get; }

        IWorkspaceViewModel SelectedWorkspace { get; set; }

        /// <summary>
        /// The project metrics, for the summary that each workspace shows.
        /// </summary>
        IMetricManagerViewModel Metrics { get; }

        /// <summary>
        /// Shows the workspace at the index of the parameter (an int, or a string of one).
        /// </summary>
        ICommand SelectWorkspaceCommand { get; }

        ICommand NextPageCommand { get; }

        ICommand PreviousPageCommand { get; }

        /// <summary>
        /// Shows the output of the compilation, which lists the errors of the plan.
        /// </summary>
        ICommand ShowOutputCommand { get; }

        /// <summary>
        /// Shows the page whose content is this tool, and its workspace.
        /// </summary>
        void Show(object tool);
    }

    public interface IWorkspaceViewModel
    {
        string Title { get; }

        /// <summary>
        /// The key of the icon resource.
        /// </summary>
        string Icon { get; }

        /// <summary>
        /// The key gesture that shows the workspace, as text.
        /// </summary>
        string Gesture { get; }

        bool IsSelected { get; }

        IReadOnlyList<IWorkspacePageViewModel> Pages { get; }

        IWorkspacePageViewModel SelectedPage { get; set; }

        bool HasManyPages { get; }
    }

    public interface IWorkspacePageViewModel
    {
        string Title { get; }

        /// <summary>
        /// The tool that fills the page.
        /// </summary>
        object Content { get; }

        /// <summary>
        /// An optional tool at the left of the page, beside the content.
        /// </summary>
        object? Side { get; }

        bool HasSide { get; }

        bool IsSelected { get; }
    }
}
