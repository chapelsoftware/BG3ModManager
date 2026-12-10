using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

using static DivinityModManager.Tests.Merging.MergeTestRecords;

namespace DivinityModManager.Tests.Merging;

public class MergeRootTemplateTests
{
	private const string MapKey = "template-guard";

	private static MergeRecord Template(string[] namesAndValues, params MergeChildNode[] children)
	{
		var fields = new List<string> { "MapKey", MapKey, "Name", "Guard", "Type", "character" };
		fields.AddRange(namesAndValues);
		var record = Node(MergeRecordKind.RootTemplate, MapKey, "GameObjects", fields.ToArray(), children);
		record.Region = "Templates";
		return record;
	}

	private static MergeChildNode Inventory(params string[] items) =>
		Child("InventoryList", Array.Empty<string>(), items.Select(x => Child("InventoryItem", new[] { "Object", x })).ToArray());

	private static MergeChildNode Tags(params string[] tags) =>
		Child("Tags", Array.Empty<string>(), tags.Select(x => Child("Tag", new[] { "Object", x })).ToArray());

	private const string FileVersion = "_OriginalFileVersion_";

	[Fact]
	public void OnlyFileVersionDiffers_IsNotAConflict()
	{
		var baseRecord = Template(new[] { "VisualTemplate", "visual-base", FileVersion, "145100352641827016" }, Tags("t1"));
		var a = Template(new[] { "VisualTemplate", "visual-base", FileVersion, "144115207403209034" }, Tags("t1"));
		var b = Template(new[] { "VisualTemplate", "visual-base", FileVersion, "144115207403209035" }, Tags("t1"));
		var c = Template(new[] { "VisualTemplate", "visual-base" }, Tags("t1"));

		var result = Merge(baseRecord, A(a), B(b), C(c));

		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.Null(result.Merged);
		Assert.DoesNotContain(result.Fields, x => x.Name == FileVersion);
		Assert.DoesNotContain(FileVersion, result.Explanation);
		Assert.Equal("Mod A, Mod B and Mod C only re-save the character template \"Guard\" without changing what it does, so there is nothing to merge.", result.Explanation);

		var conflict = new MergeConflictSet { Kind = MergeRecordKind.RootTemplate, Key = MapKey, Base = baseRecord };
		conflict.Contenders.AddRange(new[] { A(a), B(b), C(c) });
		Assert.Empty(new MergeEngine().Merge(new[] { conflict }));
	}

	[Fact]
	public void FileVersionChangedAlongsideRealField_OnlyTheRealFieldIsReported()
	{
		var baseRecord = Template(new[] { "VisualTemplate", "visual-base", "Icon", "icon-base", FileVersion, "145100352641827016" });
		var a = Template(new[] { "VisualTemplate", "visual-new", "Icon", "icon-base", FileVersion, "144115207403209034" });
		var b = Template(new[] { "VisualTemplate", "visual-new", "Icon", "icon-b", FileVersion, "144115207403209035" });
		var c = Template(new[] { "VisualTemplate", "visual-base", "Icon", "icon-c" });
		b.GetField(FileVersion).ValueType = "int64";

		var result = Merge(baseRecord, A(a), B(b), C(c));

		Assert.Equal(MergeStatus.NeedsDecision, result.Status);
		Assert.Equal(new[] { "MapKey", "Name", "Type", "VisualTemplate", "Icon" }, result.Fields.Select(x => x.Name));
		Assert.Equal(MergeStatus.AutoMerged, result.GetField("VisualTemplate").Status);
		Assert.Equal(MergeStatus.NeedsDecision, result.GetField("Icon").Status);
		Assert.DoesNotContain(FileVersion, result.Explanation);
		Assert.Contains("Combined automatically: VisualTemplate.", result.Explanation);
		// The last mod that sets the stamp: C has none, so B's.
		Assert.Equal("144115207403209035", result.Merged.GetValue(FileVersion));
		Assert.Equal("int64", result.Merged.GetField(FileVersion).ValueType);
	}

	[Fact]
	public void FileVersionSetByNoMod_KeepsTheBaseValue()
	{
		var baseRecord = Template(new[] { "Icon", "icon-base", FileVersion, "145100352641827016" });
		var result = Merge(baseRecord, A(Template(new[] { "Icon", "icon-a" })), B(Template(new[] { "Icon", "icon-a", "Stats", "Guard_Stats" })));

		Assert.EndsWith(" Combined automatically: Icon.", result.Explanation);
		Assert.Equal("145100352641827016", result.Merged.GetValue(FileVersion));
	}

