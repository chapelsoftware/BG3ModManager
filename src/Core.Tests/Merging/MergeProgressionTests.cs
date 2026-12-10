using DivinityModManager.Models.Merging;

using Xunit;

using static DivinityModManager.Tests.Merging.MergeTestRecords;

namespace DivinityModManager.Tests.Merging;

public class MergeProgressionTests
{
	private const string Key = "prog-barbarian-3";

	[Fact]
	public void TwoModsEachAddASubclass_BothAreKept()
	{
		var baseRecord = Progression(Key, "3", new[] { "Boosts", "ActionResource(Rage,1,0)" }, SubClasses("sub-berserker", "sub-wildheart"));
		var modA = Progression(Key, "3", new[] { "Boosts", "ActionResource(Rage,1,0)" }, SubClasses("sub-berserker", "sub-wildheart", "sub-mod-a"));
		var modB = Progression(Key, "3", new[] { "Boosts", "ActionResource(Rage,1,0)" }, SubClasses("sub-berserker", "sub-wildheart", "sub-mod-b"));

		var result = Merge(baseRecord, A(modA), B(modB));

		var subclasses = result.GetField("SubClasses");
		Assert.Equal(MergeStatus.AutoMerged, subclasses.Status);
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal("Mod A and Mod B both add subclasses; the merged list keeps all of them.", subclasses.Explanation);
		Assert.Equal("Mod A and Mod B both change Barbarian level 3. Combined automatically: SubClasses.", result.Explanation);

		var container = Assert.Single(result.Merged.Children);
		Assert.Equal("SubClasses", container.Id);
		Assert.Equal(new[] { "sub-berserker", "sub-wildheart", "sub-mod-a", "sub-mod-b" }, container.Children.Select(x => x.Fields[0].Value));
		Assert.Equal("sub-berserker;sub-wildheart;sub-mod-a;sub-mod-b", subclasses.MergedValue);
	}

	[Fact]
	public void SubclassesKeyedByStoreKey_AreMatchedCaseInsensitively()
	{
		var baseRecord = Progression(Key, "3", Array.Empty<string>(), SubClasses("ABC"));
		var modA = Progression(Key, "3", Array.Empty<string>(), SubClasses("ABC", "def"));
		var modB = Progression(Key, "3", Array.Empty<string>(), SubClasses("ABC", "ghi"));
		foreach (var record in new[] { baseRecord, modA, modB })
		{
			foreach (var child in record.Children[0].Children)
			{
				child.Key = child.Fields[0].Value.ToLowerInvariant();
			}
		}
		var result = Merge(baseRecord, A(modA), B(modB));
		Assert.Equal(3, result.Merged.Children[0].Children.Count);
	}

	[Fact]
	public void SubclassRemovedByOneMod_IsRemoved()
	{
		var baseRecord = Progression(Key, "3", Array.Empty<string>(), SubClasses("s1", "s2"));
		var result = Merge(baseRecord, A(Progression(Key, "3", Array.Empty<string>(), SubClasses("s1"))), B(Progression(Key, "3", Array.Empty<string>(), SubClasses("s1", "s2", "s3"))));
		Assert.Equal(new[] { "s1", "s3" }, result.Merged.Children[0].Children.Select(x => x.Fields[0].Value));
		Assert.Contains(result.GetField("SubClasses").Items, x => x.Value == "s2" && x.State == MergeListItemState.Removed);
	}

	[Fact]
	public void SubclassesOnANodeWithoutThem_AreAdded()
	{
		var baseRecord = Progression(Key, "3", Array.Empty<string>());
		var result = Merge(baseRecord, A(Progression(Key, "3", Array.Empty<string>(), SubClasses("a"))), B(Progression(Key, "3", Array.Empty<string>(), SubClasses("b"))));
		Assert.Equal(new[] { "a", "b" }, result.Merged.Children.Single().Children.Select(x => x.Fields[0].Value));
	}

	[Fact]
	public void SameSelectorChangedDifferently_NeedsDecision()
	{
		var baseRecord = Progression(Key, "3", new[] { "Selectors", "SelectSpells(list-1,2);AddSpells(list-2)" });
		var modA = Progression(Key, "3", new[] { "Selectors", "SelectSpells(list-1,3);AddSpells(list-2)" });
		var modB = Progression(Key, "3", new[] { "Selectors", "SelectSpells(list-1,4);AddSpells(list-2)" });

		var result = Merge(baseRecord, A(modA), B(modB));

		var selectors = result.GetField("Selectors");
		Assert.Equal(MergeStatus.NeedsDecision, selectors.Status);
		Assert.StartsWith("Mod A and Mod B change the same choices in different ways: Mod A has SelectSpells(list-1,3), Mod B has SelectSpells(list-1,4).", selectors.Explanation);
		Assert.Equal("AddSpells(list-2);SelectSpells(list-1,4)", result.Merged.GetValue("Selectors"));
	}

