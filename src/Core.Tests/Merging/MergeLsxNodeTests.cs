using DivinityModManager.Models.Merging;

using Xunit;

using static DivinityModManager.Tests.Merging.MergeTestRecords;

namespace DivinityModManager.Tests.Merging;

public class MergeLsxNodeTests
{
	private const string ListKey = "list-cleric-cantrips";

	private static MergeRecord SpellList(string spells, string name = "Cleric cantrips") =>
		Node(MergeRecordKind.List, ListKey, "SpellList", new[] { "Name", name, "Spells", spells, "UUID", ListKey });

	[Fact]
	public void SpellList_AdditionsFromBothModsAreKept()
	{
		var result = Merge(SpellList("Shout_Thaumaturgy;Target_Guidance"),
			A(SpellList("Shout_Thaumaturgy;Target_Guidance;Target_ModA")),
			B(SpellList("Shout_Thaumaturgy;Target_Guidance;Target_ModB")));

		Assert.Equal("Shout_Thaumaturgy;Target_Guidance;Target_ModA;Target_ModB", result.Merged.GetValue("Spells"));
		Assert.Equal("Mod A and Mod B both add spells; the merged list keeps all of them.", result.GetField("Spells").Explanation);
		Assert.Equal("Mod A and Mod B both change SpellList \"Cleric cantrips\". Combined automatically: Spells.", result.Explanation);
	}

	[Fact]
	public void SpellList_RenameConflict_NeedsDecision()
	{
		var result = Merge(SpellList("X"), A(SpellList("X", "Renamed A")), B(SpellList("X", "Renamed B")));
		Assert.Equal(MergeStatus.NeedsDecision, result.GetField("Name").Status);
	}

	[Fact]
	public void MergedIntoRows_DontCompete()
	{
		var mergedInto = SpellList("Target_Extra");
		mergedInto.Fields.Add(Field("MergedInto", "other-list"));
		var result = Merge(SpellList("X"), A(SpellList("X;Y")), B(mergedInto));

		Assert.Single(result.Contenders);
		Assert.Equal("X;Y", result.Merged.GetValue("Spells"));
		Assert.Equal(MergeStatus.Unchanged, result.Status);
	}

	[Fact]
	public void ClassDescription_TagsUnionedByObject_AttributesThreeWay()
	{
		MergeRecord Class(string castingAbility, params string[] tags)
		{
			var fields = new[] { "Name", "Wizard", "SpellCastingAbility", castingAbility, "UUID", "class-wizard" };
			return Node(MergeRecordKind.ClassDescription, "class-wizard", "ClassDescription", fields, tags.Select(x => Child("Tags", new[] { "Object", x })).ToArray());
		}

		var result = Merge(Class("4", "tag-wizard"), A(Class("5", "tag-wizard", "tag-a")), B(Class("4", "tag-wizard", "tag-b")));

		Assert.Equal("5", result.Merged.GetValue("SpellCastingAbility"));
		Assert.Equal(new[] { "tag-wizard", "tag-a", "tag-b" }, result.Merged.Children.Select(x => x.Fields[0].Value));
		Assert.Equal(MergeStatus.AutoMerged, result.GetField("Tags").Status);
		Assert.Equal("Mod A and Mod B both add tags; the merged list keeps all of them.", result.GetField("Tags").Explanation);

		var clash = Merge(Class("4"), A(Class("5")), B(Class("6")));
		Assert.Equal(MergeStatus.NeedsDecision, clash.GetField("SpellCastingAbility").Status);
	}

	[Fact]
	public void ClassDescription_ReorderedTags_AreNotAChange_MergedInBaseOrder()
	{
		MergeRecord Class(params string[] tags) =>
			Node(MergeRecordKind.ClassDescription, "class-wizard", "ClassDescription", new[] { "Name", "Wizard", "UUID", "class-wizard" }, tags.Select(x => Child("Tags", new[] { "Object", x })).ToArray());

		var reorderOnly = Merge(Class("t1", "t2"), A(Class("t2", "t1")), B(Class("t1", "t2", "t-b")));
		Assert.Equal(MergeStatus.Unchanged, reorderOnly.GetField("Tags").Status);
		Assert.Equal(new[] { "t1", "t2", "t-b" }, reorderOnly.Merged.Children.Select(x => x.Fields[0].Value));

		var b = Class("t1", "t2", "t-a");
		b.Fields.Add(Field("SpellCastingAbility", "5"));
		var sameAdditions = Merge(Class("t1", "t2"), A(Class("t-a", "t2", "t1")), B(b));
		Assert.Equal(MergeStatus.AutoMerged, sameAdditions.GetField("Tags").Status);
		Assert.Equal(new[] { "t1", "t2", "t-a" }, sameAdditions.Merged.Children.Select(x => x.Fields[0].Value));
	}