	[Fact]
	public void IdenticalContenders_AreNotAConflict()
	{
		var baseRecord = Template(new[] { "VisualTemplate", "visual-base", FileVersion, "145100352641827016" }, Inventory("i1"));
		var a = Template(new[] { "VisualTemplate", "visual-new", FileVersion, "144115207403209034" }, Inventory("i1", "i2"));
		var b = Template(new[] { "VisualTemplate", "visual-new", FileVersion, "144115207403209035" }, Inventory("i1", "i2"));

		var result = Merge(baseRecord, A(a), B(b));

		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.Null(result.Merged);
		Assert.Equal("Mod A and Mod B both use the same version of the character template \"Guard\", so the game gets it whatever the load order and there is nothing to merge.", result.Explanation);

		var conflict = new MergeConflictSet { Kind = MergeRecordKind.RootTemplate, Key = MapKey, Base = baseRecord };
		conflict.Contenders.AddRange(new[] { A(a), B(b) });
		Assert.Empty(new MergeEngine().Merge(new[] { conflict }));
	}

	[Fact]
	public void ReorderedChildren_AreNotAChangeAndKeepTheBaseOrder()
	{
		var baseRecord = Template(new[] { "VisualTemplate", "visual-base", "Stats", "Guard_Stats" }, Inventory("i1"), Tags("t1", "t2"));
		var a = Template(new[] { "VisualTemplate", "visual-a", "Stats", "Guard_Stats" }, Tags("t2", "t1"), Inventory("i1"));
		var b = Template(new[] { "VisualTemplate", "visual-base", "Stats", "Guard_Stats_Hard" }, Inventory("i1"), Tags("t1", "t2"));

		var result = Merge(baseRecord, A(a), B(b));

		var tags = result.GetField("child:Tags[#0]");
		Assert.Equal(MergeStatus.Unchanged, tags.Status);
		Assert.Equal("No mod changes this character's tags (Tags).", tags.Explanation);
		Assert.Equal(tags.BaseValue, tags.ModValues[0].Value);
		Assert.Equal(new[] { "InventoryList", "Tags" }, result.Merged.Children.Select(x => x.Id));
		Assert.Equal(new[] { "t1", "t2" }, result.Merged.Children[1].Children.Select(x => x.Fields[0].Value));
		Assert.EndsWith(" Mod A changes VisualTemplate; Mod B changes Stats. The merged version keeps both sets of changes.", result.Explanation);
	}

	[Fact]
	public void SameChangeToSharedFields_AreAutoMerged()
	{
		var baseRecord = Template(new[] { "VisualTemplate", "visual-base" }, Inventory("i1"));
		var changed = Template(new[] { "VisualTemplate", "visual-new" }, Inventory("i1", "i2"));
		var other = Template(new[] { "VisualTemplate", "visual-new", "Icon", "icon-b" }, Inventory("i1", "i2"));

		var result = Merge(baseRecord, A(changed), B(other));

		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal("visual-new", result.Merged.GetValue("VisualTemplate"));
		Assert.Equal(2, result.Merged.Children.Single().Children.Count);
		Assert.Equal("Appearance: Mod A and Mod B both set VisualTemplate to visual-new.", result.GetField("VisualTemplate").Explanation);
	}

	[Fact]
	public void DisjointAttributeChanges_AreCombined()
	{
		var baseRecord = Template(new[] { "VisualTemplate", "visual-base", "Stats", "Guard_Stats" });
		var result = Merge(baseRecord,
			A(Template(new[] { "VisualTemplate", "visual-a", "Stats", "Guard_Stats" })),
			B(Template(new[] { "VisualTemplate", "visual-base", "Stats", "Guard_Stats_Hard" })));

		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal("visual-a", result.Merged.GetValue("VisualTemplate"));
		Assert.Equal("Guard_Stats_Hard", result.Merged.GetValue("Stats"));
	}

