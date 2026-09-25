using System;

namespace MackySoft.Yggdrasil.Tasks
{
    /// <summary>Supplies context-independent task implementations when compiling a shared tree.</summary>
    public interface IBehaviorTaskResolver
    {
        /// <summary>Returns an implementation of the requested task type for use by a shared tree.</summary>
        /// <remarks>The host may supply an existing instance and retains ownership of its lifetime.</remarks>
        object ResolveTask (Type taskType);
    }
}