	[Fact]
	public void SelectorAddedByBoth_CombinedWithoutClash()
	{
		var baseRecord = Progression(Key, "3", new[] { "Selectors", "AddSpells(list-2)" });
		var result = Merge(baseRecord,
			A(Progression(Key, "3", new[] { "Selectors", "AddSpells(list-2);SelectPassives(p-a,1)" })),
			B(Progression(Key, "3", new[] { "Selectors", "AddSpells(list-2);SelectSkills(s-b,2)" })));
		Assert.Equal(MergeStatus.AutoMerged, result.GetField("Selectors").Status);
		Assert.Equal("AddSpells(list-2);SelectPassives(p-a,1);SelectSkills(s-b,2)", result.Merged.GetValue("Selectors"));
	}

	[Fact]
	public void PassivesAddedAndRemoved_AreSets()
	{
		var baseRecord = Progression(Key, "3", new[] { "PassivesAdded", "DangerSense;RecklessAttack", "PassivesRemoved", "X" });
		var result = Merge(baseRecord,
			A(Progression(Key, "3", new[] { "PassivesAdded", "DangerSense;RecklessAttack;ModA_Passive", "PassivesRemoved", "X" })),
			B(Progression(Key, "3", new[] { "PassivesAdded", "DangerSense;ModB_Passive", "PassivesRemoved", "X;Y" })));
		Assert.Equal("DangerSense;ModA_Passive;ModB_Passive", result.Merged.GetValue("PassivesAdded"));
		Assert.Equal("X;Y", result.Merged.GetValue("PassivesRemoved"));
	}

	[Fact]
	public void BoostItemsAreOpaque_AndResourceAmountsClash()
	{
		var baseRecord = Progression(Key, "3", new[] { "Boosts", "ActionResource(Rage,2,0);Proficiency(Shields)" });
		var result = Merge(baseRecord,
			A(Progression(Key, "3", new[] { "Boosts", "ActionResource(Rage,3,0);Proficiency(Shields)" })),
			B(Progression(Key, "3", new[] { "Boosts", "ActionResource(Rage,4,0);Proficiency(Shields);Proficiency(HeavyArmor)" })));
		var boosts = result.GetField("Boosts");
		Assert.Equal(MergeStatus.NeedsDecision, boosts.Status);
		Assert.Equal("Proficiency(Shields);ActionResource(Rage,4,0);Proficiency(HeavyArmor)", boosts.MergedValue);
	}

	[Fact]
	public void BoostsForDifferentResourceLevels_DontClash()
	{
		var baseRecord = Progression(Key, "3", new[] { "Boosts", "ActionResource(SpellSlot,2,1)" });
		var result = Merge(baseRecord,
			A(Progression(Key, "3", new[] { "Boosts", "ActionResource(SpellSlot,2,1);ActionResource(SpellSlot,1,2)" })),
			B(Progression(Key, "3", new[] { "Boosts", "ActionResource(SpellSlot,2,1);ActionResource(SpellSlot,1,3)" })));
		Assert.Equal(MergeStatus.AutoMerged, result.GetField("Boosts").Status);
	}

	[Fact]
	public void DifferentLevels_AreADifferentNodeReusingTheUUID()
	{
		var baseRecord = Progression(Key, "3", Array.Empty<string>(), SubClasses("s1"));
		var result = Merge(baseRecord, A(Progression(Key, "3", Array.Empty<string>(), SubClasses("s1", "a"))), B(Progression(Key, "4", new[] { "PassivesAdded", "Extra" })));

		Assert.Equal(MergeStatus.PickedWinner, result.Status);
		Assert.Null(result.Merged);
		Assert.Equal(MergeStatus.PickedWinner, result.GetField("Level").Status);
		Assert.Contains("different Level values (3 and 4)", result.Explanation);
	}

	[Fact]
	public void DifferentTableUUIDs_PickWinner()
	{
		var other = Progression(Key, "3", Array.Empty<string>());
		other.Fields.First(x => x.Name == "TableUUID").Value = "table-2";
		var result = Merge(Progression(Key, "3", Array.Empty<string>()), A(Progression(Key, "3", new[] { "AllowImprovement", "true" })), B(other));
		Assert.Equal(MergeStatus.PickedWinner, result.Status);
		Assert.Equal(MergeStatus.PickedWinner, result.GetField("TableUUID").Status);
		Assert.Equal(MergeStatus.PickedWinner, result.GetField("AllowImprovement").Status);
	}

	[Fact]
	public void ValueTypesAreKept()
	{
		var baseRecord = Progression(Key, "3", Array.Empty<string>());
		baseRecord.Fields[0].ValueType = "uint8";
		var a = Progression(Key, "3", new[] { "AllowImprovement", "true" });
		a.Fields.Last().ValueType = "bool";
		var result = Merge(baseRecord, A(a), B(Progression(Key, "3", Array.Empty<string>())));
		Assert.Equal("uint8", result.Merged.GetField("Level").ValueType);
		Assert.Equal("bool", result.Merged.GetField("AllowImprovement").ValueType);
	}
}
