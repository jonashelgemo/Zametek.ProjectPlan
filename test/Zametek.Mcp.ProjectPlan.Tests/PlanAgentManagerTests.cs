using Shouldly;
using Xunit;

namespace Zametek.Mcp.ProjectPlan.Tests
{
    public class PlanAgentManagerTests
    {
        private static readonly Guid s_AlphaId = Guid.Parse(@"8f4d2f43-4c1b-4f16-9df8-40e1a2b3c4d5");
        private static readonly Guid s_BetaId = Guid.Parse(@"17c3e2d9-95a4-4b47-b7ff-51f0a1b2c3d4");

        [Fact]
        public async Task GetProject_GivesTheTreeOfTheScenariosAndTheOneOnShow()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);

            ProjectState project = await plan.Manager.GetProjectAsync();

            project.LoadedScenarioId.ShouldBe(s_AlphaId);
            project.Scenarios.Select(x => x.Id).ShouldBe([s_AlphaId, s_BetaId], ignoreOrder: true);

            ScenarioNodeState alpha = project.Scenarios.Single(x => x.Id == s_AlphaId);
            alpha.Name.ShouldBe(@"Alpha");
            alpha.IsLoaded.ShouldBeTrue();
            alpha.IsTracked.ShouldBeTrue();
            alpha.IsFolder.ShouldBeFalse();
            alpha.Path.ShouldEndWith(@"Alpha");

            ScenarioNodeState beta = project.Scenarios.Single(x => x.Id == s_BetaId);
            beta.IsLoaded.ShouldBeFalse();
            beta.IsTracked.ShouldBeFalse();
        }

        [Fact]
        public async Task GetScenario_GivesTheCompiledScheduleOfTheScenarioOnShow()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);

            ScenarioState scenario = await plan.Manager.GetScenarioAsync();

            scenario.Id.ShouldBe(s_AlphaId);
            scenario.Name.ShouldBe(@"Alpha");
            scenario.ActivityCount.ShouldBe(1);
            scenario.HasCompilationErrors.ShouldBeFalse();
            scenario.CompilationErrors.ShouldBeEmpty();
            scenario.FinishDays.ShouldBe(5);
        }

        [Fact]
        public async Task ListActivities_GivesEachActivityInTheOrderOfThePlan()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.Sample);

            ActivityPage page = await plan.Manager.ListActivitiesAsync(new ActivityQuery());

            page.Total.ShouldBe(46);
            page.Offset.ShouldBe(0);
            page.Activities.Count.ShouldBe(46);
            page.Activities.Select(x => x.DisplayOrder).ShouldBeInOrder();
            page.Activities.ShouldAllBe(x => x.EarliestStartTime != null && x.TotalSlack != null);
        }

        [Fact]
        public async Task ListActivities_GivesOnlyTheActivitiesThatMatch()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.Sample);

            ActivityPage byId = await plan.Manager.ListActivitiesAsync(new ActivityQuery { Ids = [3, 1, 2] });
            byId.Total.ShouldBe(3);
            byId.Activities.Select(x => x.Id).ShouldBe([1, 2, 3], ignoreOrder: true);

            ActivityPage critical = await plan.Manager.ListActivitiesAsync(new ActivityQuery { CriticalOnly = true });
            critical.Total.ShouldBeGreaterThan(0);
            critical.Total.ShouldBeLessThan(46);
            critical.Activities.ShouldAllBe(x => x.IsCritical && x.TotalSlack == 0);

            ActivityPage inWorkStream = await plan.Manager.ListActivitiesAsync(new ActivityQuery { WorkStreamId = 1 });
            inWorkStream.Total.ShouldBeGreaterThan(0);
            inWorkStream.Activities.ShouldAllBe(x => x.TargetWorkStreams.Contains(1));
        }

        [Fact]
        public async Task ListActivities_GivesAPageOfWhatMatches()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.Sample);
            ActivityPage all = await plan.Manager.ListActivitiesAsync(new ActivityQuery());

            ActivityPage last = await plan.Manager.ListActivitiesAsync(new ActivityQuery { Offset = 40, Limit = 10 });

            last.Total.ShouldBe(46);
            last.Offset.ShouldBe(40);
            last.Activities.Select(x => x.Id).ShouldBe(all.Activities.Skip(40).Select(x => x.Id));
        }

        [Fact]
        public async Task TheSettingsOfTheScenarioAreThoseOfTheCore()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.Sample);

            (await plan.Manager.GetResourcesAsync()).Resources.Count.ShouldBe(15);
            (await plan.Manager.GetWorkStreamsAsync()).WorkStreams.Count.ShouldBe(1);
            (await plan.Manager.GetHolidaysAsync()).Holidays.Count.ShouldBe(2);

            MetricsState metrics = await plan.Manager.GetMetricsAsync();
            metrics.Project.ShouldBe(plan.Core.Metrics);

            SimulationState simulation = await plan.Manager.GetSimulationAsync();
            simulation.Settings.ShouldBe(plan.Core.SimulationSettings);
        }
    }
}
