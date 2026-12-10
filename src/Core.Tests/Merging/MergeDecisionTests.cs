using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

using static DivinityModManager.Tests.Merging.MergeTestRecords;

namespace DivinityModManager.Tests.Merging;

public class MergeDecisionTests
{
	private static readonly DateTimeOffset DecidedAt = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

	private static MergeRecord Sword(params string[] namesAndValues) => Stats("WPN_Test_Sword", "Weapon", "", namesAndValues);

	private static MergeConflictSet DamageClash(string valueA = "2d6", string valueB = "3d6")
	{
		return new MergeConflictSet
		{
			Kind = MergeRecordKind.StatsEntry,
			Key = "WPN_Test_Sword",
			Base = Sword("Damage", "1d6", "Weight", "1"),
			Contenders = new List<MergeRecordLayer> { A(Sword("Damage", valueA, "Weight", "1")), B(Sword("Damage", valueB, "Weight", "1")) }
		};
	}

	[Fact]
	public void Decide_ResolvesFieldAndRemembersIt()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var results = engine.Merge(new[] { DamageClash() }, store);
		var record = Assert.Single(results);

		engine.Decide(record, "Damage", MergeTestRecords.ModA, null, store);

		var damage = record.GetField("Damage");
		Assert.Equal(MergeStatus.UserResolved, damage.Status);
		Assert.Equal("2d6", record.Merged.GetValue("Damage"));
		Assert.Equal(MergeTestRecords.ModA, damage.ChosenModUUID);
		Assert.EndsWith("You chose Mod A's version.", damage.Explanation);
		Assert.Equal(MergeStatus.UserResolved, record.Status);