	[Fact]
	public void Feat_PassivesAndSelectorsAreSets()
	{
		MergeRecord Feat(string passives, string selectors) =>
			Node(MergeRecordKind.Feat, "feat-alert", "Feat", new[] { "Name", "Alert", "PassivesAdded", passives, "Selectors", selectors, "UUID", "feat-alert" });

		var result = Merge(Feat("Alert", "SelectAbilityBonus(x,AbilityBonus,1,1)"),
			A(Feat("Alert;ModA", "SelectAbilityBonus(x,AbilityBonus,1,1)")),
			B(Feat("Alert;ModB", "SelectAbilityBonus(x,AbilityBonus,2,1)")));

		Assert.Equal("Alert;ModA;ModB", result.Merged.GetValue("PassivesAdded"));
		Assert.Equal(MergeStatus.Unchanged, result.GetField("Selectors").Status);
		Assert.Equal("SelectAbilityBonus(x,AbilityBonus,2,1)", result.Merged.GetValue("Selectors"));
	}

	[Fact]
	public void ActionResource_AttributesThreeWay()
	{
		MergeRecord Resource(string maxLevel, string replenish) =>
			Node(MergeRecordKind.ActionResource, "res-ki", "ActionResourceDefinition", new[] { "MaxLevel", maxLevel, "Name", "KiPoint", "ReplenishType", replenish, "UUID", "res-ki" });

		var result = Merge(Resource("0", "ShortRest"), A(Resource("5", "ShortRest")), B(Resource("0", "Turn")));
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal("5", result.Merged.GetValue("MaxLevel"));
		Assert.Equal("Turn", result.Merged.GetValue("ReplenishType"));
	}

	[Fact]
	public void Race_ChildrenUnionedByObject_RemovalsOnlyFromBase()
	{
		MergeRecord Race(params MergeChildNode[] children) =>
			Node(MergeRecordKind.Race, "race-elf", "Race", new[] { "Name", "Elf", "UUID", "race-elf" }, children);
		MergeChildNode Eye(string id) => Child("EyeColors", new[] { "Object", id });
		MergeChildNode Hair(string id) => Child("HairColors", new[] { "Object", id });

		var result = Merge(Race(Eye("e1"), Eye("e2"), Hair("h1")),
			A(Race(Eye("e1"), Eye("e2"), Eye("e-a"), Hair("h1"))),
			B(Race(Eye("e1"), Hair("h1"), Hair("h-b"))));

		Assert.Equal(new[] { "EyeColors", "EyeColors", "HairColors", "HairColors" }, result.Merged.Children.Select(x => x.Id));
		Assert.Equal(new[] { "e1", "e-a", "h1", "h-b" }, result.Merged.Children.Select(x => x.Fields[0].Value));
		Assert.Contains("Mod B removes e2", result.GetField("EyeColors").Explanation);
		Assert.Equal("Only Mod B changes HairColors: it adds h-b.", result.GetField("HairColors").Explanation);
	}

	[Fact]
	public void ItemCombo_FieldsThreeWay()
	{
		MergeRecord Combo(params string[] namesAndValues) => Stats("Combo_Test", "ItemCombination", "", namesAndValues);
		var combo = Combo("Type 1", "Object", "Object 1", "A", "Transform 1", "None");
		combo.Kind = MergeRecordKind.ItemCombo;
		var a = Combo("Type 1", "Object", "Object 1", "B", "Transform 1", "None");
		a.Kind = MergeRecordKind.ItemCombo;
		var b = Combo("Type 1", "Object", "Object 1", "A", "Transform 1", "Consume");
		b.Kind = MergeRecordKind.ItemCombo;

		var result = Merge(combo, A(a), B(b));
		Assert.Equal(MergeRecordKind.ItemCombo, result.Kind);
		Assert.Equal("B", result.Merged.GetValue("Object 1"));
		Assert.Equal("Consume", result.Merged.GetValue("Transform 1"));
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
	}
}
