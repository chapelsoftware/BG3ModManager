using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

using static DivinityModManager.Tests.Merging.MergeTestRecords;

namespace DivinityModManager.Tests.Merging;

public class MergeGroupedListTests
{
	private static MergeRecord Table(bool canMerge, params MergeChildNode[] subtables)
	{
		var record = new MergeRecord
		{
			Kind = MergeRecordKind.TreasureTable,
			Key = "TT_Guard",
			Type = "TreasureTable",
			SourcePath = "Public/Test/Stats/Generated/TreasureTable.txt",
			Children = subtables.ToList()
		};
		if (canMerge)
		{
			record.Fields.Add(Field("CanMerge", "1"));
		}
		return record;
	}

	/// <summary>
	/// A subtable as TreasureTableReader reads it. Objects are "Category,values", e.g. "I_Gold,1,0,0,0,0,0,0,0".
	/// </summary>
	private static MergeChildNode Subtable(string drops, params string[] objects)
	{
		var subtable = Child(TreasureTableReader.SubtableId, new[] { TreasureTableReader.SubtableValueField, drops });
		foreach (var line in objects)
		{
			var comma = line.IndexOf(',');
			var category = line.Substring(0, comma);
			var item = Child(TreasureTableReader.ObjectId, new[] { TreasureTableReader.CategoryField, category, TreasureTableReader.ValuesField, line.Substring(comma + 1) });
			item.Key = category;
			subtable.Children.Add(item);
		}
		return subtable;
	}

	private static MergeRecord Equipment(string weaponSet, params MergeChildNode[] groups)
	{
		return new MergeRecord
		{
			Kind = MergeRecordKind.Equipment,
			Key = "EQP_Guard",
			Type = "Equipment",
			Fields = new List<MergeField> { Field("InitialWeaponSet", weaponSet) },
			Children = groups.ToList()
		};
	}

	private static MergeChildNode Group(params string[] entries) =>
		Child("EquipmentGroup", Array.Empty<string>(), entries.Select(x => Child("Entry", new[] { "Name", x })).ToArray());

