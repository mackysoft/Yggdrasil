using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Maintains navigable successful revisions of one behavior tree definition.</summary>
    public sealed class BehaviorTreeHistory<TContext>
    {
        private readonly List<BehaviorTreeDefinition<TContext>> revisions;
        private int currentIndex;

        /// <summary>Initializes history with an immutable initial definition.</summary>
        public BehaviorTreeHistory (BehaviorTreeDefinition<TContext> initial)
        {
            revisions = new List<BehaviorTreeDefinition<TContext>> { initial ?? throw new ArgumentNullException(nameof(initial)) };
        }

        public BehaviorTreeDefinition<TContext> Current => revisions[currentIndex];
        public bool CanUndo => currentIndex > 0;
        public bool CanRedo => currentIndex + 1 < revisions.Count;

        /// <summary>Edits the current definition and records a successful change.</summary>
        public BehaviorTreeDefinition<TContext> Edit (Action<BehaviorTreeEditor<TContext>> edit)
        {
            BehaviorTreeDefinition<TContext> result = Current.Edit(edit);
            if (ReferenceEquals(result, Current))
            {
                return result;
            }
            if (CanRedo)
            {
                revisions.RemoveRange(currentIndex + 1, revisions.Count - currentIndex - 1);
            }
            revisions.Add(result);
            currentIndex++;
            return result;
        }

        /// <summary>Moves to the preceding recorded revision.</summary>
        public bool TryUndo ()
        {
            if (!CanUndo)
            {
                return false;
            }
            currentIndex--;
            return true;
        }

        /// <summary>Moves to the following recorded revision.</summary>
        public bool TryRedo ()
        {
            if (!CanRedo)
            {
                return false;
            }
            currentIndex++;
            return true;
        }
    }
}
