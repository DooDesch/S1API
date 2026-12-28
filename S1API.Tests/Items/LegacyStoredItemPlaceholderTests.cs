using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using LegacyBuilder = S1API.Items.StorableItemDefinitionBuilder;
#if MONOMELON
using ScheduleOne.Core.Items.Framework;
using ScheduleOne.ItemFramework;
using ScheduleOne.Storage;
using ScheduleOne.Tiles;
using UnityEngine;
#endif

namespace S1API.Tests.Items;

#pragma warning disable CS0618 // The obsolete builder is the compatibility contract under test.
public sealed class LegacyStoredItemPlaceholderTests
{
    [Fact]
    public void BuildRepairsThePlaceholderBeforeNativeRegistration()
    {
        var build = typeof(LegacyBuilder).GetMethod(nameof(LegacyBuilder.Build))!;
        var repair = typeof(LegacyBuilder).GetMethod(nameof(LegacyBuilder.ReplaceBarePlaceholder),
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var il = build.GetMethodBody()!.GetILAsByteArray()!.AsSpan();
        int repairIndex = il.IndexOf(BitConverter.GetBytes(repair.MetadataToken));
        Assert.True(repairIndex >= 0);

        using var stream = File.OpenRead(build.Module.FullyQualifiedName);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        foreach (var handle in metadata.MemberReferences)
        {
            if (metadata.GetString(metadata.GetMemberReference(handle).Name) != "AddToRegistry")
                continue;

            int registerIndex = il.IndexOf(BitConverter.GetBytes(MetadataTokens.GetToken(handle)));
            if (registerIndex >= 0)
            {
                Assert.True(registerIndex > repairIndex);
                return;
            }
        }

        Assert.Fail("Legacy Build no longer calls AddToRegistry.");
    }

#if MONOMELON
    [Fact]
    public void ExplicitPrefabIsNeverReplaced()
    {
        var definition = CreateObject<StorableItemDefinition>();
        var prefab = CreateObject<StoredItem>();
        definition.StoredItem = prefab;

        Assert.False(LegacyBuilder.ReplaceBarePlaceholder(definition, CreateObject<StoredItem>(), true,
            _ => throw new InvalidOperationException("Unexpected template lookup.")));
        Assert.Same(prefab, definition.StoredItem);
    }

    [Fact]
    public void InitializedFootprintIsPreserved()
    {
        var definition = CreateObject<StorableItemDefinition>();
        var stored = CreateStoredItem(true, true);
        definition.StoredItem = stored;

        Assert.False(LegacyBuilder.ReplaceBarePlaceholder(definition, stored, false,
            _ => throw new InvalidOperationException("Unexpected template lookup.")));
        Assert.Same(stored, definition.StoredItem);
        Assert.Equal(2, stored.SizeY);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void IncompleteFootprintNeedsATemplate(bool hasTile, bool hasBuildPoint)
    {
        var definition = CreateObject<StorableItemDefinition>();
        var bare = CreateStoredItem(hasTile, hasBuildPoint);
        definition.StoredItem = bare;
        var copy = CreateStoredItem(true, true);

        Assert.True(LegacyBuilder.ReplaceBarePlaceholder(definition, bare, false, owner =>
        {
            Assert.Same(definition, owner);
            return copy;
        }));
        Assert.Same(copy, definition.StoredItem);
        Assert.Equal(2, definition.StoredItem.SizeY);
    }

    [Fact]
    public void MissingTemplateOrFailedCopySkipsVisualizationUntilRebuild()
    {
        var definition = CreateObject<StorableItemDefinition>();
        var icon = CreateObject<Sprite>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(BaseItemDefinition).GetField("_id", flags)!.SetValue(definition, "legacy.storage");
        typeof(BaseItemDefinition).GetField("_icon", flags)!.SetValue(definition, icon);
        var bare = CreateStoredItem(false, false);
        definition.StoredItem = bare;
        var instance = new StorableItemInstance(definition, 1);
        var contents = new Dictionary<StorableItemInstance, int> { [instance] = 1 };
        Assert.Throws<NullReferenceException>(() => StorageVisualizationUtility.GetVisualRepresentation(contents, 2));

        Assert.False(LegacyBuilder.ReplaceBarePlaceholder(definition, bare, false, _ => null));
        Assert.Null(definition.StoredItem);
        Assert.Empty(StorageVisualizationUtility.GetVisualRepresentation(contents, 2));

        var copy = CreateStoredItem(true, true);
        Assert.True(LegacyBuilder.ReplaceBarePlaceholder(definition, bare, false, _ => copy));
        Assert.Same(copy, instance.StoredItemPrefab);
        Assert.Equal(1, StorageVisualizationUtility.GetVisualRepresentation(contents, 2)[instance]);
        Assert.Equal("legacy.storage", instance.ID);
        Assert.Same(icon, definition.Icon);
    }

    private static StoredItem CreateStoredItem(bool hasTile, bool hasBuildPoint)
    {
        var stored = CreateObject<StoredItem>();
        var pairs = new List<CoordinateStorageFootprintTilePair>();
        if (hasTile)
        {
            for (int y = 0; y < 2; y++)
                pairs.Add(new CoordinateStorageFootprintTilePair
                {
                    coord = new Coordinate(0, y),
                    tile = CreateObject<FootprintTile>()
                });
        }
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(StoredItem).GetField("_coordinateFootprintTilePairs", flags)!.SetValue(stored, pairs);
        typeof(StoredItem).GetField("_footprintX", flags)!.SetValue(stored, -1);
        typeof(StoredItem).GetField("_footprintY", flags)!.SetValue(stored, -1);
        if (hasBuildPoint)
            typeof(StoredItem).GetField("buildPoint", flags)!.SetValue(stored, CreateObject<Transform>());
        return stored;
    }

    // Mono's Unity null check reads the cached pointer. No native methods run on these fixtures.
    private static T CreateObject<T>() where T : UnityEngine.Object
    {
        var value = TestObjectFactory.CreateUninitialized<T>();
        typeof(UnityEngine.Object).GetField("m_CachedPtr", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(value, new IntPtr(1));
        return value;
    }
#endif
}
#pragma warning restore CS0618
