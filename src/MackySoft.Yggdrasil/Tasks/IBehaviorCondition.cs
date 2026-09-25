using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public interface IBehaviorCondition<TContext>
    {
        bool Evaluate (in BehaviorTaskContext<TContext> taskContext);
    }

}
