using System;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Compilation
{
    /// <summary>Prepares a shared execution structure and its context-independent tasks.</summary>
    public static class BehaviorTreeCompilationExtensions
    {
        /// <summary>Indexes the validated structure and task placements once for use by independent runners.</summary>
        public static CompiledTree<TContext> Compile<TContext> (this BehaviorTreeDefinition<TContext> definition)
        {
            return Compile(definition, BehaviorTaskResolvers.Default);
        }

        /// <summary>Resolves task implementations once for the tree. The host owns supplied tasks and services.</summary>
        public static CompiledTree<TContext> Compile<TContext> (this BehaviorTreeDefinition<TContext> definition, IBehaviorTaskResolver taskResolver)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            if (taskResolver == null)
            {
                throw new ArgumentNullException(nameof(taskResolver));
            }
            return new CompiledTree<TContext>(definition, taskResolver);
        }
    }
}
