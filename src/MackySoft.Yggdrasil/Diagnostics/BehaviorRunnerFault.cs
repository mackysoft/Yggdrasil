using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Contains the primary exception and abort-notification exceptions preserved after a runner fault.</summary>
    public sealed class BehaviorRunnerFault
    {
        internal BehaviorRunnerFault (NodeFault primary, IEnumerable<BehaviorFaultTrace> traces)
        {
            Primary = primary;
            Traces = new ReadOnlyCollection<BehaviorFaultTrace>(new List<BehaviorFaultTrace>(traces));
        }

        public NodeFault Primary { get; }
        public IReadOnlyList<BehaviorFaultTrace> Traces { get; }
    }

}
