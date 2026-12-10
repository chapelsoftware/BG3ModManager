using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergeClashResolverTests
{
	private const string ModA = "mod-a";
	private const string ModB = "mod-b";

	private static MergeRecord Sword(string damage, string weight)
	{
		return new MergeRecord
		{
			Kind = MergeRecordKind.StatsEntry,
			Key = "WPN_Test_Sword",
			Type = "Weapon",
			Fields = new List<MergeField>
			{
				new MergeField { Name = "Damage", Value = damage },
				new MergeField { Name = "Weight", Value = weight }
			}
		};
	}

	private static List<MergeRecordResult> Merge(MergeEngine engine, MergeDecisionStore store)
	{
		var contested = new MergeConflictSet
		{
			Kind = MergeRecordKind.StatsEntry,
			Key = "WPN_Test_Sword",
			Base = Sword("1d6", "1"),
			Contenders = new List<MergeRecordLayer>
			{
				new MergeRecordLayer { ModUUID = ModA, ModName = "Mod A", Record = Sword("2d6", "2") },
				new MergeRecordLayer { ModUUID = ModB, ModName = "Mod B", Record = Sword("3d6", "3") }
			}
		};
		return engine.Merge(new[] { contested }, store);
	}

	[Fact]
	public void GetClashes_ListsEachUndecidedField()
	{
		var results = Merge(new MergeEngine(), new MergeDecisionStore());
		var clashes = MergeClashResolver.GetClashes(results);
		Assert.Equal(new[] { "Damage", "Weight" }, clashes.Select(x => x.FieldName).OrderBy(x => x));
		Assert.All(clashes, x => Assert.Equal("StatsEntry:WPN_Test_Sword", x.RecordId));
		var damage = clashes.First(x => x.FieldName == "Damage");
		Assert.Equal("3d6", MergeClashResolver.GetModValue(damage.Field, ModB));
		Assert.Null(MergeClashResolver.GetModValue(damage.Field, "other"));
		Assert.Equal(ModB, MergeClashResolver.GetLaterModUUID(damage.Field));
	}

	[Fact]
	public void ApplyResolution_ChoiceIsSavedAndLaterModFillsTheRest()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var results = Merge(engine, store);
		var clashes = MergeClashResolver.GetClashes(results);
		var damage = clashes.First(x => x.FieldName == "Damage");

		var resolution = new MergeClashResolution { Completed = true, UseLaterModForRest = true };
		resolution.Choices.Add(new MergeClashChoice { Clash = damage, ChosenModUUID = ModA });
		MergeClashResolver.ApplyResolution(engine, results, resolution, store);

		var record = Assert.Single(results);
		Assert.Equal("2d6", record.Merged.GetValue("Damage"));
		Assert.Equal(MergeStatus.UserResolved, record.Fields.First(x => x.Name == "Damage").Status);
		Assert.Equal(MergeStatus.DefaultedToLaterMod, record.Fields.First(x => x.Name == "Weight").Status);
		Assert.Equal("3", record.Merged.GetValue("Weight"));
		Assert.Empty(MergeClashResolver.GetClashes(results));

		// Only the explicit choice is remembered
		var decision = Assert.Single(store.Decisions);
		Assert.Equal("Damage", decision.FieldName);
		var rebuilt = Merge(engine, store);
		Assert.Equal("Weight", Assert.Single(MergeClashResolver.GetClashes(rebuilt)).FieldName);
	}

	[Fact]
	public void ApplyResolution_CustomValue()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var results = Merge(engine, store);
		var damage = MergeClashResolver.GetClashes(results).First(x => x.FieldName == "Damage");

		var resolution = new MergeClashResolution { Completed = false };
		resolution.Choices.Add(new MergeClashChoice { Clash = damage, ChosenModUUID = "", CustomValue = "4d6" });
		MergeClashResolver.ApplyResolution(engine, results, resolution, store);

		Assert.Equal("4d6", results[0].Merged.GetValue("Damage"));
		Assert.Equal("4d6", Assert.Single(store.Decisions).CustomValue);
	}
}
