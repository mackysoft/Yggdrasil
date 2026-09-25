using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Construction;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Core.Tests
{
    public sealed class DynamicTaskContractConsumerTests
    {
        [Fact]
        public void Contracts_are_read_only_and_dynamic_builder_uses_the_selected_role_and_declared_argument_type ()
        {
            DynamicTask.Instances = 0;
            IReadOnlyList<BehaviorTaskContract<DynamicContext>> contracts = BehaviorTaskContracts<DynamicContext>.GetContracts(typeof(DynamicTask));

            Assert.Equal(0, DynamicTask.Instances);
            IList<BehaviorTaskContract<DynamicContext>>? mutableView = contracts as IList<BehaviorTaskContract<DynamicContext>>;
            if (mutableView != null)
            {
                Assert.Throws<NotSupportedException>(mutableView.Clear);
            }
            Assert.Equal(BehaviorTaskKind.Action, Require(BehaviorTaskContracts<DynamicContext>.Select(typeof(DynamicTask), BehaviorTaskKind.Action, typeof(ISettings))).Kind);
            Assert.Equal(typeof(ISettings), Require(BehaviorTaskContracts<DynamicContext>.Select(typeof(DynamicTask), BehaviorTaskKind.Action, typeof(ISettings))).ArgumentsType);
            Assert.Equal(BehaviorTaskKind.Condition, Require(BehaviorTaskContracts<DynamicContext>.Select(typeof(DynamicTask), BehaviorTaskKind.Condition, typeof(ISettings))).Kind);
            Assert.False(BehaviorTaskContracts<DynamicContext>.Select(typeof(DynamicTask), BehaviorTaskKind.Action, typeof(ConcreteSettings)).IsSuccess);
            Assert.Empty(BehaviorTaskContracts<DynamicContext>.GetContracts(typeof(object)));
            Assert.Equal(0, DynamicTask.Instances);

            ConcreteSettings setting = new ConcreteSettings("interface");
            BehaviorTreeDefinition<DynamicContext> definition = BehaviorTree.Define<DynamicContext>(builder =>
                builder.Sequence(children =>
                {
                    children.Action(typeof(DynamicTask));
                    children.Action(typeof(DynamicTask), typeof(ISettings), setting);
                    children.Action(typeof(DynamicTask), typeof(int?), null);
                    children.Condition(typeof(DynamicTask), typeof(ISettings), new ConcreteSettings("condition"));
                }));
            CompiledTree<DynamicContext> tree = definition.Compile();
            BehaviorTreeRunner<DynamicContext> runner = tree.CreateRunner();
            DynamicContext context = new DynamicContext();

            Assert.Equal(BehaviorStatus.Success, runner.Tick(context));
            Assert.Equal(new[] { "none", "interface", "nullable:null", "condition" }, context.Events);
            Assert.Equal(1, DynamicTask.Instances);
            runner.Shutdown(context);
        }

        [Fact]
        public void Describe_rejects_an_unknown_task_role_for_a_delegate ()
        {
            BehaviorAction<DynamicContext> action = RecordNoArguments;

            BehaviorResult<BehaviorTaskContract<DynamicContext>> result = BehaviorTaskContracts<DynamicContext>.Describe(
                BehaviorTaskSource.FromDelegate(action),
                (BehaviorTaskKind)999);

            Assert.False(result.IsSuccess);
        }

        [Fact]
        public void Fixed_arguments_accept_reference_and_nullable_settings_while_value_boxes_are_not_shared ()
        {
            ConcreteSettings settings = new ConcreteSettings("ordinary");
            BehaviorFixedArguments reference = Require(BehaviorFixedArguments.Create(typeof(ISettings), settings));
            BehaviorFixedArguments nullable = Require(BehaviorFixedArguments.Create(typeof(int?), null));
            BehaviorFixedArguments value = BehaviorFixedArguments.Create(42);

            Assert.Same(settings, reference.GetValue());
            Assert.Null(nullable.GetValue());
            Assert.NotSame(value.GetValue(), value.GetValue());
        }

        private static T Require<T> (BehaviorResult<T> result)
        {
            Assert.True(result.IsSuccess);
            return result.Value!;
        }

        private static BehaviorStatus RecordNoArguments (in BehaviorTaskContext<DynamicContext> taskContext)
        {
            return BehaviorStatus.Success;
        }

        public sealed class DynamicContext
        {
            public DynamicContext ()
            {
                Events = new List<string>();
            }

            public List<string> Events { get; private set; }
        }

        public interface ISettings
        {
            string Name { get; }
        }

        public sealed class ConcreteSettings : ISettings
        {
            public ConcreteSettings (string name)
            {
                Name = name;
            }

            public string Name { get; private set; }
        }

        public sealed class DynamicTask : IBehaviorAction<DynamicContext>, IBehaviorAction<DynamicContext, ISettings>, IBehaviorAction<DynamicContext, int?>, IBehaviorCondition<DynamicContext, ISettings>
        {
            public DynamicTask ()
            {
                Instances++;
            }

            public static int Instances { get; set; }

            public BehaviorStatus Tick (in BehaviorTaskContext<DynamicContext> taskContext)
            {
                taskContext.Context.Events.Add("none");
                return BehaviorStatus.Success;
            }

            public BehaviorStatus Tick (in BehaviorTaskContext<DynamicContext> taskContext, in ISettings settings)
            {
                taskContext.Context.Events.Add(settings.Name);
                return BehaviorStatus.Success;
            }

            public BehaviorStatus Tick (in BehaviorTaskContext<DynamicContext> taskContext, in int? value)
            {
                taskContext.Context.Events.Add(value.HasValue ? "nullable:value" : "nullable:null");
                return BehaviorStatus.Success;
            }

            public bool Evaluate (in BehaviorTaskContext<DynamicContext> taskContext, in ISettings settings)
            {
                taskContext.Context.Events.Add(settings.Name);
                return true;
            }
        }
    }
}