	[Fact]
	public void ChildChangedByOneMod_IsTakenWhole()
	{
		var baseRecord = Template(Array.Empty<string>(), Inventory("i1"), Tags("t1"));
		var result = Merge(baseRecord,
			A(Template(Array.Empty<string>(), Inventory("i1", "i-a"), Tags("t1"))),
			B(Template(new[] { "Icon", "icon-b" }, Inventory("i1"), Tags("t1"))));

		var inventory = result.GetField("child:InventoryList[#0]");
		Assert.Equal(MergeStatus.Unchanged, inventory.Status);
		Assert.Equal(MergeTestRecords.ModA, inventory.ChosenModUUID);
		Assert.Equal("Only Mod A changes this character's inventory (InventoryList).", inventory.Explanation);
		Assert.Equal(new[] { "InventoryList", "Tags" }, result.Merged.Children.Select(x => x.Id));
		Assert.Equal(new[] { "i1", "i-a" }, result.Merged.Children[0].Children.Select(x => x.Fields[0].Value));
		Assert.Equal("icon-b", result.Merged.GetValue("Icon"));
	}

	[Fact]
	public void ChildChangedDifferently_NeedsDecisionAtChildLevel()
	{
		var baseRecord = Template(Array.Empty<string>(), Inventory("i1"), Tags("t1"));
		var result = Merge(baseRecord,
			A(Template(Array.Empty<string>(), Inventory("i1", "i-a"), Tags("t1", "t-a"))),
			B(Template(Array.Empty<string>(), Inventory("i1", "i-b"), Tags("t1"))));

		var inventory = result.GetField("child:InventoryList[#0]");
		Assert.Equal(MergeStatus.NeedsDecision, inventory.Status);
		Assert.StartsWith("Mod A and Mod B both change this character's inventory (InventoryList), in different ways.", inventory.Explanation);
		Assert.Equal(MergeStatus.Unchanged, result.GetField("child:Tags[#0]").Status);
		// Later mod for the clashing child, the one-sided change for the other.
		Assert.Equal(new[] { "i1", "i-b" }, result.Merged.Children[0].Children.Select(x => x.Fields[0].Value));
		Assert.Equal(new[] { "t1", "t-a" }, result.Merged.Children[1].Children.Select(x => x.Fields[0].Value));
	}

	[Fact]
	public void ChildRemovedByOneMod_IsRemoved()
	{
		var baseRecord = Template(Array.Empty<string>(), Inventory("i1"), Tags("t1"));
		var result = Merge(baseRecord, A(Template(Array.Empty<string>(), Tags("t1"))), B(Template(new[] { "Icon", "x" }, Inventory("i1"), Tags("t1"))));
		Assert.Equal(new[] { "Tags" }, result.Merged.Children.Select(x => x.Id));
		Assert.Equal("Only Mod A removes this character's inventory (InventoryList).", result.GetField("child:InventoryList[#0]").Explanation);
	}

	[Fact]
	public void KeyedChildren_AreMatchedByKey()
	{
		var baseRecord = Template(Array.Empty<string>(), Child("Script", new[] { "UUID", "s1", "Param", "1" }));
		var result = Merge(baseRecord,
			A(Template(Array.Empty<string>(), Child("Script", new[] { "UUID", "s2", "Param", "1" }), Child("Script", new[] { "UUID", "s1", "Param", "1" }))),
			B(Template(Array.Empty<string>(), Child("Script", new[] { "UUID", "s1", "Param", "2" }))));

		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal(new[] { "s1", "s2" }, result.Merged.Children.Select(x => x.Fields[0].Value));
		Assert.Equal("2", result.Merged.Children[0].Fields[1].Value);
	}

	[Fact]
	public void NewTemplate_FromTwoMods()
	{
		var result = Merge(null,
			A(Template(new[] { "VisualTemplate", "visual-a" }, Inventory("i1"))),
			B(Template(new[] { "VisualTemplate", "visual-b" }, Inventory("i1"))));

		Assert.Null(result.Base);
		Assert.Equal(MergeStatus.NeedsDecision, result.GetField("VisualTemplate").Status);
		Assert.Equal(MergeStatus.AutoMerged, result.GetField("child:InventoryList[#0]").Status);
		Assert.Equal("visual-b", result.Merged.GetValue("VisualTemplate"));
		Assert.Equal("GameObjects", result.Merged.Type);
		Assert.Equal("character", result.Merged.GetValue("Type"));
		Assert.Equal("Templates", result.Merged.Region);
	}
}
