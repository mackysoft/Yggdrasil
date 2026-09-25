using System;

namespace MackySoft.Yggdrasil.Tasks
{
    internal static class BehaviorTaskArgumentTypes
    {
        internal static bool IsValid (Type type)
        {
            return type != typeof(void)
                && !type.IsByRef
                && !type.IsPointer
                && !type.ContainsGenericParameters;
        }
    }
}
