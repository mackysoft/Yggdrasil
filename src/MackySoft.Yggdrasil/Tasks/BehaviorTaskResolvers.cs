using System;

namespace MackySoft.Yggdrasil.Tasks
{
    /// <summary>Creates adapters that resolve behavior task implementations.</summary>
    public static class BehaviorTaskResolvers
    {
        public static IBehaviorTaskResolver Create (Func<Type, object> resolveTask)
        {
            if (resolveTask == null)
            {
                throw new ArgumentNullException(nameof(resolveTask));
            }

            return new DelegateBehaviorTaskResolver(resolveTask);
        }

        /// <summary>Gets the resolver that creates tasks using their public parameterless constructors.</summary>
        public static IBehaviorTaskResolver Default { get; } = Create(CreateDefaultTask);

        private static object CreateDefaultTask (Type taskType)
        {
            if (taskType.IsAbstract || !taskType.IsClass || taskType.GetConstructor(Type.EmptyTypes) == null)
            {
                throw new InvalidOperationException("A typed task requires a public parameterless constructor or a task resolver.");
            }

            object? task = Activator.CreateInstance(taskType);
            return task ?? throw new InvalidOperationException("A task constructor returned null.");
        }

        private sealed class DelegateBehaviorTaskResolver : IBehaviorTaskResolver
        {
            private readonly Func<Type, object> resolveTask;

            internal DelegateBehaviorTaskResolver (Func<Type, object> resolveTask)
            {
                this.resolveTask = resolveTask;
            }

            public object ResolveTask (Type taskType) => resolveTask(taskType);
        }
    }
}