	[Fact]
	public void TreasureTable_AllCanMerge_NothingToMerge()
	{
		var baseRecord = Table(false, Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0"));
		var result = Merge(baseRecord,
			A(Table(true, Subtable("1,1", "I_Sword_A,1,0,0,0,0,0,0,0"))),
			B(Table(true, Subtable("1,1", "I_Shield_B,1,0,0,0,0,0,0,0"))));

		Assert.Null(result.Merged);
		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.Contains("Mod A and Mod B both add to the treasure table TT_Guard with CanMerge 1", result.Explanation);
	}

	[Fact]
	public void TreasureTable_BothAddSubtables_BothKept()
	{
		var gold = Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0");
		var result = Merge(Table(false, gold),
			A(Table(false, gold, Subtable("1,1", "I_Sword_A,1,0,0,0,0,0,0,0"))),
			B(Table(false, gold, Subtable("-1", "I_Shield_B,1,0,0,0,0,0,0,0"))));

		var added = result.GetField("Added subtables");
		Assert.Equal(MergeStatus.AutoMerged, added.Status);
		Assert.Equal("Mod A and Mod B both add loot; the merged list keeps all of them.", added.Explanation);
		Assert.Equal(3, result.Merged.Children.Count);
		Assert.Null(result.Merged.GetField("CanMerge"));
	}

	[Fact]
	public void TreasureTable_ObjectLinesInOneSubtable_AreUnioned()
	{
		var baseRecord = Table(false, Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0"));
		var result = Merge(baseRecord,
			A(Table(false, Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0", "I_Sword_A,1,0,0,0,0,0,0,0"))),
			B(Table(false, Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0", "I_Shield_B,2,0,0,0,0,0,0,0"))));

		var subtable = result.GetField("Subtable 1 (1,1)");
		Assert.Equal(MergeStatus.AutoMerged, subtable.Status);
		Assert.Equal("Mod A and Mod B both add loot entries; the merged list keeps all of them.", subtable.Explanation);
		Assert.Equal(3, result.Merged.Children.Single().Children.Count);
	}

	[Fact]
	public void TreasureTable_SameItemDifferentChance_NeedsDecision()
	{
		var baseRecord = Table(false, Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0"));
		var result = Merge(baseRecord,
			A(Table(false, Subtable("1,1", "I_Gold,3,0,0,0,0,0,0,0"))),
			B(Table(false, Subtable("1,1", "I_Gold,5,0,0,0,0,0,0,0"))));

		var subtable = result.GetField("Subtable 1 (1,1)");
		Assert.Equal(MergeStatus.NeedsDecision, subtable.Status);
		Assert.Contains("change the same loot entries in different ways", subtable.Explanation);
		var line = Assert.Single(result.Merged.Children.Single().Children);
		Assert.Equal("5,0,0,0,0,0,0,0", line.Fields.Single(x => x.Name == "Values").Value);
	}

	[Fact]
	public void TreasureTable_AppendingModFlattenedByTheStore_AddsOnTop()
	{
		var gold = Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0");
		var baseRecord = Table(false, gold);
		var appending = LayeredRecordStore.Apply(baseRecord, Table(true, Subtable("1,1", "I_Sword_A,1,0,0,0,0,0,0,0")));
		var result = Merge(baseRecord,
			A(appending),
			B(Table(false, Subtable("1,1", "I_Gold,1,0,0,0,0,0,0,0", "I_Gem_B,1,0,0,0,0,0,0,0"))));

		Assert.NotNull(result.Merged);
		Assert.Equal(2, result.Merged.Children.Count);
		Assert.Equal(new[] { "I_Gold", "I_Gem_B" }, result.Merged.Children[0].Children.Select(x => x.Key));
		Assert.Equal(new[] { "I_Sword_A" }, result.Merged.Children[1].Children.Select(x => x.Key));
	}

	[Fact]
	public void TreasureTable_NewTableWithCanMerge_FlagIsNotAConflict()
	{
		var result = Merge(null,
			A(Table(true, Subtable("1,1", "I_Sword_A,1,0,0,0,0,0,0,0"))),
			B(Table(false, Subtable("1,1", "I_Gem_B,1,0,0,0,0,0,0,0"))));
		Assert.Equal(MergeStatus.Unchanged, result.GetField("CanMerge").Status);
		Assert.Null(result.Merged.GetField("CanMerge"));
	}

	[Fact]
	public void Equipment_EntriesWithinGroupsAreSets_WeaponSetIsScalar()
	{
		var baseRecord = Equipment("Melee", Group("WPN_Mace"), Group("ARM_Chain"));
		var result = Merge(baseRecord,
			A(Equipment("Ranged", Group("WPN_Mace", "WPN_Dagger"), Group("ARM_Chain"))),
			B(Equipment("Melee", Group("WPN_Mace"), Group("ARM_Chain", "ARM_Shield"), Group("OBJ_Potion"))));

		Assert.Equal("Ranged", result.Merged.GetValue("InitialWeaponSet"));
		Assert.Equal(3, result.Merged.Children.Count);
		Assert.Equal(new[] { "WPN_Mace", "WPN_Dagger" }, result.Merged.Children[0].Children.Select(x => x.Fields[0].Value));
		Assert.Equal(new[] { "ARM_Chain", "ARM_Shield" }, result.Merged.Children[1].Children.Select(x => x.Fields[0].Value));
		Assert.Equal("Only Mod B changes Added equipment groups: it adds EquipmentGroup{}[Entry{Name=OBJ_Potion}].", result.GetField("Added equipment groups").Explanation);

		var clash = Merge(baseRecord, A(Equipment("Ranged", Group("WPN_Mace"), Group("ARM_Chain"))), B(Equipment("None", Group("WPN_Mace"), Group("ARM_Chain"))));
		Assert.Equal(MergeStatus.NeedsDecision, clash.GetField("InitialWeaponSet").Status);
	}

	[Fact]
	public void Equipment_EntryRemovedFromAGroup()
	{
		var baseRecord = Equipment("Melee", Group("WPN_Mace", "WPN_Club"));
		var result = Merge(baseRecord, A(Equipment("Melee", Group("WPN_Mace"))), B(Equipment("Melee", Group("WPN_Mace", "WPN_Club", "WPN_Axe"))));
		Assert.Equal(new[] { "WPN_Mace", "WPN_Axe" }, result.Merged.Children[0].Children.Select(x => x.Fields[0].Value));
	}
}
