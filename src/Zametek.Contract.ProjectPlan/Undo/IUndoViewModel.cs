using System.Windows.Input;

namespace Zametek.Contract.ProjectPlan
{
    // The history of the edits of the scenario on show. Each edit, or each group of edits close together in time, is one
    // step. A load of a scenario starts the history again.
    public interface IUndoViewModel
    {
        bool CanUndo { get; }

        bool CanRedo { get; }

        ICommand UndoCommand { get; }

        ICommand RedoCommand { get; }
    }
}
