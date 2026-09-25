using System;
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Construction;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Core.Tests
{
    public sealed class DefinitionUpdateConsumerContractTests
    {
        [Fact]
        public void Updates_reject_a_changed_task_contract_under_an_existing_node_identity_without_further_task_resolution ()
        {
            BehaviorTreeDefinition<object> current = BehaviorTree.Define<object>(builder => builder.Action<SuccessAction>());
            BehaviorTaskContract<object> otherContract = Require(BehaviorTaskContracts<object>.Describe(
                BehaviorTaskSource.FromType(typeof(FailureAction)), BehaviorTaskKind.Action, null));
            NodeDefinition<object> changedNode = Require(NodeDefinition<object>.Create(current.Root.Id,
                NodeKind.Action, otherContract, null, current.RevisionId, Array.Empty<NodeDefinition<object>>()));
            BehaviorTreeDefinition<object> candidate = Require(BehaviorTreeDefinition<object>.Create(
                current.TreeId, current.RevisionId, null, changedNode));
            int resolutions = 0;
            IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(type =>
            {
                resolutions++;
                return Activator.CreateInstance(type)!;
            });
            using BehaviorTreeRunner<object> runner = current.Compile(resolver).CreateRunner();
            var compiledCandidate = candidate.Compile(resolver);
            resolutions = 0;

            Assert.Throws<ArgumentException>(() => runner.RequestUpdate(compiledCandidate));
            Assert.Equal(0, resolutions);
            Assert.Null(runner.PendingTree);
            Assert.Equal(BehaviorStatus.Success, runner.Tick(new object()));

        }

        private static T Require<T> (BehaviorResult<T> result)
        {
            Assert.True(result.IsSuccess, string.Join(" | ", result.Diagnostics));
            return result.Value;
        }

        private sealed class SuccessAction : IBehaviorAction<object>
        {
            public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Success;
        }

        private sealed class FailureAction : IBehaviorAction<object>
        {
            public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Failure;
        }
    }
}
