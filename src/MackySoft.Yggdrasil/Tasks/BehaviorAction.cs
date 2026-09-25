using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public delegate BehaviorStatus BehaviorAction<TContext> (in BehaviorTaskContext<TContext> taskContext);

}
