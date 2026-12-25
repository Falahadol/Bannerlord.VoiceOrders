using System;
using System.Reflection;
using System.Runtime.Serialization;

namespace Bannerlord.VoiceOrders.Tests;

internal static class Internals
{
    private const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public static T CreateWithoutEngine<T>()
        where T : class
    {
        var created = (T)FormatterServices.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(created);
        return created;
    }

    public static T With<T>(this T owner, string member, object? value)
        where T : class
    {
        FindField(owner.GetType(), member).SetValue(owner, value);
        return owner;
    }

    public static T Read<T>(object owner, string member) => (T)FindField(owner.GetType(), member).GetValue(owner);

    public static void SetStatic(Type owner, string member, object? value) => FindField(owner, member).SetValue(null, value);

    public static Type TypeOfField(Type owner, string member) => FindField(owner, member).FieldType;

    private static FieldInfo FindField(Type owner, string member)
    {
        for (var type = owner; type is not null; type = type.BaseType)
        {
            var field = type.GetField(member, AnyMember) ?? type.GetField($"<{member}>k__BackingField", AnyMember);
            if (field is not null)
            {
                return field;
            }
        }

        throw new MissingFieldException(owner.FullName, member);
    }
}
