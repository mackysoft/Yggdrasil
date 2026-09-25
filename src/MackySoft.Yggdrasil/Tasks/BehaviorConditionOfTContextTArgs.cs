using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public delegate bool BehaviorCondition<TContext, TArgs> (in BehaviorTaskContext<TContext> taskContext, in TArgs args);
}
