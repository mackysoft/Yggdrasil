using MackySoft.Yggdrasil.Identifiers;
namespace MackySoft.Yggdrasil.Execution
{
    /// <summary>Supplies the current host context and node identity to one task invocation.</summary>
    /// <typeparam name="TContext">The host context type.</typeparam>
    public readonly struct BehaviorTaskContext<TContext>
    {
        internal BehaviorTaskContext (TContext context, NodeId nodeId)
        {
            Context = context;
            NodeId = nodeId;
        }

        /// <summary>Gets the host-provided context for this task invocation.</summary>
        public TContext Context { get; }

        /// <summary>Gets the node currently receiving the invocation.</summary>
        public NodeId NodeId { get; }
    }

}
