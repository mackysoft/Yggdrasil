using System;
using System.Reflection;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal static class BoundTaskFactory<TContext>
    {
        internal static BoundTask<TContext> Create (NodeDefinition<TContext> node, object source)
        {
            BehaviorTaskContract<TContext> contract = node.TaskContract ?? throw new InvalidOperationException("A task node requires a selected task contract.");
            return source is Delegate taskDelegate
                ? CreateDelegate(contract, node.Arguments, taskDelegate)
                : CreateTask(contract, node.Arguments, source);
        }

        private static BoundTask<TContext> CreateTask (BehaviorTaskContract<TContext> contract, BehaviorFixedArguments? arguments, object source)
        {
            if (contract.ArgumentsType == null)
            {
                if (contract.Kind == BehaviorTaskKind.Action && source is IBehaviorAction<TContext> action)
                {
                    return new BoundAction<TContext>(action);
                }
                if (contract.Kind == BehaviorTaskKind.Condition && source is IBehaviorCondition<TContext> condition)
                {
                    return new BoundCondition<TContext>(condition);
                }
                throw new InvalidOperationException("The task does not implement its selected contract.");
            }

            BehaviorFixedArguments supplied = arguments ?? throw new InvalidOperationException("A task contract with declared arguments requires fixed arguments.");
            Type interfaceDefinition = contract.Kind == BehaviorTaskKind.Action ? typeof(IBehaviorAction<,>) : typeof(IBehaviorCondition<,>);
            Type interfaceType = interfaceDefinition.MakeGenericType(typeof(TContext), contract.ArgumentsType);
            if (!interfaceType.IsInstanceOfType(source))
            {
                throw new InvalidOperationException("The task does not implement its selected contract.");
            }
            return CreateTaskArgumentWrapper(contract.Kind, contract.ArgumentsType, source, supplied.GetValue());
        }

        private static BoundTask<TContext> CreateDelegate (BehaviorTaskContract<TContext> contract, BehaviorFixedArguments? arguments, Delegate task)
        {
            if (contract.ArgumentsType == null)
            {
                if (contract.Kind == BehaviorTaskKind.Action && task is BehaviorAction<TContext> action)
                {
                    return new BoundDelegateAction<TContext>(action);
                }
                if (contract.Kind == BehaviorTaskKind.Condition && task is BehaviorCondition<TContext> condition)
                {
                    return new BoundDelegateCondition<TContext>(condition);
                }
                throw new InvalidOperationException("The delegate does not implement its selected contract.");
            }

            BehaviorFixedArguments supplied = arguments ?? throw new InvalidOperationException("A task contract with declared arguments requires fixed arguments.");
            return CreateDelegateArgumentWrapper(contract.Kind, contract.ArgumentsType, task, supplied.GetValue());
        }

        private static BoundTask<TContext> CreateTaskArgumentWrapper (BehaviorTaskKind kind, Type argumentsType, object source, object? arguments)
        {
            Type wrapperDefinition = kind == BehaviorTaskKind.Action ? typeof(BoundActionWithArgs<,>) : typeof(BoundConditionWithArgs<,>);
            return CreateArgumentWrapper(wrapperDefinition, argumentsType, source, arguments);
        }

        private static BoundTask<TContext> CreateDelegateArgumentWrapper (BehaviorTaskKind kind, Type argumentsType, Delegate task, object? arguments)
        {
            Type wrapperDefinition = kind == BehaviorTaskKind.Action ? typeof(BoundDelegateActionWithArgs<,>) : typeof(BoundDelegateConditionWithArgs<,>);
            return CreateArgumentWrapper(wrapperDefinition, argumentsType, task, arguments);
        }

        private static BoundTask<TContext> CreateArgumentWrapper (Type wrapperDefinition, Type argumentsType, object source, object? arguments)
        {
            Type wrapper = wrapperDefinition.MakeGenericType(typeof(TContext), argumentsType);
            return (BoundTask<TContext>)Activator.CreateInstance(
                wrapper,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { source, arguments },
                null)!;
        }
    }
}
