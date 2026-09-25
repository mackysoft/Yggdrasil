using System;
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Runtime.Updates;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerUpdate<TContext>
    {
        internal static void Request (BehaviorTreeRunner<TContext> runner, CompiledTree<TContext> compiled)
        {
            if (compiled == null)
            {
                throw new ArgumentNullException(nameof(compiled));
            }
            using (runner.EnterOperation())
            {
                runner.EnsureCanExecute();
                BehaviorResult admission = DefinitionUpdateValidation<TContext>.Validate(runner.current.Definition, compiled.Definition);
                if (!admission.IsSuccess)
                {
                    throw new ArgumentException(string.Join(" ", admission.Diagnostics), nameof(compiled));
                }
                runner.PrepareCapacity(compiled);
                runner.pending = compiled;
            }
        }
    }
}
