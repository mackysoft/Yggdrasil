using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public interface IBehaviorAction<TContext>
    {
        BehaviorStatus Tick (in BehaviorTaskContext<TContext> taskContext);
    }

}
