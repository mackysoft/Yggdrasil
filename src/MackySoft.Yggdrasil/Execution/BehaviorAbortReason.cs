namespace MackySoft.Yggdrasil.Execution
{
    /// <summary>Describes why a running node is being stopped.</summary>
    public enum BehaviorAbortReason
    {
        BranchChanged,
        RunnerStopped,
        RevisionChanged,
        NodeFault,
    }

}
