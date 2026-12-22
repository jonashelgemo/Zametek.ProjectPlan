using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;
using Zametek.Contract.ProjectPlan;

namespace Zametek.ViewModel.ProjectPlan.Tests
{
    /// <summary>
    /// The open project loads again when another program changes its file, but not when the application wrote it.
    /// </summary>
    public sealed class FileReloaderTests
        : IDisposable
    {
        private readonly string m_Directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"zpp-reload-{Guid.NewGuid():N}")).FullName;
        private readonly RecordingMain m_Main;
        private readonly IMainViewModel m_MainProxy;
        private readonly ISettingService m_Settings;
        private readonly FileReloader m_Reloader;
        private readonly string m_File;

        public FileReloaderTests()
        {
            m_MainProxy = DispatchProxy.Create<IMainViewModel, RecordingMain>();
            m_Main = (RecordingMain)(object)m_MainProxy;
            (_, m_Settings) = CoreViewModelFixture.CreateWithSettingService();
            m_File = Path.Combine(m_Directory, $@"plan.{Resource.ProjectPlan.Filters.Filter_ProjectFileExtension}");
            File.WriteAllText(m_File, @"{ ""Version"": ""v0.6.3"" }");
            m_Settings.SetProjectFilePath(m_File, bindTitleToFilename: true);
            m_Reloader = new FileReloader(m_MainProxy, m_Settings, CoreViewModelFixture.CreateUIDispatcher(), TimeProvider.System, NullLogger<FileReloader>.Instance);
            m_Reloader.Track();
        }

        [Fact]
        public async Task ReloadIfChangedAsync_Given_AnotherProgramChangedTheFile_Then_TheProjectOpensAgain()
        {
            File.WriteAllText(m_File, @"{ ""Version"": ""v0.6.3"", ""Root"": ""changed"" }");

            await m_Reloader.ReloadIfChangedAsync();

            m_Main.Opened.ShouldBe([m_File]);
        }

        [Fact]
        public async Task ReloadIfChangedAsync_Given_TheSameContent_Then_NothingOpens()
        {
            // A save of the application writes the file, and Track takes its content as known.
            File.WriteAllText(m_File, @"{ ""Version"": ""v0.6.3"", ""Root"": ""saved"" }");
            m_Reloader.Track();

            await m_Reloader.ReloadIfChangedAsync();
            File.SetLastWriteTimeUtc(m_File, DateTime.UtcNow);
            await m_Reloader.ReloadIfChangedAsync();

            m_Main.Opened.ShouldBeEmpty();
        }

        [Fact]
        public async Task ReloadIfChangedAsync_Given_OneChange_Then_ItOpensOnce()
        {
            File.WriteAllText(m_File, @"{ ""Version"": ""v0.6.3"", ""Root"": ""changed"" }");

            await m_Reloader.ReloadIfChangedAsync();
            await m_Reloader.ReloadIfChangedAsync();

            m_Main.Opened.Count.ShouldBe(1, @"the user who answered no to the open is not asked again for the same content");
        }

        [Fact]
        public async Task ReloadIfChangedAsync_Given_AnOpenThatRuns_Then_ItWaits()
        {
            File.WriteAllText(m_File, @"{ ""Version"": ""v0.6.3"", ""Root"": ""changed"" }");
            m_Main.IsOpening = true;

            await m_Reloader.ReloadIfChangedAsync();

            m_Main.Opened.ShouldBeEmpty();
        }

        public void Dispose()
        {
            m_Reloader.Dispose();
            Directory.Delete(m_Directory, recursive: true);
        }

        // The main view model as far as the reloader sees it: the flags of its work, and the opens that it gets.
        public class RecordingMain
            : DispatchProxy
        {
            public List<string> Opened { get; } = [];

            public bool IsOpening { get; set; }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                switch (targetMethod!.Name)
                {
                    case @"OpenProjectFileAsync" when args is [string filename]:
                        Opened.Add(filename);
                        return Task.CompletedTask;
                    case @"get_IsOpening":
                        return IsOpening;
                }
                Type returnType = targetMethod.ReturnType;
                return returnType != typeof(void) && returnType.IsValueType ? Activator.CreateInstance(returnType) : null;
            }
        }
    }
}
