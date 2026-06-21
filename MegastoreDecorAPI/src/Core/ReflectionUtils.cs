using System;
using System.Reflection;

namespace MegastoreDecorAPI.Core
{
    internal static class ReflectionUtils
    {
        internal const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        internal const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal static FieldInfo Field(Type type, string name)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(name, InstanceFlags);
                if (field != null)
                {
                    return field;
                }
                type = type.BaseType;
            }
            return null;
        }

        internal static object GetField(object instance, string name)
        {
            FieldInfo field = Field(instance.GetType(), name);
            return field == null ? null : field.GetValue(instance);
        }

        internal static void SetField(object instance, string name, object value)
        {
            FieldInfo field = Field(instance.GetType(), name);
            if (field != null)
            {
                field.SetValue(instance, value);
            }
        }

        internal static object Invoke(object instance, string name, params object[] args)
        {
            MethodInfo method = instance.GetType().GetMethod(name, InstanceFlags);
            return method == null ? null : method.Invoke(instance, args);
        }
    }
}
