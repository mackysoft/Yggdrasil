using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MackySoft.Yggdrasil.Diagnostics
{
    internal static class UninitializedDiagnostics
    {
        internal static readonly IReadOnlyList<BehaviorDiagnostic> Instance = new ReadOnlyCollection<BehaviorDiagnostic>(
            new[] { new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidState, "The behavior result is uninitialized.") });
    }
}
