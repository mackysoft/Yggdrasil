using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public interface IBehaviorAction<TContext, TArgs>
    {
        BehaviorStatus Tick (in BehaviorTaskContext<TContext> taskContext, in TArgs args);
    }
}
