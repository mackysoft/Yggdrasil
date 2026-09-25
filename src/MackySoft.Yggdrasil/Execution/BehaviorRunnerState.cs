namespace MackySoft.Yggdrasil.Execution
{
    /// <summary>Describes the lifecycle state of a behavior tree runner.</summary>
    public enum BehaviorRunnerState
    {
        Ready,
        Running,
        Faulted,
        Disposed,
    }

}
