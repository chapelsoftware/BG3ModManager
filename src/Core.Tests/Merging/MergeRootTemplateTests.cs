using DivinityModManager.Models.Merging;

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

	[Fact]
	public void IdenticalContenders_AreAutoMerged()
	{
		var baseRecord = Template(new[] { "VisualTemplate", "visual-base" }, Inventory("i1"));
		var changed = Template(new[] { "VisualTemplate", "visual-new" }, Inventory("i1", "i2"));

		var result = Merge(baseRecord, A(changed), B(changed.Clone()));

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

		Assert.Equal(MergeStatus.Unchanged, result.Status);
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

		Assert.Equal(MergeStatus.Unchanged, result.Status);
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
