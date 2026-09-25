using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using MackySoft.Yggdrasil.Diagnostics;

namespace MackySoft.Yggdrasil.Tasks
{
    /// <summary>Discovers and selects behavior task invocation contracts without creating task instances.</summary>
    public static class BehaviorTaskContracts<TContext>
    {
        private static readonly Dictionary<Type, IReadOnlyList<BehaviorTaskContract<TContext>>> ContractsByType = new Dictionary<Type, IReadOnlyList<BehaviorTaskContract<TContext>>>();
        private static readonly object SyncRoot = new object();

        /// <summary>Gets every selectable action and condition contract implemented by a task class.</summary>
        /// <returns>A read-only list, or an empty list when the type cannot be placed as a task for this context.</returns>
        /// <exception cref="ArgumentNullException">The task type is null.</exception>
        public static IReadOnlyList<BehaviorTaskContract<TContext>> GetContracts (Type taskType)
        {
            if (taskType == null)
            {
                throw new ArgumentNullException(nameof(taskType));
            }
            if (!IsConcreteTaskType(taskType))
            {
                return Array.Empty<BehaviorTaskContract<TContext>>();
            }

            lock (SyncRoot)
            {
                if (!ContractsByType.TryGetValue(taskType, out IReadOnlyList<BehaviorTaskContract<TContext>>? contracts))
                {
                    contracts = CreateContracts(taskType);
                    ContractsByType.Add(taskType, contracts);
                }

                return contracts;
            }
        }

        /// <summary>Selects one task class contract by its role and exact declared argument type.</summary>
        /// <returns>The matching contract, or diagnostics when the type does not implement the selected role and argument declaration.</returns>
        /// <exception cref="ArgumentNullException">The task type is null.</exception>
        public static BehaviorResult<BehaviorTaskContract<TContext>> Select (Type taskType, BehaviorTaskKind kind, Type? argumentsType = null)
        {
            foreach (BehaviorTaskContract<TContext> contract in GetContracts(taskType))
            {
                if (contract.Kind == kind && contract.ArgumentsType == argumentsType)
                {
                    return BehaviorResult<BehaviorTaskContract<TContext>>.Success(contract);
                }
            }

            return Failure<BehaviorTaskContract<TContext>>("The task type does not implement the selected behavior task contract.");
        }

        /// <summary>Validates and describes the contract invoked by a task class or delegate.</summary>
        /// <returns>The invocation contract, or diagnostics when the source, role, or argument declaration do not match.</returns>
        /// <exception cref="ArgumentNullException">The task source is null.</exception>
        public static BehaviorResult<BehaviorTaskContract<TContext>> Describe (BehaviorTaskSource source, BehaviorTaskKind kind, Type? argumentsType = null)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (kind != BehaviorTaskKind.Action && kind != BehaviorTaskKind.Condition)
            {
                return Failure<BehaviorTaskContract<TContext>>("The task kind is invalid.");
            }

            if (argumentsType != null && !BehaviorTaskArgumentTypes.IsValid(argumentsType))
            {
                return Failure<BehaviorTaskContract<TContext>>("The declared argument type cannot be used for a task argument.");
            }

            if (source.TaskType != null)
            {
                BehaviorResult<BehaviorTaskContract<TContext>> selected = Select(source.TaskType, kind, argumentsType);
                return selected.IsSuccess
                    ? BehaviorResult<BehaviorTaskContract<TContext>>.Success(new BehaviorTaskContract<TContext>(source, kind, argumentsType))
                    : selected;
            }

            Type expected = DelegateType(kind, argumentsType);
            return source.TaskDelegate!.GetType() == expected
                ? BehaviorResult<BehaviorTaskContract<TContext>>.Success(new BehaviorTaskContract<TContext>(source, kind, argumentsType))
                : Failure<BehaviorTaskContract<TContext>>("The task delegate does not match the selected behavior task contract.");
        }

        private static IReadOnlyList<BehaviorTaskContract<TContext>> CreateContracts (Type taskType)
        {
            List<BehaviorTaskContract<TContext>> result = new List<BehaviorTaskContract<TContext>>();
            AddContracts(result, taskType, BehaviorTaskKind.Action, false);
            AddContracts(result, taskType, BehaviorTaskKind.Action, true);
            AddContracts(result, taskType, BehaviorTaskKind.Condition, false);
            AddContracts(result, taskType, BehaviorTaskKind.Condition, true);
            return new ReadOnlyCollection<BehaviorTaskContract<TContext>>(result);
        }

        private static void AddContracts (ICollection<BehaviorTaskContract<TContext>> result, Type taskType, BehaviorTaskKind kind, bool withArguments)
        {
            Type genericDefinition = kind == BehaviorTaskKind.Action ? typeof(IBehaviorAction<,>) : typeof(IBehaviorCondition<,>);
            Type noArgumentsDefinition = kind == BehaviorTaskKind.Action ? typeof(IBehaviorAction<>) : typeof(IBehaviorCondition<>);
            List<Type> argumentTypes = new List<Type>();
            bool hasNoArgumentsContract = false;
            foreach (Type implemented in taskType.GetInterfaces())
            {
                if (!withArguments && implemented.IsGenericType && implemented.GetGenericTypeDefinition() == noArgumentsDefinition && implemented.GenericTypeArguments[0] == typeof(TContext))
                {
                    hasNoArgumentsContract = true;
                }
                else if (withArguments && implemented.IsGenericType && implemented.GetGenericTypeDefinition() == genericDefinition && implemented.GenericTypeArguments[0] == typeof(TContext))
                {
                    Type argumentsType = implemented.GenericTypeArguments[1];
                    if (BehaviorTaskArgumentTypes.IsValid(argumentsType))
                    {
                        argumentTypes.Add(argumentsType);
                    }
                }
            }

            if (hasNoArgumentsContract)
            {
                result.Add(new BehaviorTaskContract<TContext>(BehaviorTaskSource.FromType(taskType), kind, null));
            }
            argumentTypes.Sort((left, right) => StringComparer.Ordinal.Compare(left.FullName, right.FullName));
            foreach (Type argumentsType in argumentTypes)
            {
                result.Add(new BehaviorTaskContract<TContext>(BehaviorTaskSource.FromType(taskType), kind, argumentsType));
            }
        }

        private static bool IsConcreteTaskType (Type? taskType) => taskType != null && taskType.IsClass && !taskType.IsAbstract && !taskType.ContainsGenericParameters;

        private static Type DelegateType (BehaviorTaskKind kind, Type? argumentsType)
        {
            if (argumentsType == null)
            {
                return kind == BehaviorTaskKind.Action ? typeof(BehaviorAction<TContext>) : typeof(BehaviorCondition<TContext>);
            }

            Type definition = kind == BehaviorTaskKind.Action ? typeof(BehaviorAction<,>) : typeof(BehaviorCondition<,>);
            return definition.MakeGenericType(typeof(TContext), argumentsType);
        }

        private static BehaviorResult<T> Failure<T> (string message) => BehaviorResult<T>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidTask, message));
    }
}
