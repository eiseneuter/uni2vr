using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    static class RoomscaleBinding
    {
        // Only the Mono instance icall with a by-reference Vector3 is supported.
        // A static native-self binding, a stripped wrapper or a different return
        // layout must never reach the native adapter.
        internal static MethodInfo Find(Type controller, Type flags)
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.DeclaredOnly | BindingFlags.ExactBinding;
            Type vector = typeof(Vector3);
            if (!flags.IsEnum || Enum.GetUnderlyingType(flags) != typeof(int) ||
                !vector.IsLayoutSequential || Marshal.SizeOf(vector) != 12) return null;
            MethodInfo wrapper = controller.GetMethod("Move", instance | BindingFlags.Public,
                null, new Type[] { vector }, null);
            MethodInfo method = controller.GetMethod("Move_Injected", instance | BindingFlags.NonPublic,
                null, new Type[] { vector.MakeByRefType() }, null);
            if (wrapper == null || wrapper.ReturnType != flags || wrapper.IsGenericMethod ||
                wrapper.GetParameters()[0].ParameterType != vector ||
                method == null || !method.IsPrivate || method.IsGenericMethod || method.ReturnType != flags ||
                method.GetParameters()[0].ParameterType != vector.MakeByRefType() || method.GetParameters()[0].IsOut ||
                (method.GetMethodImplementationFlags() & MethodImplAttributes.InternalCall) == 0) return null;
            return method;
        }
    }
}
