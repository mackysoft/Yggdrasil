using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Construction;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Runtime.State;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Core.Tests
{
    public sealed class BehaviorTreeConsumerContractTests
    {
        [Fact]
        public void Shared_tasks_use_placement_arguments_and_independent_runner_control_state ()
        {
            int creations = 0;
            IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(type =>
            {
                creations++;
                return Activator.CreateInstance(type)!;
            });
            CompiledTree<Context> tree = Define().Compile(resolver);
            using BehaviorTreeRunner<Context> first = tree.CreateRunner();
            using BehaviorTreeRunner<Context> second = tree.CreateRunner();
            Context a = new Context();
            Context b = new Context { Complete = true };

            Assert.Equal(2, creations);
            Assert.Equal(BehaviorStatus.Running, first.Tick(a));
            Assert.Equal(BehaviorStatus.Success, second.Tick(b));
            Assert.Equal(BehaviorStatus.Running, first.Tick(a));
            Assert.Equal(new[] { 1 }, a.Events);
            Assert.Equal(new[] { 1, 2 }, b.Events);
            a.Complete = true;
            Assert.Equal(BehaviorStatus.Success, first.Tick(a));
            Assert.Equal(new[] { 1, 2 }, a.Events);
            Assert.Same(tree, first.CurrentTree);
            Assert.Same(tree, second.CurrentTree);
            Assert.Equal(2, creations);
        }

        [Fact]
        public void Capturing_and_restoring_control_state_does_not_call_tasks_or_create_them ()
        {
            int creations = 0;
            CompiledTree<Context> tree = Define().Compile(BehaviorTaskResolvers.Create(type =>
            {
                creations++;
                return Activator.CreateInstance(type)!;
            }));
            Context original = new Context();
            using BehaviorTreeRunner<Context> source = tree.CreateRunner();
            Assert.Equal(BehaviorStatus.Running, source.Tick(original));
            BehaviorRunnerControlState snapshot = source.CaptureState();
            using BehaviorTreeRunner<Context> first = Require(tree.RestoreRunner(snapshot));
            using BehaviorTreeRunner<Context> second = Require(tree.RestoreRunner(snapshot));
            Assert.Equal(2, creations);
            Assert.Equal(1, original.Evaluations);
            Assert.Equal(0, original.Aborts);

            Context restoredA = new Context { Complete = true };
            Context restoredB = new Context();
            original.Complete = true;
            Assert.Equal(BehaviorStatus.Success, source.Tick(original));
            source.Shutdown(original);
            Assert.Equal(BehaviorStatus.Success, first.Tick(restoredA));
            Assert.Equal(BehaviorStatus.Running, second.Tick(restoredB));
            restoredB.Complete = true;
            Assert.Equal(BehaviorStatus.Success, second.Tick(restoredB));
            Assert.Equal(new[] { 2 }, restoredA.Events);
            Assert.Equal(new[] { 2 }, restoredB.Events);
            Assert.Equal(2, creations);
        }

        [Fact]
        public void Fault_and_shutdown_only_affect_the_context_and_control_state_of_that_execution ()
        {
            var tree = Define().Compile();
            using var first = tree.CreateRunner();
            using var second = tree.CreateRunner();
            Context a = new Context();
            Context b = new Context();
            Assert.Equal(BehaviorStatus.Running, first.Tick(a));
            Assert.Equal(BehaviorStatus.Running, second.Tick(b));
            a.Throw = true;
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => first.Tick(a));
            Assert.Same(exception, first.Fault!.Primary.Exception);
            Assert.Equal(BehaviorRunnerState.Faulted, first.State);
            Assert.Equal(1, a.Aborts);
            Assert.Equal(0, b.Aborts);
            first.Shutdown(a);
            Assert.Equal(BehaviorStatus.Running, second.Tick(b));
            second.Shutdown(b);
            Assert.Equal(1, b.Aborts);
        }

        [Fact]
        public void Compilation_failure_preserves_the_exception_and_does_not_dispose_host_supplied_tasks ()
        {
            var definition = BehaviorTree.Define<object>(tree => tree.Sequence(sequence =>
            {
                sequence.Action<DisposableAction>();
                sequence.Action<SuccessAction>();
            }));
            DisposableAction task = new DisposableAction();
            InvalidOperationException expected = new InvalidOperationException("resolution failure");
            IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(type =>
                type == typeof(DisposableAction) ? task : ThrowResolverFailure(expected));
            var actual = Assert.Throws<InvalidOperationException>(() => definition.Compile(resolver));
            Assert.Same(expected, actual);
            Assert.Contains(nameof(ThrowResolverFailure), actual.StackTrace);
            Assert.Equal(0, task.Disposals);
        }

        [Fact]
        public void Runner_shutdown_and_dispose_do_not_dispose_a_shared_task ()
        {
            DisposableAction task = new DisposableAction();
            var tree = BehaviorTree.Define<object>(builder => builder.Action<DisposableAction>())
                .Compile(BehaviorTaskResolvers.Create(_ => task));
            using var first = tree.CreateRunner();
            using var second = tree.CreateRunner();
            first.Shutdown(new object());
            Assert.Equal(BehaviorStatus.Success, second.Tick(new object()));
            second.Dispose();
            Assert.Equal(0, task.Disposals);
            task.Dispose();
            Assert.Equal(1, task.Disposals);
        }

        [Fact]
        public void Typed_tasks_and_captured_delegates_need_no_state_declaration_to_capture_and_restore ()
        {
            Action<Context> record = context => context.Events.Add(3);
            var tree = BehaviorTree.Define<Context>(builder => builder.Sequence(sequence =>
            {
                sequence.Action<Record, int>(1);
                sequence.Action((in BehaviorTaskContext<Context> taskContext) =>
                {
                    record(taskContext.Context);
                    return BehaviorStatus.Success;
                });
            })).Compile();
            using var source = tree.CreateRunner();
            Context context = new Context();
            Assert.Equal(BehaviorStatus.Success, source.Tick(context));
            using var restored = Require(tree.RestoreRunner(source.CaptureState()));
            Assert.Equal(BehaviorStatus.Success, restored.Tick(context));
            Assert.Equal(new[] { 1, 3, 1, 3 }, context.Events);
        }

        [Fact]
        public void Define_preserves_callback_failure_and_refuses_a_caught_child_builder_failure ()
        {
            InvalidOperationException expected = new InvalidOperationException("callback failure");
            Assert.Same(expected, Assert.Throws<InvalidOperationException>(() =>
                BehaviorTree.Define<object>(_ => throw expected)));
            Assert.Throws<InvalidOperationException>(() => BehaviorTree.Define<object>(builder =>
            {
                try
                {
                    builder.Sequence(children =>
                    {
                        children.Action<SuccessAction>();
                        throw new InvalidOperationException("child failure");
                    });
                }
                catch (InvalidOperationException) { }
            }));
        }

        private static BehaviorTreeDefinition<Context> Define () => BehaviorTree.Define<Context>(tree => tree.Sequence(sequence =>
        {
            sequence.Action<Record, int>(1);
            sequence.Action<AwaitCompletion>();
            sequence.Action<Record, int>(2);
        }));

        private static object ThrowResolverFailure (Exception exception) => throw exception;
        private static T Require<T> (BehaviorResult<T> result)
        {
            Assert.True(result.IsSuccess, string.Join(" | ", result.Diagnostics));
            return result.Value!;
        }

        private sealed class Context
        {
            public List<int> Events { get; } = new List<int>();
            public bool Complete { get; set; }
            public bool Throw { get; set; }
            public int Evaluations { get; set; }
            public int Aborts { get; set; }
        }

        private sealed class Record : IBehaviorAction<Context, int>
        {
            public Record () { }
            public BehaviorStatus Tick (in BehaviorTaskContext<Context> taskContext, in int value)
            {
                taskContext.Context.Events.Add(value);
                return BehaviorStatus.Success;
            }
        }

        private sealed class AwaitCompletion : IBehaviorAction<Context>, IBehaviorAbortable<Context>
        {
            public AwaitCompletion () { }
            public BehaviorStatus Tick (in BehaviorTaskContext<Context> taskContext)
            {
                taskContext.Context.Evaluations++;
                if (taskContext.Context.Throw)
                {
                    throw new InvalidOperationException("task failure");
                }

                return taskContext.Context.Complete ? BehaviorStatus.Success : BehaviorStatus.Running;
            }
            public void Abort (in BehaviorTaskContext<Context> taskContext, BehaviorAbortReason reason, NodeFault? fault) => taskContext.Context.Aborts++;
        }

        private sealed class DisposableAction : IBehaviorAction<object>, IDisposable
        {
            public int Disposals { get; private set; }
            public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Success;
            public void Dispose () => Disposals++;
        }
        private sealed class SuccessAction : IBehaviorAction<object>
        {
            public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Success;
        }
    }
}
