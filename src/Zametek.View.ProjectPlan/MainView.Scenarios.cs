using Avalonia.Input;
using Avalonia.Threading;
using Splat;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Zametek.Contract.ProjectPlan;
using Labels = Zametek.Resource.ProjectPlan.Labels;
using Titles = Zametek.Resource.ProjectPlan.Titles;

namespace Zametek.View.ProjectPlan
{
    // The scenarios from the keyboard, to try a variant of the plan and go back: fork the scenario on show, go to any
    // scenario by name, rename it, and put it in or out of the comparison. The work is on the seams that the agents use
    // (IProjectScenarioManagerViewModel), on the task pool, as for an agent.
    public partial class MainView
    {
        private static IProjectScenarioManagerViewModel? Scenarios(IWorkspacesViewModel workspaces) =>
            workspaces.Workspaces.SelectMany(x => x.Pages)
                .SelectMany(x => new[] { x.Content, x.Side })
                .OfType<IProjectScenarioManagerViewModel>()
                .FirstOrDefault();

        private static IManagedNodeViewModel? ScenarioOnShow(IProjectScenarioManagerViewModel scenarios) =>
            scenarios.RawFlattenedNodes.FirstOrDefault(x => !x.IsFolder && x.IsLoaded);

        private List<AppCommand> ScenarioCommands(IWorkspacesViewModel workspaces, KeyModifiers command)
        {
            if (Scenarios(workspaces) is not IProjectScenarioManagerViewModel scenarios)
            {
                return [];
            }
            Func<bool> hasScenario = () => ScenarioOnShow(scenarios) is not null;
            IWorkspaceViewModel? compare = workspaces.Workspaces.FirstOrDefault(x => x.Pages.Any(p => p.Side == scenarios || p.Content == scenarios));

            List<AppCommand> commands =
            [
                new(Labels.Label_GoToScenario, () => OpenScenarioPicker(scenarios), Key.P, command),
                new(Labels.Label_ForkScenario, () => ForkScenario(scenarios), Key.B, command, hasScenario),
                new(Labels.Label_RenameScenario, () => RenameScenario(scenarios), IsAvailable: hasScenario),
                new(Labels.Label_TrackScenarioOn, () => ScenarioOnShow(scenarios)!.IsTracked = true, IsAvailable: () => ScenarioOnShow(scenarios) is { IsTracked: false }),
                new(Labels.Label_TrackScenarioOff, () => ScenarioOnShow(scenarios)!.IsTracked = false, IsAvailable: () => ScenarioOnShow(scenarios) is { IsTracked: true }),
            ];
            if (compare is not null)
            {
                commands.Add(new AppCommand(Labels.Label_CompareScenarios, () => GoTo(compare, null)));
            }
            return commands;
        }

        private void OpenScenarioPicker(IProjectScenarioManagerViewModel scenarios)
        {
            List<QuickPickItem> items =
            [
                .. scenarios.RawFlattenedNodes
                    .Where(x => !x.IsFolder)
                    .Select(x =>
                    {
                        Guid id = x.Id;
                        return new QuickPickItem(x.Name, FolderOf(scenarios, x), _ => RunScenarioWork(() => scenarios.LoadProjectScenario(id)))
                        {
                            IsChecked = x.IsLoaded,
                        };
                    }),
            ];
            QuickPick.Open(string.Empty, Labels.Label_ScenarioWatermark, Labels.Label_ScenarioHint, items, stayOpen: false);
        }

        // The folders above the scenario, which tell two scenarios of one name apart.
        private static string FolderOf(IProjectScenarioManagerViewModel scenarios, IManagedNodeViewModel node) =>
            scenarios.GetNodeParent(node.Id) is IManagedNodeViewModel parent && parent.ParentId != Guid.Empty
                ? scenarios.GetNodePath(parent.Id)
                : string.Empty;

        private void ForkScenario(IProjectScenarioManagerViewModel scenarios)
        {
            if (ScenarioOnShow(scenarios) is not IManagedNodeViewModel source)
            {
                return;
            }
            // The scenario manager makes the name free, so Enter at once gives a copy next to the scenario.
            QuickPick.OpenInput(
                string.Format(CultureInfo.CurrentCulture, Labels.Label_ForkHeading, source.Name),
                Labels.Label_ScenarioNameWatermark,
                Labels.Label_NameHint,
                source.Name,
                name => RunScenarioWork(() => scenarios.BranchLoadedProjectScenario(name, [])));
        }

        private void RenameScenario(IProjectScenarioManagerViewModel scenarios)
        {
            if (ScenarioOnShow(scenarios) is not IManagedNodeViewModel node)
            {
                return;
            }
            Guid id = node.Id;
            QuickPick.OpenInput(
                string.Format(CultureInfo.CurrentCulture, Labels.Label_RenameHeading, node.Name),
                Labels.Label_ScenarioNameWatermark,
                Labels.Label_NameHint,
                node.Name,
                name => RunScenarioWork(() => scenarios.RenameProjectScenarioNode(id, name)));
        }

        // The seams throw an InvalidOperationException with a message for the user when they cannot do the work.
        private static void RunScenarioWork(Action work) =>
            _ = Task.Run(() =>
            {
                try
                {
                    work();
                }
                catch (Exception ex)
                {
                    Dispatcher.UIThread.Post(() =>
                        _ = Locator.Current.GetService<IDialogService>()?.ShowErrorAsync(Titles.Title_Error, string.Empty, ex.Message));
                }
            });
    }
}
