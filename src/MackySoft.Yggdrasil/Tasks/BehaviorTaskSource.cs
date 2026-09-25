using System;

namespace MackySoft.Yggdrasil.Tasks
{
    /// <summary>Identifies either a task class or a directly invoked task delegate.</summary>
    public sealed class BehaviorTaskSource
    {
        private BehaviorTaskSource (Type? taskType, Delegate? taskDelegate)
        {
            TaskType = taskType;
            TaskDelegate = taskDelegate;
        }

        /// <summary>Gets the task class to resolve when this source identifies a typed task.</summary>
        public Type? TaskType { get; }

        /// <summary>Gets the delegate to invoke when this source identifies a delegate task.</summary>
        public Delegate? TaskDelegate { get; }

        /// <summary>Creates a source for a task class.</summary>
        public static BehaviorTaskSource FromType (Type taskType)
        {
            if (taskType == null)
            {
                throw new ArgumentNullException(nameof(taskType));
            }

            return new BehaviorTaskSource(taskType, null);
        }

        /// <summary>Creates a source for a task delegate.</summary>
        public static BehaviorTaskSource FromDelegate (Delegate taskDelegate)
        {
            if (taskDelegate == null)
            {
                throw new ArgumentNullException(nameof(taskDelegate));
            }

            return new BehaviorTaskSource(null, taskDelegate);
        }
    }
}
