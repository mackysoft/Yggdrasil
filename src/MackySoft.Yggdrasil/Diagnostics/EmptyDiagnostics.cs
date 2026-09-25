using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MackySoft.Yggdrasil.Diagnostics
{
    internal static class EmptyDiagnostics
    {
        internal static readonly IReadOnlyList<BehaviorDiagnostic> Instance = new ReadOnlyCollection<BehaviorDiagnostic>(new List<BehaviorDiagnostic>());
    }

}
