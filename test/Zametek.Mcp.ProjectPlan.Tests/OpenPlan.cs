using Microsoft.Extensions.DependencyInjection;
using Zametek.Common.ProjectPlan;
using Zametek.Contract.ProjectPlan;
using Zametek.Engine.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan.Tests
{
    // A plan open in the view models, as the desktop application holds it, with the agents' manager over them. The engine's
    // container builds the view models with no UI, one scope for the plan, and nothing starts their reactive pipelines: the
    // manager calls what the panels call, and a test sees what it did.
    internal sealed class OpenPlan
        : IAsyncDisposable
    {
        // Alpha (on show, tracked) and Beta, with one activity each.
        public const string TwoScenarios = @"two-scenarios.zpp";

        // One scenario with 46 activities, 15 resources, one work stream and two holidays.
        public const string Sample = @"sample.zpp";

        private readonly ServiceProvider m_Services;
        private readonly AsyncServiceScope m_Scope;

        private OpenPlan(ServiceProvider services, AsyncServiceScope scope)
        {
            m_Services = services;
            m_Scope = scope;
            IServiceProvider provider = scope.ServiceProvider;
            Core = provider.GetRequiredService<ICoreViewModel>();
            Project = provider.GetRequiredService<IProjectScenarioManagerViewModel>();
            Settings = provider.GetRequiredService<ISettingService>();
            Manager = new PlanAgentManager(Core, Project, Settings, provider.GetRequiredService<ISimulationChartManagerViewModel>());
        }

        public ICoreViewModel Core { get; }

        public IProjectScenarioManagerViewModel Project { get; }

        public ISettingService Settings { get; }

        public PlanAgentManager Manager { get; }

        public static async Task<OpenPlan> OpenAsync(string asset = TwoScenarios)
        {
            ProjectPlanEngine.Initialize();

            ServiceProvider services = new ServiceCollection()
                .AddProjectPlanEngine()
                .AddScoped<IDialogService, QuietDialogService>()
                .BuildServiceProvider();

            AsyncServiceScope scope = services.CreateAsyncScope();
            var plan = new OpenPlan(services, scope);

            IProjectFileOpen projectFileOpen = scope.ServiceProvider.GetRequiredService<IProjectFileOpen>();
            await using FileStream stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, @"Assets", asset));
            ProjectModel projectModel = await projectFileOpen.OpenProjectFileAsync(stream);
            plan.Project.ProcessProject(projectModel);

            // The engine compiles only when it is told to; the desktop compiles after each change, as here.
            plan.Core.AutoCompile = true;
            return plan;
        }

        public async ValueTask DisposeAsync()
        {
            Manager.Dispose();
            await m_Scope.DisposeAsync();
            await m_Services.DisposeAsync();
        }

        // A plan in a test shows no dialog: a message that the view models would show is of no use here.
        private sealed class QuietDialogService
            : IDialogService
        {
            public object Parent { set { } }

            public Task ShowNotificationAsync(string title, string header, string message) => Task.CompletedTask;

            public Task ShowErrorAsync(string title, string header, string message) => Task.CompletedTask;

            public Task ShowWarningAsync(string title, string header, string message) => Task.CompletedTask;

            public Task ShowInfoAsync(string title, string header, string message, bool showMainPageLink = false) => Task.CompletedTask;

            public Task ShowInfoAsync(string title, string header, string message, double height, double width, bool showMainPageLink = false) => Task.CompletedTask;

            public Task<bool> ShowContextAsync(string title, string header, string message, object context) => Task.FromResult(false);

            public Task<bool> ShowContextAsync(string title, string header, string message, object context, double height, double width) => Task.FromResult(false);

            public Task<bool> ShowConfirmationAsync(string title, string header, string message) => Task.FromResult(false);

            public Task<int> ShowChoiceAsync(string title, string header, string message, IReadOnlyList<string> choices) => Task.FromResult(-1);

            public Task<string?> ShowOpenFileDialogAsync(string initialDirectory, IList<IFileFilter> fileFilters) => Task.FromResult<string?>(null);

            public Task<string?> ShowSaveFileDialogAsync(string initialFilename, string initialDirectory, IList<IFileFilter> fileFilters) => Task.FromResult<string?>(null);
        }
    }
}
