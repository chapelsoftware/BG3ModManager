using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergeClashResolverTests
{
	private static MergeFieldResult Field(string name, MergeStatus status, string baseValue, params (string Mod, string Value)[] values)
	{
		return new MergeFieldResult
		{
			Name = name,
			Status = status,
			BaseValue = baseValue,
			ModValues = values.Select(x => new KeyValuePair<string, string>(x.Mod, x.Value)).ToList()
		};
	}

	private static MergeRecordResult Record(string key, params MergeFieldResult[] fields)
	{
		return new MergeRecordResult
		{
			Kind = MergeRecordKind.StatsEntry,
			Key = key,
			Base = new MergeRecord { Kind = MergeRecordKind.StatsEntry, Key = key, Type = "SpellData" },
			Fields = fields.ToList()
		};
	}

	[Fact]
	public void GetClashes_OnlyNeedsDecision()
	{
		var record = Record("Shout_Rage",
			Field("Cooldown", MergeStatus.NeedsDecision, "OncePerTurn", ("a", "OncePerRest"), ("b", "None")),
			Field("Icon", MergeStatus.Unchanged, "x", ("a", "y")),
			Field("SpellFlags", MergeStatus.AutoMerged, "A", ("a", "A;B"), ("b", "A;C")));
		var clashes = MergeClashResolver.GetClashes(new[] { record });
		var clash = Assert.Single(clashes);
		Assert.Equal("StatsEntry:Shout_Rage", clash.RecordId);
		Assert.Equal("Cooldown", clash.FieldName);
		Assert.Null(clash.PreviousDecision);
	}

	[Fact]
	public void GetClashes_AttachesOutdatedDecision()
	{
		var field = Field("Cooldown", MergeStatus.NeedsDecision, "OncePerTurn", ("a", "OncePerRest"), ("b", "None"));
		var record = Record("Shout_Rage", field);
		var oldField = Field("Cooldown", MergeStatus.NeedsDecision, "OncePerTurn", ("a", "OncePerRest"), ("b", "OncePerTurn"));
		var store = new MergeDecisionSet();
		store.SetDecision(MergeClashResolver.CreateDecision(record, oldField, "a", null, DateTimeOffset.UnixEpoch));

		var clash = Assert.Single(MergeClashResolver.GetClashes(new[] { record }, store));
		Assert.NotNull(clash.PreviousDecision);
		Assert.Equal(new[] { "b" }, MergeClashResolver.GetChangedModUUIDs(clash.PreviousDecision, field));
		var text = MergePatchReportFormatter.GetPreviousDecisionText(clash.PreviousDecision, field, x => x == "a" ? "Mod A" : "Mod B");
		Assert.Equal("Previously chose Mod A; Mod B changed this field.", text);
	}

	[Fact]
	public void CreateDecision_PickAndCustom()
	{
		var field = Field("Cooldown", MergeStatus.NeedsDecision, "OncePerTurn", ("a", "OncePerRest"), ("b", "None"));
		var record = Record("Shout_Rage", field);

		var pick = MergeClashResolver.CreateDecision(record, field, "b", "ignored", DateTimeOffset.UnixEpoch);
		Assert.Equal("b", pick.ChosenModUUID);
		Assert.Null(pick.CustomValue);
		Assert.Equal(MergePatchFingerprint.GetContenderFingerprint(field), pick.ContenderFingerprint);
		Assert.Equal(2, pick.ModValues.Count);

		var custom = MergeClashResolver.CreateDecision(record, field, "", "OncePerShortRest", DateTimeOffset.UnixEpoch);
		Assert.Equal("", custom.ChosenModUUID);
		Assert.Equal("OncePerShortRest", custom.CustomValue);

		MergeClashResolver.ApplyDecision(field, pick);
		Assert.Equal("None", field.MergedValue);
		Assert.Equal(MergeStatus.UserResolved, field.Status);

		MergeClashResolver.ApplyDecision(field, custom);
		Assert.Equal("OncePerShortRest", field.MergedValue);
		Assert.Equal("", field.ChosenModUUID);
	}

	[Fact]
	public void LaterModDecisions_AreFlagged()
	{
		var f1 = Field("Cooldown", MergeStatus.NeedsDecision, "OncePerTurn", ("a", "OncePerRest"), ("b", "None"));
		var f2 = Field("Damage", MergeStatus.NeedsDecision, "1d6", ("b", "1d8"), ("c", "1d10"));
		var record = Record("Shout_Rage", f1, f2);
		var decisions = MergeClashResolver.CreateLaterModDecisions(MergeClashResolver.GetClashes(new[] { record }), DateTimeOffset.UnixEpoch);
		Assert.Equal(2, decisions.Count);
		Assert.All(decisions, x => Assert.True(x.IsDefaulted));
		Assert.Equal("b", decisions[0].ChosenModUUID);
		Assert.Equal("c", decisions[1].ChosenModUUID);

		MergeClashResolver.ApplyDecision(f2, decisions[1]);
		Assert.Equal(MergeStatus.DefaultedToLaterMod, f2.Status);
		Assert.Equal("1d10", f2.MergedValue);
	}

	[Fact]
	public void DecisionSet_ReplacesAndSorts()
	{
		var set = new MergeDecisionSet();
		set.SetDecision(new MergeDecision { RecordId = "B", FieldName = "x", ChosenModUUID = "1" });
		set.SetDecision(new MergeDecision { RecordId = "A", FieldName = "y", ChosenModUUID = "1" });
		set.SetDecision(new MergeDecision { RecordId = "B", FieldName = "x", ChosenModUUID = "2" });
		Assert.Equal(2, set.Count);
		Assert.Equal("2", set.GetDecision("B", "x").ChosenModUUID);
		Assert.Equal(new[] { "A", "B" }, set.GetDecisions().Select(x => x.RecordId));
		Assert.True(set.RemoveDecision("A", "y"));
		Assert.Null(set.GetDecision("A", "y"));
	}
}
