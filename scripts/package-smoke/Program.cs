using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Construction;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Editing;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Persistence.MessagePack;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Runtime.State;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;

BehaviorTreeDefinition<AgentContext> definition = BehaviorTree.Define<AgentContext>(builder =>
    builder.Sequence(sequence =>
    {
        sequence.Action<BeginAction>();
        sequence.Action<WorkAction>();
    }));
CompiledTree<AgentContext> tree = definition.Compile();
BehaviorTreeRunner<AgentContext> first = tree.CreateRunner();
BehaviorTreeRunner<AgentContext> second = tree.CreateRunner();
AgentContext firstContext = new();
AgentContext secondContext = new();

Require(first.Tick(firstContext) == BehaviorStatus.Running, "The first agent must start its work.");
Require(second.Tick(secondContext) == BehaviorStatus.Running, "The second agent must start independently.");

MessagePackSerializerOptions options = new(MessagePackFormatterFactory.Combine(
    YggdrasilMessagePackFormatterFactory.Instance, MessagePackFormatterFactory.DefaultAot));
byte[] bytes = MessagePackSerializer.Serialize(first.CaptureState(), options);
BehaviorRunnerControlState state = MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(bytes, options);
var restored = tree.RestoreRunner(state);
Require(restored.IsSuccess, "A serialized execution position must restore against the shared tree.");
using BehaviorTreeRunner<AgentContext> resumed = restored.Value!;
AgentContext resumedContext = new() { Starts = firstContext.Starts, Attempts = firstContext.Attempts };
Require(resumed.Tick(resumedContext) == BehaviorStatus.Success, "The restored sequence must finish its running action.");
Require(resumedContext.Starts == 1 && resumedContext.Attempts == 2, "Restoration must not repeat the completed action.");
Require(first.Tick(firstContext) == BehaviorStatus.Success, "The original agent must finish independently.");
Require(secondContext.Starts == 1 && secondContext.Attempts == 1, "Another runner must not advance the second agent.");
first.Shutdown(firstContext);
second.Shutdown(secondContext);

BehaviorTreeDocument<AgentContext> document = BehaviorTreeDocument<AgentContext>.Open(definition);
BehaviorNodePosition position = new(10, 20);
document.SetPosition(definition.Root.Id, position);
Require(document.GetNode(definition.Root.Id).Position == position, "Editing must expose the changed node position.");
Require(document.TryUndo() && document.TryRedo(), "Editing history must undo and redo a position change.");
var editableDefinition = document.CaptureSnapshot().GetDefinition();
Require(editableDefinition.IsSuccess, "An edited complete document must produce an executable definition.");
MessagePackSerializerOptions definitionOptions = new(MessagePackFormatterFactory.Combine(
    YggdrasilMessagePackFormatterFactory.ForDefinitions(typeof(BeginAction), typeof(WorkAction)), MessagePackFormatterFactory.Default));
byte[] definitionBytes = MessagePackSerializer.Serialize(editableDefinition.Value!, definitionOptions);
BehaviorTreeDefinition<AgentContext> loaded = MessagePackSerializer.Deserialize<BehaviorTreeDefinition<AgentContext>>(definitionBytes, definitionOptions);
BehaviorTreeRunner<AgentContext> loadedRunner = loaded.Compile().CreateRunner();
AgentContext loadedContext = new();
Require(loadedRunner.Tick(loadedContext) == BehaviorStatus.Running, "A separately saved definition must compile and execute.");
loadedRunner.Shutdown(loadedContext);
Console.WriteLine("Package consumer: execution, editing, and MessagePack round trips passed.");

static void Require (bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

public sealed class AgentContext
{
    public int Starts { get; set; }
    public int Attempts { get; set; }
}

public sealed class BeginAction : IBehaviorAction<AgentContext>
{
    public BehaviorStatus Tick (in BehaviorTaskContext<AgentContext> taskContext)
    {
        taskContext.Context.Starts++;
        return BehaviorStatus.Success;
    }
}

public sealed class WorkAction : IBehaviorAction<AgentContext>
{
    public BehaviorStatus Tick (in BehaviorTaskContext<AgentContext> taskContext)
    {
        return ++taskContext.Context.Attempts == 1 ? BehaviorStatus.Running : BehaviorStatus.Success;
    }
}
