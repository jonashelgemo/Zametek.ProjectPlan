using Autofac;
using Shouldly;
using Xunit;
using Zametek.Shell.ProjectPlan;
using Zametek.ViewModel.ProjectPlan;

namespace Zametek.View.ProjectPlan.Tests
{
    /// <summary>
    /// When another program, such as an agent, changes the file of the open project, the window shows the change.
    /// </summary>
    [Collection(ApplicationCollection.Name)]
    public class FileReloadTests
    {
        private readonly ApplicationFixture m_Fixture;

        public FileReloadTests(ApplicationFixture fixture)
        {
            m_Fixture = fixture;
        }

        [Fact]
        public Task FileReloader_Given_AnotherProgramRenamesAnActivityInTheFile_Then_TheWindowShowsTheNewName() =>
            m_Fixture.RunAsync(async app =>
            {
                string directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"zpp-reload-{Guid.NewGuid():N}")).FullName;
                string file = Path.Combine(directory, @"plan.zpp");
                File.Copy(Path.Combine(AppContext.BaseDirectory, @"TestFiles", @"sample_v0_6_1.zpp"), file);
                FileReloader reloader = CompositionRoot.Container.Resolve<FileReloader>();
                try
                {
                    await app.Main.OpenProjectFileAsync(file);
                    await app.UntilAsync(() => app.Core.RawActivities.Any(x => x.Name == @"Analysis Engine"), @"the copy open");
                    reloader.Start();
                    reloader.Track();

                    File.WriteAllText(file, File.ReadAllText(file).Replace(@"""Analysis Engine""", @"""Analysis Engine 2"""));

                    await app.UntilAsync(() => app.Core.RawActivities.Any(x => x.Name == @"Analysis Engine 2"), @"the file loaded again");
                    app.Main.ProjectHasChanges.ShouldBeFalse(@"the window shows the file as it is");
                }
                finally
                {
                    reloader.Dispose();
                    Directory.Delete(directory, recursive: true);
                }
            });
    }
}
