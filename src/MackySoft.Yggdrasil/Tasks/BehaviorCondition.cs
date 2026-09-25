using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Tasks
{
    public delegate bool BehaviorCondition<TContext> (in BehaviorTaskContext<TContext> taskContext);

}