		// A rebuild applies it again.
		var rebuilt = engine.Merge(new[] { DamageClash() }, store).Single();
		Assert.Equal(MergeStatus.UserResolved, rebuilt.GetField("Damage").Status);
		Assert.Equal("2d6", rebuilt.Merged.GetValue("Damage"));
	}

	[Fact]
	public void Decisions_SurviveLoadOrderChanges()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var record = engine.Merge(new[] { DamageClash() }, store).Single();
		engine.Decide(record, "Damage", MergeTestRecords.ModA, null, store);

		var reordered = DamageClash();
		reordered.Contenders.Reverse();
		var rebuilt = engine.Merge(new[] { reordered }, store).Single();
		Assert.Equal(MergeStatus.UserResolved, rebuilt.GetField("Damage").Status);
		Assert.Equal("2d6", rebuilt.Merged.GetValue("Damage"));
	}

	[Fact]
	public void CustomValue_IsUsed()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var record = engine.Merge(new[] { DamageClash() }, store).Single();
		engine.Decide(record, "Damage", "", "4d6", store);

		Assert.Equal("4d6", record.Merged.GetValue("Damage"));
		Assert.Equal(MergeStatus.UserResolved, record.GetField("Damage").Status);
		Assert.Equal("", record.GetField("Damage").ChosenModUUID);
	}

	[Fact]
	public void ModUpdateChangingTheValues_AsksAgainShowingThePreviousChoice()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var record = engine.Merge(new[] { DamageClash() }, store).Single();
		engine.Decide(record, "Damage", MergeTestRecords.ModA, null, store);

		var updated = engine.Merge(new[] { DamageClash("2d6", "4d6") }, store).Single();
		var damage = updated.GetField("Damage");
		Assert.Equal(MergeStatus.NeedsDecision, damage.Status);
		Assert.NotNull(damage.PreviousDecision);
		Assert.Equal(MergeTestRecords.ModA, damage.PreviousDecision.ChosenModUUID);
		Assert.Contains("Previously chose Mod A's version; Mod B changed this field since.", damage.Explanation);
	}

	[Fact]
	public void UseLaterModForRemaining_DefaultsAndFlags_WithoutSaving()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var results = engine.Merge(new[] { DamageClash() }, store);

		var count = engine.UseLaterModForRemaining(results, store);

		Assert.Equal(1, count);
		var damage = results[0].GetField("Damage");
		Assert.Equal(MergeStatus.DefaultedToLaterMod, damage.Status);
		Assert.Equal(MergeTestRecords.ModB, damage.ChosenModUUID);
		Assert.Equal("3d6", results[0].Merged.GetValue("Damage"));
		Assert.Contains("Using Mod B's version, the mod loaded last.", damage.Explanation);
		Assert.Empty(store.Decisions);
		Assert.Empty(MergeEngine.GetPendingDecisions(results));

		// The caller can choose to keep them as decisions.
		Assert.Equal(1, store.RecordDefaultedChoices(results, DecidedAt));
		var rebuilt = engine.Merge(new[] { DamageClash() }, store).Single();
		Assert.Equal(MergeStatus.UserResolved, rebuilt.GetField("Damage").Status);
	}

	[Fact]
	public void DecidingAfterLaterModDefaults_KeepsOtherDefaults()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var contested = DamageClash();
		contested.Base.Fields.Add(Field("Value", "1"));
		contested.Contenders[0].Record.Fields.Add(Field("Value", "2"));
		contested.Contenders[1].Record.Fields.Add(Field("Value", "3"));
		var record = engine.Merge(new[] { contested }, store).Single();
		engine.UseLaterModForRemaining(new[] { record }, store);

		engine.Decide(record, "Damage", MergeTestRecords.ModA, null, store);

		Assert.Equal(MergeStatus.UserResolved, record.GetField("Damage").Status);
		Assert.Equal(MergeStatus.DefaultedToLaterMod, record.GetField("Value").Status);
	}

	[Fact]
	public void SetFieldDecision_KeepsOtherModsCompatibleAdditions()
	{
		const string key = "prog-1";
		var baseRecord = Progression(key, "1", new[] { "Selectors", "SelectSpells(x,2)" });
		var a = Progression(key, "1", new[] { "Selectors", "SelectSpells(x,3);AddSpells(a)" });
		var b = Progression(key, "1", new[] { "Selectors", "SelectSpells(x,4);AddSpells(b)" });
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var record = engine.Merge(baseRecord, new[] { A(a), B(b) }, store);
		Assert.Equal("AddSpells(a);SelectSpells(x,4);AddSpells(b)", record.Merged.GetValue("Selectors"));

		engine.Decide(record, "Selectors", MergeTestRecords.ModA, null, store);

		Assert.Equal("SelectSpells(x,3);AddSpells(a);AddSpells(b)", record.Merged.GetValue("Selectors"));
	}

	[Fact]
	public void ChildFieldDecision_PicksThatModsChild()
	{
		const string key = "class-1";
		MergeRecord Class(string extra) => Node(MergeRecordKind.ClassDescription, key, "ClassDescription", new[] { "Name", "X" },
			Child("Tags", new[] { "Object", "t1", "Extra", extra }));
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var record = engine.Merge(Class("0"), new[] { A(Class("1")), B(Class("2")) }, store);
		Assert.Equal(MergeStatus.NeedsDecision, record.GetField("Tags").Status);

		engine.Decide(record, "Tags", MergeTestRecords.ModA, null, store);
		Assert.Equal("1", record.Merged.Children.Single().Fields[1].Value);
	}

	[Fact]
	public void Fingerprint_IsStableAndOrderIndependent()
	{
		var field = new MergeFieldResult { Name = "Damage" };
		field.ModValues.Add(new KeyValuePair<string, string>("b", "3d6"));
		field.ModValues.Add(new KeyValuePair<string, string>("a", "2d6"));
		var reversed = new MergeFieldResult { Name = "Damage", ModValues = field.ModValues.AsEnumerable().Reverse().ToList() };
		var changed = new MergeFieldResult { Name = "Damage", ModValues = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("a", "2d6"), new KeyValuePair<string, string>("b", null) } };

		var fingerprint = MergeDecisionStore.ComputeFingerprint(field);
		Assert.Equal(64, fingerprint.Length);
		Assert.Equal(fingerprint, MergeDecisionStore.ComputeFingerprint(reversed));
		Assert.NotEqual(fingerprint, MergeDecisionStore.ComputeFingerprint(changed));
	}

	[Fact]
	public void Store_SavesAndLoadsJson()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var record = engine.Merge(new[] { DamageClash() }, store).Single();
		store.Record(record, record.GetField("Damage"), MergeTestRecords.ModB, null, DecidedAt);
		store.Record(record, record.GetField("Weight"), "", "7", DecidedAt);

		var directory = Path.Combine(Path.GetTempPath(), "bg3mm-merge-tests-" + Guid.NewGuid().ToString("N"));
		var path = Path.Combine(directory, "Data", "MergeDecisions.json");
		try
		{
			store.Save(path);
			var loaded = MergeDecisionStore.Load(path);

			Assert.Equal(2, loaded.Decisions.Count);
			Assert.Equal(new[] { "Damage", "Weight" }, loaded.Decisions.Select(x => x.FieldName));
			var damage = loaded.Find(record.Id, "Damage");
			Assert.Equal(MergeTestRecords.ModB, damage.ChosenModUUID);
			Assert.Equal(DecidedAt, damage.DecidedAt);
			Assert.Equal(record.GetField("Damage").ModValues, damage.ModValues);
			Assert.Equal("7", loaded.Find(record.Id, "Weight").CustomValue);
			Assert.Equal(store.ToJson(), loaded.ToJson());

			var rebuilt = engine.Merge(new[] { DamageClash() }, loaded).Single();
			Assert.Equal("3d6", rebuilt.Merged.GetValue("Damage"));
		}
		finally
		{
			if (Directory.Exists(directory))
			{
				Directory.Delete(directory, true);
			}
		}
	}

	[Fact]
	public void Load_MissingFileGivesEmptyStore()
	{
		var store = MergeDecisionStore.Load(Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid().ToString("N") + ".json"));
		Assert.Empty(store.Decisions);
	}

	[Fact]
	public void Record_ReplacesEarlierChoice()
	{
		var engine = new MergeEngine();
		var store = new MergeDecisionStore();
		var record = engine.Merge(new[] { DamageClash() }, store).Single();
		store.Record(record, record.GetField("Damage"), MergeTestRecords.ModA, null, DecidedAt);
		store.Record(record, record.GetField("Damage"), MergeTestRecords.ModB, null, DecidedAt);
		Assert.Equal(MergeTestRecords.ModB, Assert.Single(store.Decisions).ChosenModUUID);
		Assert.True(store.Remove(record.Id, "Damage"));
		Assert.Empty(store.Decisions);
	}

	[Fact]
	public void SameInput_GivesIdenticalResults()
	{
		var engine = new MergeEngine();
		var inputs = new[]
		{
			DamageClash(),
			new MergeConflictSet
			{
				Kind = MergeRecordKind.Progression,
				Key = "p",
				Base = Progression("p", "3", Array.Empty<string>(), SubClasses("s1")),
				Contenders = new List<MergeRecordLayer> { A(Progression("p", "3", Array.Empty<string>(), SubClasses("s1", "a"))), B(Progression("p", "3", Array.Empty<string>(), SubClasses("s1", "b"))) }
			}
		};

		var first = JsonSerializer.Serialize(engine.Merge(inputs));
		var second = JsonSerializer.Serialize(engine.Merge(inputs.Reverse()));
		Assert.Equal(first, second);
		var results = engine.Merge(inputs);
		Assert.Equal(new[] { MergeRecordKind.StatsEntry, MergeRecordKind.Progression }, results.Select(x => x.Kind));
	}
}
