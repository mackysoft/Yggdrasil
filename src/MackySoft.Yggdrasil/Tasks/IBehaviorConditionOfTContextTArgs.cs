using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public interface IBehaviorCondition<TContext, TArgs>
    {
        bool Evaluate (in BehaviorTaskContext<TContext> taskContext, in TArgs args);
    }
}
