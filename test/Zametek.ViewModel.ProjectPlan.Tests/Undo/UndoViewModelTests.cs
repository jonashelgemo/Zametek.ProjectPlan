using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using Xunit;
using Zametek.Contract.ProjectPlan;

namespace Zametek.ViewModel.ProjectPlan.Tests
{
    /// <summary>
    /// The history takes a step when the edits come to rest, and an undo loads the scenario as it was before the step. The
    /// tests call Settle where the timer of the history would.
    /// </summary>
    public class UndoViewModelTests
    {
        private const int c_ActivityCount = 3;
        private const int c_ActivityId = 2;

        [Fact]
        public void Step_Given_AnEdit_Then_AnUndoTakesItBackAndARedoGivesItAgain()
        {
            (CoreViewModel core, UndoViewModel undo) = Create();
            using (core)
            using (undo)
            {
                int before = Duration(core);

                SetDuration(core, before + 5);
                undo.Settle();
                undo.CanUndo.ShouldBeTrue();

                undo.Step(isUndo: true);

                Duration(core).ShouldBe(before);
                undo.CanUndo.ShouldBeFalse();
                undo.CanRedo.ShouldBeTrue();
                core.IsProjectScenarioUpdated.ShouldBeTrue();

                undo.Step(isUndo: false);

                Duration(core).ShouldBe(before + 5);
                undo.CanRedo.ShouldBeFalse();
            }
        }

        [Fact]
        public void Step_Given_EditsThatHaveNotComeToRest_Then_AnUndoTakesThemBack()
        {
            (CoreViewModel core, UndoViewModel undo) = Create();
            using (core)
            using (undo)
            {
                int before = Duration(core);
                SetDuration(core, before + 1);
                undo.Settle();
                SetDuration(core, before + 2);

                undo.Step(isUndo: true);

                Duration(core).ShouldBe(before + 1);
            }
        }

        [Fact]
        public void Settle_Given_AnEditAfterAnUndo_Then_TheRedoIsGone()
        {
            (CoreViewModel core, UndoViewModel undo) = Create();
            using (core)
            using (undo)
            {
                int before = Duration(core);
                SetDuration(core, before + 1);
                undo.Settle();
                undo.Step(isUndo: true);

                SetDuration(core, before + 7);
                undo.Settle();

                undo.CanRedo.ShouldBeFalse();
                undo.CanUndo.ShouldBeTrue();
            }
        }

        [Fact]
        public void Settle_Given_AnotherScenario_Then_TheHistoryStartsAgain()
        {
            (CoreViewModel core, UndoViewModel undo) = Create();
            using (core)
            using (undo)
            {
                SetDuration(core, Duration(core) + 1);
                undo.Settle();

                core.ProcessProjectScenario(CoreViewModelFixture.CreateProjectScenario(c_ActivityCount), Guid.NewGuid(), @"Other");
                undo.Settle();

                undo.CanUndo.ShouldBeFalse();
                undo.CanRedo.ShouldBeFalse();
            }
        }

        private static (CoreViewModel Core, UndoViewModel Undo) Create()
        {
            (CoreViewModel core, ISettingService settingService) = CoreViewModelFixture.CreateWithSettingService();
            core.ProcessProjectScenario(CoreViewModelFixture.CreateProjectScenario(c_ActivityCount), Guid.NewGuid(), @"Test");
            var undo = new UndoViewModel(
                core,
                settingService,
                CoreViewModelFixture.CreateDialogService(),
                new StillTimeProvider(),
                NullLogger<UndoViewModel>.Instance);
            undo.Settle();
            return (core, undo);
        }

        private static IManagedActivityViewModel Activity(CoreViewModel core) =>
            core.RawActivities.Single(x => x.Id == c_ActivityId);

        private static int Duration(CoreViewModel core) => Activity(core).MostLikelyDuration;

        // As a cell of the grid makes the edit.
        private static void SetDuration(CoreViewModel core, int duration)
        {
            IManagedActivityViewModel activity = Activity(core);
            var editable = (IEditableObject)activity;
            editable.BeginEdit();
            activity.MostLikelyDuration = duration;
            editable.EndEdit();
        }

        // Its timers never fire: the tests settle the history themselves.
        private sealed class StillTimeProvider
            : TimeProvider
        {
            public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
                new StillTimer();

            private sealed class StillTimer
                : ITimer
            {
                public bool Change(TimeSpan dueTime, TimeSpan period) => true;

                public void Dispose()
                {
                }

                public System.Threading.Tasks.ValueTask DisposeAsync() => default;
            }
        }
    }
}
