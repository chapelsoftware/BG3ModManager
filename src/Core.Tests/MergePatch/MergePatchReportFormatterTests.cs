using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergePatchReportFormatterTests
{
	[Theory]
	[InlineData("SpellsLearned", "Spells Learned")]
	[InlineData("UseCosts", "Use Costs")]
	[InlineData("Boosts", "Boosts")]
	[InlineData("AIFlags", "AI Flags")]
	[InlineData("Level3", "Level3")]
	[InlineData("Spell_Type", "Spell Type")]
	public void SplitWords(string input, string expected)
	{
		Assert.Equal(expected, MergePatchReportFormatter.SplitWords(input));
	}

	[Fact]
	public void RecordTitles()
	{
		var spell = new MergeRecordResult
		{
			Kind = MergeRecordKind.StatsEntry,
			Key = "Shout_Rage",
			Base = new MergeRecord { Kind = MergeRecordKind.StatsEntry, Key = "Shout_Rage", Type = "SpellData" }
		};
		Assert.Equal("Spell \"Shout_Rage\"", MergePatchReportFormatter.GetRecordTitle(spell));

		var progression = new MergeRecordResult
		{
			Kind = MergeRecordKind.Progression,
			Key = "guid",
			Base = new MergeRecord
			{
				Kind = MergeRecordKind.Progression,
				Key = "guid",
				Fields = new List<MergeField> { new MergeField { Name = "Name", Value = "Barbarian" }, new MergeField { Name = "Level", Value = "3" } }
			}
		};
		Assert.Equal("Progression \"Barbarian\" level 3", MergePatchReportFormatter.GetRecordTitle(progression));
		Assert.Equal("Sub Classes of Progression \"Barbarian\" level 3", MergePatchReportFormatter.GetFieldLabel(progression, new MergeFieldResult { Name = "SubClasses" }));
	}

	[Fact]
	public void ReportText_ListsFieldsAndSummary()
	{
		var record = new MergeRecordResult
		{
			Kind = MergeRecordKind.StatsEntry,
			Key = "Shout_Rage",
			Base = new MergeRecord { Kind = MergeRecordKind.StatsEntry, Key = "Shout_Rage", Type = "SpellData" },
			Fields = new List<MergeFieldResult>
			{
				new MergeFieldResult
				{
					Name = "Cooldown",
					Status = MergeStatus.NeedsDecision,
					BaseValue = "OncePerTurn",
					ModValues = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("a", "OncePerRest"), new KeyValuePair<string, string>("b", null) }
				}
			}
		};
		var text = MergePatchReportFormatter.GetReportText(new[] { record }, x => x == "a" ? "Mod A" : "Mod B");
		Assert.Contains("1 record(s); 1 needs a decision", text);
		Assert.Contains("[Needs a decision] Spell \"Shout_Rage\" (Stats)", text);
		Assert.Contains("Mod A: OncePerRest", text);
		Assert.Contains("Mod B: (not set)", text);
		Assert.Contains("Result: (undecided)", text);
		Assert.Equal("Nothing to merge", MergePatchReportFormatter.GetStatusSummary(Array.Empty<MergeRecordResult>()));
	}

	[Fact]
	public void StatusCounts_RecordCombiningSingleChangesCountsAsMerged()
	{
		var engine = new MergeEngine();
		var baseRecord = Merging.MergeTestRecords.Stats("WPN_Sword", "Weapon", "", "Damage", "1d6", "Weight", "1");
		var combined = engine.Merge(baseRecord, new[]
		{
			Merging.MergeTestRecords.A(Merging.MergeTestRecords.Stats("WPN_Sword", "Weapon", "", "Damage", "2d6", "Weight", "1")),
			Merging.MergeTestRecords.B(Merging.MergeTestRecords.Stats("WPN_Sword", "Weapon", "", "Damage", "1d6", "Weight", "3"))
		});
		var lastOnly = engine.Merge(baseRecord, new[]
		{
			Merging.MergeTestRecords.A(baseRecord.Clone()),
			Merging.MergeTestRecords.B(Merging.MergeTestRecords.Stats("WPN_Sword", "Weapon", "", "Damage", "1d6", "Weight", "3"))
		});

		var counts = MergePatchReportFormatter.GetStatusCounts(new[] { combined, lastOnly });

		Assert.Equal(1, counts[MergeStatus.AutoMerged]);
		Assert.Equal(1, counts[MergeStatus.Unchanged]);
		Assert.Equal("1 merged", MergePatchReportFormatter.GetStatusSummary(new[] { combined, lastOnly }));
		Assert.Contains("[Merged] ", MergePatchReportFormatter.GetReportText(new[] { combined }, x => x));
	}

	[Fact]
	public void JoinNames()
	{
		Assert.Equal("A", MergePatchReportFormatter.JoinNames(new[] { "A" }));
		Assert.Equal("A and B", MergePatchReportFormatter.JoinNames(new[] { "A", "B" }));
		Assert.Equal("A, B and C", MergePatchReportFormatter.JoinNames(new[] { "A", "B", "C" }));
	}
}
