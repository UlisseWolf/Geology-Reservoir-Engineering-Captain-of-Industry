using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mafi;

namespace GeologyReservoirEngineering.Data;

/// <summary>
/// Finds game members that this mod reaches without a public API (Harmony targets and private
/// fields), checking that they still have the expected signature, as AGENTS.md section 3
/// requires. When a member is missing or has changed, it logs one warning naming the member and
/// the feature that is skipped, and returns false: the caller then leaves the game untouched.
/// It never throws, so a game update degrades one feature instead of stopping the mod from
/// loading.
/// </summary>
internal static class GameMembers {

    private const BindingFlags ANY_INSTANCE = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>
    /// An instance method declared on <paramref name="type"/> with exactly these parameter
    /// types and this return type.
    /// </summary>
    public static bool TryGetMethod(Type type, string name, Type[] parameterTypes, Type returnType, string feature, out MethodInfo method) {
        method = type.GetMethod(name, ANY_INSTANCE | BindingFlags.DeclaredOnly | BindingFlags.ExactBinding, null, parameterTypes, null)!;
        if (method == null) {
            warn(type, name, $"method ({describe(parameterTypes)}) not found", feature);
            return false;
        }
        if (method.ReturnType != returnType) {
            warn(type, name, $"returns {method.ReturnType.FullDescription()}, expected {returnType.FullDescription()}", feature);
            method = null!;
            return false;
        }
        return true;
    }

    /// <summary>An instance field declared on <paramref name="type"/> with exactly this type.</summary>
    public static bool TryGetField(Type type, string name, Type fieldType, string feature, out FieldInfo field) {
        field = type.GetField(name, ANY_INSTANCE | BindingFlags.DeclaredOnly)!;
        return checkField(type, name, fieldType, feature, ref field);
    }

    /// <summary>
    /// The only instance field declared on <paramref name="type"/> with this type, for fields
    /// whose name is obfuscated and may change between game builds.
    /// </summary>
    public static bool TryGetOnlyFieldOfType(Type type, Type fieldType, string feature, out FieldInfo field) {
        FieldInfo[] candidates = type.GetFields(ANY_INSTANCE | BindingFlags.DeclaredOnly).Where(f => f.FieldType == fieldType).ToArray();
        if (candidates.Length != 1) {
            warn(type, $"<field of type {fieldType.FullDescription()}>", $"{candidates.Length} candidates, expected exactly 1", feature);
            field = null!;
            return false;
        }
        field = candidates[0];
        return true;
    }

    private static bool checkField(Type type, string name, Type fieldType, string feature, ref FieldInfo field) {
        if (field == null) {
            warn(type, name, "field not found", feature);
            return false;
        }
        if (field.FieldType != fieldType) {
            warn(type, name, $"has type {field.FieldType.FullDescription()}, expected {fieldType.FullDescription()}", feature);
            field = null!;
            return false;
        }
        return true;
    }

    /// <summary>
    /// Applies a Harmony patch to a target found by <see cref="TryGetMethod"/> or
    /// <see cref="TryGetOnlyConstructor"/>; if Harmony itself fails (for example the method cannot
    /// be patched any more), logs and returns false instead of throwing during load.
    ///
    /// The game calls <c>RegisterPrototypes</c> again for every game started or loaded in the same
    /// run, and Harmony applies the same postfix again each time, so it would then run twice,
    /// three times... A postfix this mod already applied to <paramref name="original"/> is
    /// therefore not applied again (returns true: the patch is in place).
    /// </summary>
    public static bool TryPatch(Harmony harmony, MethodBase original, HarmonyMethod postfix, string feature) {
        try {
            Patches? existing = Harmony.GetPatchInfo(original);
            if (existing != null && existing.Postfixes.Any(p => p.owner == harmony.Id && p.PatchMethod == postfix.method)) {
                return true;
            }
            harmony.Patch(original, postfix: postfix);
            return true;
        }
        catch (Exception e) {
            warn(original.DeclaringType!, original.Name, $"Harmony could not patch it ({e.GetType().Name}: {e.Message})", feature);
            return false;
        }
    }

    /// <summary>
    /// The only instance constructor declared on <paramref name="type"/>. A second one means the
    /// type changed, and patching "the" constructor would no longer be safe. Its parameter types
    /// are not checked: a postfix that reads only <c>__instance</c> does not depend on them, and
    /// one of them can be a type internal to the game that this mod cannot name.
    /// </summary>
    public static bool TryGetOnlyConstructor(Type type, string feature, out ConstructorInfo constructor) {
        ConstructorInfo[] constructors = type.GetConstructors(ANY_INSTANCE | BindingFlags.DeclaredOnly);
        if (constructors.Length != 1) {
            warn(type, ".ctor", $"{constructors.Length} constructors found, expected exactly one", feature);
            constructor = null!;
            return false;
        }
        constructor = constructors[0];
        return true;
    }

    /// <summary>A game type by full name, for types that may disappear in a game update.</summary>
    public static bool TryGetType(string fullName, string feature, out Type type) {
        type = AccessTools.TypeByName(fullName);
        if (type == null) {
            Log.Warning($"[Geology & Reservoir Engineering] Type {fullName} not found. Skipping: {feature}.");
            return false;
        }
        return true;
    }

    private static string describe(Type[] types) => string.Join(", ", types.Select(t => t.FullDescription()));

    private static void warn(Type type, string member, string problem, string feature) {
        Log.Warning($"[Geology & Reservoir Engineering] {type.FullName}.{member}: {problem}. " +
            $"Skipping: {feature}. The game may have been updated; please report this with your game version.");
    }
}
