using System;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Creates revised immutable behavior tree definitions through an editing transaction.</summary>
    public static class BehaviorTreeEditingExtensions
    {
        /// <summary>Applies an editing transaction and returns a new definition when it changes the tree.</summary>
        public static BehaviorTreeDefinition<TContext> Edit<TContext> (this BehaviorTreeDefinition<TContext> definition, Action<BehaviorTreeEditor<TContext>> edit)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            if (edit == null)
            {
                throw new ArgumentNullException(nameof(edit));
            }

            BehaviorTreeEditor<TContext> editor = new BehaviorTreeEditor<TContext>(definition, new BehaviorRevisionId(Guid.NewGuid()));
            try
            {
                edit(editor);
                return editor.Complete();
            }
            finally
            {
                editor.Invalidate();
            }
        }
    }
}
