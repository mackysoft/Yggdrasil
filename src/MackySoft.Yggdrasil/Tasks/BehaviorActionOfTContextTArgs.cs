using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public delegate BehaviorStatus BehaviorAction<TContext, TArgs> (in BehaviorTaskContext<TContext> taskContext, in TArgs args);
}
