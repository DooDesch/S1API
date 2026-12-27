using System;
using System.Reflection;
using S1API.Internal.Entities;

namespace S1API.Tests.Entities;

public sealed class NpcAppearanceDefaultsTests
{
    [Fact]
    public void OlderAppearanceWithoutMembersIsUnchanged()
    {
        var appearance = new LegacyAppearance();

        NpcAppearanceDefaults.EnsurePresent(appearance);

        Assert.Equal(17, appearance.ExistingValue);
    }

    [Fact]
    public void MissingManagedArraysAreInitializedAndExistingValuesRetained()
    {
        var appearance = new ManagedAppearance();
        NpcAppearanceDefaults.EnsurePresent(appearance);
        Assert.Empty(appearance.AlternativeAppearances!);
        Assert.Empty(appearance.AlternativeOutfits!);

        var existingAppearances = new[] { new LabelledAppearance(5) };
        var existingOutfits = new[] { new LabelledOutfit(8) };
        appearance.AlternativeAppearances = existingAppearances;
        appearance.AlternativeOutfits = existingOutfits;
        NpcAppearanceDefaults.EnsurePresent(appearance);
        Assert.Same(existingAppearances, appearance.AlternativeAppearances);
        Assert.Same(existingOutfits, appearance.AlternativeOutfits);
    }

    [Fact]
    public void NativeWrapperShapeUsesLengthConstructorAndPreservesExistingValues()
    {
        var existing = new ArrayWrapper(3L);
        var appearance = new NativeAppearance { AlternativeOutfits = existing };

        NpcAppearanceDefaults.EnsurePresent(appearance);

        Assert.Equal(0L, appearance.AlternativeAppearances!.Length);
        Assert.Same(existing, appearance.AlternativeOutfits);
        Assert.Equal(3L, appearance.AlternativeOutfits!.Length);
    }

#if MONOMELON
    [Fact]
    public void ActualGameAppearanceInitializesEveryAvailableMember()
    {
        var appearance = new ScheduleOne.NPCs.Framework.NPCData().Appearance;

        NpcAppearanceDefaults.EnsurePresent(appearance);

        foreach (string name in new[] { "AlternativeAppearances", "AlternativeOutfits" })
        {
            FieldInfo? field = appearance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public);
            if (field != null)
                Assert.Equal(0, Assert.IsAssignableFrom<Array>(field.GetValue(appearance)).Length);
        }
    }
#endif

    private sealed class LegacyAppearance
    {
        public int ExistingValue = 17;
    }

    private readonly record struct LabelledAppearance(int Value);
    private readonly record struct LabelledOutfit(int Value);

    private sealed class ManagedAppearance
    {
        public LabelledAppearance[]? AlternativeAppearances;
        public LabelledOutfit[]? AlternativeOutfits;
    }

    // Only tests the managed shape of a wrapper; no native objects or
    // GameAssembly calls are made in the standalone test host.
    private sealed class NativeAppearance
    {
        public ArrayWrapper? AlternativeAppearances { get; set; }
        public ArrayWrapper? AlternativeOutfits { get; set; }
    }

    private sealed class ArrayWrapper
    {
        public ArrayWrapper(long length) => Length = length;
        public ArrayWrapper(IntPtr _) => throw new InvalidOperationException("Native pointer constructor chosen instead of length.");
        public long Length { get; }
    }
}
