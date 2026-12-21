namespace Zametek.ViewModel.ProjectPlan
{
    /// <summary>
    /// The base of each view model that fills a page of a workspace.
    /// </summary>
    public class ToolViewModelBase
        : ViewModelBase
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;
    }
}
