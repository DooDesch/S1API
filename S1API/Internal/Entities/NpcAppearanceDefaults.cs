using System;
using System.Reflection;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// Initializes optional appearance collections added in game 0.4.9.
    /// Older game assemblies have neither member. Keep this compatible with
    /// both those assemblies and the managed properties exposed by IL2CPP.
    /// </summary>
    internal static class NpcAppearanceDefaults
    {
        private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Public;

        internal static void EnsurePresent(object appearance)
        {
            if (appearance == null)
                return;

            EnsureEmptyWhenNull(appearance, "AlternativeAppearances");
            EnsureEmptyWhenNull(appearance, "AlternativeOutfits");
        }

        private static void EnsureEmptyWhenNull(object appearance, string name)
        {
            Type type = appearance.GetType();

            // Mono exposes the public fields; the IL2CPP managed wrappers
            // expose the same members as properties.
            FieldInfo? field = type.GetField(name, MemberFlags);
            if (field != null)
            {
                if (field.GetValue(appearance) == null)
                    field.SetValue(appearance, CreateEmpty(field.FieldType));
                return;
            }

            PropertyInfo? property = type.GetProperty(name, MemberFlags);
            if (property != null && property.GetValue(appearance) == null)
                property.SetValue(appearance, CreateEmpty(property.PropertyType));

            // A missing member is expected on 0.4.8. A present member that
            // cannot be initialized must not silently proceed to deep copy.
        }

        private static object CreateEmpty(Type collectionType)
        {
            if (collectionType.IsArray)
                return Array.CreateInstance(collectionType.GetElementType()!, 0);

            // Use the wrapper's actual declared type. In particular do not
            // assume labelled appearance/outfit structs use reference arrays.
            // Avoid binding to the IntPtr constructor that wraps native memory.
            ConstructorInfo? lengthConstructor = collectionType.GetConstructor(new[] { typeof(long) });
            if (lengthConstructor != null)
                return lengthConstructor.Invoke(new object[] { 0L });

            lengthConstructor = collectionType.GetConstructor(new[] { typeof(int) });
            if (lengthConstructor != null)
                return lengthConstructor.Invoke(new object[] { 0 });

            throw new InvalidOperationException($"Cannot initialize optional NPC appearance collection '{collectionType.FullName}'.");
        }
    }
}
