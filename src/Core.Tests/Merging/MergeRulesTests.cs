using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class MergeRulesTests
{
	[Fact]
	public void Defaults_RoundTripThroughJson()
	{
		var rules = MergeRulesLoader.CreateDefault();
		var json = MergeRulesLoader.ToJson(rules);
		var loaded = MergeRulesLoader.FromJson(json);
		Assert.Equal(json, MergeRulesLoader.ToJson(loaded));
		Assert.Equal(MergeRulesLoader.ComputeHash(rules), MergeRulesLoader.ComputeHash(loaded));
		Assert.Contains("\"Kind\": \"Progression\"", json);
	}

	[Fact]
	public void ShippedRulesFile_MatchesTheDefaults()
	{
		var path = Path.Combine(AppContext.BaseDirectory, "Resources", "MergeRules.json");
		Assert.True(File.Exists(path), path);
		var shipped = MergeRulesLoader.Load(path);
		Assert.Equal(MergeRulesLoader.ToJson(MergeRulesLoader.CreateDefault()), MergeRulesLoader.ToJson(shipped));
	}

	[Fact]
	public void Load_MissingOrBrokenFile_FallsBackToDefaults()
	{
		var missing = MergeRulesLoader.Load(Path.Combine(Path.GetTempPath(), "missing-" + Guid.NewGuid().ToString("N") + ".json"));
		Assert.Equal(MergeRulesLoader.CurrentVersion, missing.Version);

		var broken = Path.Combine(Path.GetTempPath(), "broken-" + Guid.NewGuid().ToString("N") + ".json");
		try
		{
			File.WriteAllText(broken, "{ not json");
			Assert.NotEmpty(MergeRulesLoader.Load(broken).Kinds);
		}
		finally
		{
			File.Delete(broken);
		}
	}

	[Fact]
	public void PartialJson_FillsMissingLists()
	{
		var rules = MergeRulesLoader.FromJson("{ \"Version\": 2, \"Kinds\": [ { \"Kind\": \"List\", \"ListFields\": [ { \"Name\": \"Spells\" } ] } ] }");
		Assert.Equal(2, rules.Version);
		Assert.NotNull(rules.GetListField(MergeRecordKind.List, "Spells").ClashKeyArgs);
		Assert.Empty(rules.GetKindRules(MergeRecordKind.List).ChildKeys);
		Assert.Empty(rules.GetKindRules(MergeRecordKind.List).MetadataFields);
	}

	[Fact]
	public void DefaultRules_ShapeOfTheFieldRules()
	{
		var rules = MergeRulesLoader.CreateDefault();
		Assert.NotNull(rules.GetListField(MergeRecordKind.StatsEntry, "PassivesOnEquip"));
		Assert.Null(rules.GetListField(MergeRecordKind.StatsEntry, "Boosts"));
		Assert.Null(rules.GetListField(MergeRecordKind.StatsEntry, "SpellProperties"));
		Assert.NotNull(rules.GetListField(MergeRecordKind.Progression, "Boosts"));
		Assert.Equal(new[] { 0 }, rules.GetListField(MergeRecordKind.Progression, "Selectors").ClashKeyArgs);
		Assert.Equal("Object", rules.GetKindRules(MergeRecordKind.Progression).GetChildKey("SubClass").KeyAttribute);
		Assert.Equal(new[] { "Level", "TableUUID" }, rules.GetKindRules(MergeRecordKind.Progression).IdentityFields);
		Assert.Equal("CanMerge", rules.GetKindRules(MergeRecordKind.TreasureTable).AppendFlagField);
		Assert.Equal(new[] { "_OriginalFileVersion_" }, rules.GetKindRules(MergeRecordKind.RootTemplate).MetadataFields);
		Assert.True(rules.GetKindRules(MergeRecordKind.Progression).IsMetadataField("_OriginalFileVersion_"));
		Assert.Empty(rules.GetKindRules(MergeRecordKind.StatsEntry).MetadataFields);
		Assert.Equal(new[] { "SubClass" }, rules.GetKindRules(MergeRecordKind.Progression).OrderedChildIds);
		Assert.True(rules.GetKindRules(MergeRecordKind.Race).IsOrderedChild("EyeColors"));
		Assert.False(rules.GetKindRules(MergeRecordKind.Race).IsOrderedChild("Tags"));
		Assert.Equal(new[] { "Index", "tile", "Script" }, rules.GetKindRules(MergeRecordKind.RootTemplate).OrderedChildIds);
		Assert.Equal("Compatibility Framework", Assert.Single(rules.CooperativeMods).Name);
		Assert.True(rules.IsCooperativeMod("67fbbd53-7c7d-4cfa-9409-6d737b4d92a9"));
		Assert.False(rules.IsCooperativeMod(""));
	}

	[Fact]
	public void CooperativeMods_DontCompete()
	{
		var rules = MergeRulesLoader.CreateDefault();
		rules.CooperativeMods[0].UUID = MergeTestRecords.ModB;
		var engine = new MergeEngine(rules);
		var a = MergeTestRecords.Stats("X", "Weapon", "", "Damage", "2d6");
		var b = MergeTestRecords.Stats("X", "Weapon", "", "Damage", "3d6");
		var result = engine.Merge(MergeTestRecords.Stats("X", "Weapon", "", "Damage", "1d6"), new[] { MergeTestRecords.A(a), MergeTestRecords.B(b) });
		Assert.Single(result.Contenders);
		Assert.Equal("2d6", result.Merged.GetValue("Damage"));
	}
}
