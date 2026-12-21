using Shouldly;
using Xunit;
using Zametek.Common.ProjectPlan;
using Zametek.Contract.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan.Tests
{
    public class PlanAgentChangeTests
    {
        private static readonly Guid s_AlphaId = Guid.Parse(@"8f4d2f43-4c1b-4f16-9df8-40e1a2b3c4d5");
        private static readonly Guid s_BetaId = Guid.Parse(@"17c3e2d9-95a4-4b47-b7ff-51f0a1b2c3d4");

        [Fact]
        public async Task AChangeToAScenarioThatDoesNotAllowAgentsIsRefusedAndChangesNothing()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);

            AgentRuleException refusal = await Should.ThrowAsync<AgentRuleException>(
                plan.Manager.AddActivitiesAsync([new ActivityInput { Name = @"More", Duration = 2 }]));

            refusal.Message.ShouldContain(@"Alpha");
            refusal.Message.ShouldContain(@"branch_scenario");
            plan.Core.RawActivities.Count.ShouldBe(1);
            plan.Core.IsProjectScenarioUpdated.ShouldBeFalse();
        }

        [Fact]
        public async Task ABranchIsACopyOfTheScenarioOnShowThatAgentsMayChange()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);

            ProjectState project = await plan.Manager.BranchScenarioAsync(@"Option A", [@"fast"]);

            project.Scenarios.Count.ShouldBe(3);
            ScenarioNodeState branch = project.Scenarios.Single(x => x.Id == project.LoadedScenarioId);
            branch.Name.ShouldBe(@"Option A");
            branch.IsAgentEditable.ShouldBeTrue();
            branch.Tags.ShouldBe([PlanAgentManager.AgentLabel, @"fast"], ignoreOrder: true);
            project.Scenarios.Single(x => x.Id == s_AlphaId).IsAgentEditable.ShouldBeFalse();
            plan.Core.RawActivities.Select(x => x.Name).ShouldBe([@"Task A"]);

            // A second branch with the same name gets a free name.
            ProjectState again = await plan.Manager.BranchScenarioAsync(@"Option A", null);
            again.Scenarios.Single(x => x.Id == again.LoadedScenarioId).Name.ShouldNotBe(@"Option A");
        }

        [Fact]
        public async Task ActivitiesOfOneCallCanDependOnEachOther()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Build", null);

            ChangeResult result = await plan.Manager.AddActivitiesAsync(
            [
                new ActivityInput { Id = 20, Name = @"Design", Duration = 2, Dependencies = [1] },
                new ActivityInput { Id = 21, Name = @"Code", Duration = 4, OptimisticDuration = 3, PessimisticDuration = 8, Dependencies = [20] },
                new ActivityInput { Name = @"Docs", Duration = 1, Dependencies = [20] },
            ]);

            result.Ids.ShouldBe([20, 21, 22]);
            result.PreviousFinishDays.ShouldBe(5);
            result.Scenario.HasCompilationErrors.ShouldBeFalse();
            result.Scenario.ActivityCount.ShouldBe(4);

            ActivityPage page = await plan.Manager.ListActivitiesAsync(new ActivityQuery { Ids = [21] });
            ActivityState code = page.Activities.Single();
            code.Dependencies.ShouldBe([20]);
            code.MostLikelyDuration.ShouldBe(4);
            code.OptimisticDuration.ShouldBe(3);
            code.PessimisticDuration.ShouldBe(8);
            result.Scenario.FinishDays.ShouldBe(5 + 2 + code.Duration);
        }

        [Fact]
        public async Task AnAddWithAnUnknownDependencyChangesNothing()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Build", null);

            AgentRuleException refusal = await Should.ThrowAsync<AgentRuleException>(
                plan.Manager.AddActivitiesAsync(
                [
                    new ActivityInput { Id = 20, Name = @"Design", Duration = 2 },
                    new ActivityInput { Id = 21, Name = @"Code", Duration = 4, Dependencies = [99] },
                ]));

            refusal.Message.ShouldContain(@"99");
            plan.Core.RawActivities.Count.ShouldBe(1);
        }

        [Fact]
        public async Task AnUpdateChangesOnlyWhatItNames()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Build", null);
            await plan.Manager.AddActivitiesAsync([new ActivityInput { Id = 2, Name = @"Test", Duration = 3 }]);

            ChangeResult result = await plan.Manager.UpdateActivitiesAsync(
            [
                new ActivityInput { Id = 2, Dependencies = [1] },
                new ActivityInput { Id = 1, Duration = 7 },
            ]);

            result.Scenario.FinishDays.ShouldBe(10);
            ActivityPage page = await plan.Manager.ListActivitiesAsync(new ActivityQuery());
            page.Activities.Single(x => x.Id == 1).Name.ShouldBe(@"Task A");
            page.Activities.Single(x => x.Id == 2).Name.ShouldBe(@"Test");
            page.Activities.Single(x => x.Id == 2).Dependencies.ShouldBe([1]);

            await Should.ThrowAsync<AgentRuleException>(
                plan.Manager.UpdateActivitiesAsync([new ActivityInput { Id = 1, OptimisticDuration = 9 }]));
        }

        [Fact]
        public async Task RemovedActivitiesLeaveTheDependenciesOfTheOthers()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Build", null);
            await plan.Manager.AddActivitiesAsync([new ActivityInput { Id = 2, Name = @"Test", Duration = 3, Dependencies = [1] }]);

            ChangeResult result = await plan.Manager.RemoveActivitiesAsync([1]);

            result.Scenario.ActivityCount.ShouldBe(1);
            result.Scenario.FinishDays.ShouldBe(3);
        }

        [Fact]
        public async Task ResourcesAreAddedAndChangedAndRemoved()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Team", null);

            ChangeResult added = await plan.Manager.SaveResourcesAsync(
            [
                new ResourceInput { Name = @"Ada", UnitCost = 100 },
                new ResourceInput { Name = @"Linus" },
            ]);
            added.Ids.Count.ShouldBe(2);

            await plan.Manager.SaveResourcesAsync([new ResourceInput { Id = added.Ids[1], UnitCost = 80, IsExplicitTarget = true }]);
            await plan.Manager.UpdateActivitiesAsync([new ActivityInput { Id = 1, TargetResources = [added.Ids[0]] }]);

            ResourceSettingsModel resources = await plan.Manager.GetResourcesAsync();
            resources.Resources.Single(x => x.Id == added.Ids[0]).UnitCost.ShouldBe(100);
            ResourceModel linus = resources.Resources.Single(x => x.Id == added.Ids[1]);
            linus.Name.ShouldBe(@"Linus");
            linus.UnitCost.ShouldBe(80);
            linus.IsExplicitTarget.ShouldBeTrue();
            (await plan.Manager.ListActivitiesAsync(new ActivityQuery())).Activities.Single().TargetResources.ShouldBe([added.Ids[0]]);

            await plan.Manager.RemoveResourcesAsync([added.Ids[0]]);
            (await plan.Manager.GetResourcesAsync()).Resources.Select(x => x.Id).ShouldBe([added.Ids[1]]);
            (await plan.Manager.ListActivitiesAsync(new ActivityQuery())).Activities.Single().TargetResources.ShouldBeEmpty();
        }

        [Fact]
        public async Task AWorkStreamThatIsNoLongerAPhaseLeavesThePhasesOfTheResources()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Phases", null);
            ChangeResult streams = await plan.Manager.SaveWorkStreamsAsync([new WorkStreamInput { Name = @"Construction", IsPhase = true }]);
            int phaseId = streams.Ids.Single();
            ChangeResult resources = await plan.Manager.SaveResourcesAsync([new ResourceInput { Name = @"Architect", InterActivityPhases = [phaseId] }]);

            await plan.Manager.SaveWorkStreamsAsync([new WorkStreamInput { Id = phaseId, IsPhase = false }]);

            (await plan.Manager.GetResourcesAsync()).Resources.Single(x => x.Id == resources.Ids.Single()).InterActivityPhases.ShouldBeEmpty();
            await Should.ThrowAsync<AgentRuleException>(
                plan.Manager.SaveResourcesAsync([new ResourceInput { Id = resources.Ids.Single(), InterActivityPhases = [phaseId] }]));
        }

        [Fact]
        public async Task AHolidayMovesTheFinishAndABadRuleIsRefused()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Holidays", null);
            ScenarioState before = (await plan.Manager.SetCalendarAsync(NonWorkingDayMode.CustomCalendar)).Scenario;
            before.Calendar.ShouldBe(NonWorkingDayMode.CustomCalendar);
            DateOnly start = DateOnly.FromDateTime(before.ProjectStart.Date).AddDays(1);

            ChangeResult result = await plan.Manager.SaveHolidaysAsync(
                [new HolidayInput { Name = @"Closure", StartDate = start, RecurrencePattern = @"FREQ=DAILY;COUNT=10" }]);

            result.Scenario.HolidayCount.ShouldBe(1);
            result.Scenario.FinishDate.ShouldNotBe(before.FinishDate);

            await Should.ThrowAsync<AgentRuleException>(
                plan.Manager.SaveHolidaysAsync([new HolidayInput { Name = @"Often", StartDate = start, RecurrencePattern = @"FREQ=HOURLY" }]));
            (await plan.Manager.GetHolidaysAsync()).Holidays.Count.ShouldBe(1);
        }

        [Fact]
        public async Task ANewProjectNeedsAProjectWithNoUnsavedChanges()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Unsaved", null);

            await Should.ThrowAsync<AgentRuleException>(plan.Manager.NewProjectAsync(null, null));
            (await plan.Manager.GetProjectAsync()).Scenarios.Count.ShouldBe(3);
        }

        [Fact]
        public async Task ANewProjectIsEmptyAndAgentsMayChangeIt()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);

            ProjectState project = await plan.Manager.NewProjectAsync(@"Architecture", new DateOnly(2027, 1, 4));

            ScenarioNodeState scenario = project.Scenarios.Single();
            scenario.Name.ShouldBe(@"Architecture");
            scenario.IsAgentEditable.ShouldBeTrue();
            scenario.IsLoaded.ShouldBeTrue();
            plan.Core.RawActivities.ShouldBeEmpty();
            plan.Core.RequestedProjectStart.Date.ShouldBe(new DateTime(2027, 1, 4));

            ChangeResult result = await plan.Manager.AddActivitiesAsync([new ActivityInput { Id = 1, Name = @"Requirements", Duration = 5 }]);
            result.Scenario.FinishDays.ShouldBe(5);
        }

        [Fact]
        public async Task OnlyAScenarioThatAllowsAgentsIsRenamed()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);

            await Should.ThrowAsync<AgentRuleException>(plan.Manager.RenameScenarioAsync(s_BetaId, @"Gamma"));

            plan.Project.GetNode(s_BetaId)!.IsAgentEditable = true;
            ProjectState project = await plan.Manager.RenameScenarioAsync(s_BetaId, @"Gamma");
            project.Scenarios.Single(x => x.Id == s_BetaId).Name.ShouldBe(@"Gamma");

            await Should.ThrowAsync<InvalidOperationException>(plan.Manager.RenameScenarioAsync(s_BetaId, @"Alpha"));
        }

        [Fact]
        public async Task WithoutAutomaticCompilationAChangeLeavesTheOutputsStaleUntilCompile()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            await plan.Manager.BranchScenarioAsync(@"Manual", null);
            plan.Core.AutoCompile = false;

            ChangeResult changed = await plan.Manager.UpdateActivitiesAsync([new ActivityInput { Id = 1, Duration = 9 }]);
            changed.Scenario.HasStaleOutputs.ShouldBeTrue();
            changed.Scenario.FinishDays.ShouldBe(5);

            ChangeResult compiled = await plan.Manager.CompileAsync();
            compiled.Scenario.HasStaleOutputs.ShouldBeFalse();
            compiled.Scenario.FinishDays.ShouldBe(9);
        }

        [Fact]
        public async Task LoadShowsAnotherScenario()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);

            ScenarioState scenario = await plan.Manager.LoadScenarioAsync(s_BetaId);

            scenario.Id.ShouldBe(s_BetaId);
            (await plan.Manager.GetProjectAsync()).LoadedScenarioId.ShouldBe(s_BetaId);
            await Should.ThrowAsync<InvalidOperationException>(plan.Manager.LoadScenarioAsync(Guid.NewGuid()));
        }
    }
}
