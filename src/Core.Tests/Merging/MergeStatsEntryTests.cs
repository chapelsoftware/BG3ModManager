using DivinityModManager.Models.Merging;

using Xunit;

using static DivinityModManager.Tests.Merging.MergeTestRecords;

namespace DivinityModManager.Tests.Merging;

public class MergeStatsEntryTests
{
	private static MergeRecord Sword(params string[] namesAndValues) => Stats("WPN_Test_Sword", "Weapon", "_BaseWeapon", namesAndValues);

	[Fact]
	public void DisjointFieldChanges_AreCombined()
	{
		var baseRecord = Sword("Damage", "1d6", "Weight", "1");
		var result = Merge(baseRecord, A(Sword("Damage", "2d6", "Weight", "1")), B(Sword("Damage", "1d6", "Weight", "3")));

		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal("2d6", result.Merged.GetValue("Damage"));
		Assert.Equal("3", result.Merged.GetValue("Weight"));
		Assert.Equal(MergeTestRecords.ModA, result.GetField("Damage").ChosenModUUID);
		Assert.Equal("Only Mod A changes Damage, from 1d6 to 2d6.", result.GetField("Damage").Explanation);
		Assert.Equal("Mod A and Mod B both change the stats entry WPN_Test_Sword. Mod A changes Damage; Mod B changes Weight. The merged version keeps both sets of changes.", result.Explanation);
		Assert.True(result.CombinesChanges);
	}

	[Fact]
	public void OnlyTheEarlierModChanges_IsMergedToKeepIt()
	{
		// B's version is the one before the mods, so load order alone would lose A's change.
		var baseRecord = Sword("Damage", "1d6", "Weight", "1");
		var result = Merge(baseRecord, A(Sword("Damage", "2d6", "Weight", "1")), B(baseRecord.Clone()));

		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal(MergeStatus.Unchanged, result.GetField("Damage").Status);
		Assert.Equal("2d6", result.Merged.GetValue("Damage"));
		Assert.EndsWith(" Only Mod A changes anything (Damage). The merged version keeps those changes, where load order alone would use Mod B's version.", result.Explanation);
	}

	[Fact]
	public void OnlyTheLastModChanges_StaysUnchanged()
	{
		var baseRecord = Sword("Damage", "1d6", "Weight", "1");
		var result = Merge(baseRecord, A(baseRecord.Clone()), B(Sword("Damage", "1d6", "Weight", "3")));

		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.False(result.CombinesChanges);
		Assert.EndsWith(" Only Mod B, loaded last, changes anything (Weight), so the merged version is the same as load order gives.", result.Explanation);
	}

	[Fact]
	public void ThreeModsChangingDifferentFields_KeepAllTheirChanges()
	{
		var baseRecord = Sword("Damage", "1d6", "Weight", "1", "Value", "10");
		var result = Merge(baseRecord,
			A(Sword("Damage", "2d6", "Weight", "1", "Value", "10")),
			B(Sword("Damage", "1d6", "Weight", "3", "Value", "10")),
			C(Sword("Damage", "1d6", "Weight", "1", "Value", "20")));

		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.EndsWith(" Mod A changes Damage; Mod B changes Weight; Mod C changes Value. The merged version keeps all their changes.", result.Explanation);
	}

	[Fact]
	public void SameFieldDifferentValues_NeedsDecision()
	{
		var baseRecord = Sword("Damage", "1d6");
		var result = Merge(baseRecord, A(Sword("Damage", "2d6")), B(Sword("Damage", "3d6")));

		var damage = result.GetField("Damage");
		Assert.Equal(MergeStatus.NeedsDecision, damage.Status);
		Assert.Equal(MergeStatus.NeedsDecision, result.Status);
		Assert.Equal("1d6", damage.BaseValue);
		Assert.Equal(new[] { "2d6", "3d6" }, damage.ModValues.Select(x => x.Value));
		Assert.Equal(new[] { MergeTestRecords.ModA, MergeTestRecords.ModB }, damage.ModValues.Select(x => x.Key));
		Assert.StartsWith("Mod A sets Damage to 2d6, Mod B to 3d6.", damage.Explanation);
		// Until decided, the merged record uses the later mod's value.
		Assert.Equal("3d6", result.Merged.GetValue("Damage"));
		Assert.Contains("Needs your decision: Damage.", result.Explanation);
	}

	[Fact]
	public void SameChangeByBoth_AutoMerged()
	{
		var result = Merge(Sword("Damage", "1d6"), A(Sword("Damage", "2d6")), B(Sword("Damage", "2d6", "Weight", "2")));
		var damage = result.GetField("Damage");
		Assert.Equal(MergeStatus.AutoMerged, damage.Status);
		Assert.Equal("Mod A and Mod B both set Damage to 2d6.", damage.Explanation);
	}

	[Fact]
	public void MissingFieldInFlattenedEntry_IsARemoval()
	{
		var baseRecord = Sword("Damage", "1d6", "Weight", "1");
		var result = Merge(baseRecord, A(Sword("Damage", "1d6")), B(Sword("Damage", "2d6", "Weight", "1")));

		Assert.Null(result.Merged.GetField("Weight"));
		Assert.Equal("2d6", result.Merged.GetValue("Damage"));
		Assert.Equal("Only Mod A changes Weight: it removes it.", result.GetField("Weight").Explanation);
	}

	[Fact]
	public void RemovalAgainstChange_NeedsDecision()
	{
		var result = Merge(Sword("Weight", "1"), A(Sword()), B(Sword("Weight", "3")));
		var weight = result.GetField("Weight");
		Assert.Equal(MergeStatus.NeedsDecision, weight.Status);
		Assert.StartsWith("Mod A removes Weight, Mod B to 3.", weight.Explanation);
	}

	[Fact]
	public void UsingChangedByOneMod_IsTaken()
	{
		var baseRecord = Sword("Damage", "1d6");
		var changed = Stats("WPN_Test_Sword", "Weapon", "WPN_Longsword", "Damage", "1d6");
		var result = Merge(baseRecord, A(changed), B(Sword("Damage", "1d8")));

		Assert.Equal("WPN_Longsword", result.Merged.Using);
		Assert.Equal("1d8", result.Merged.GetValue("Damage"));
		Assert.Equal(MergeStatus.Unchanged, result.GetField("using").Status);
	}

	[Fact]
	public void DifferentUsingParents_NeedsDecision()
	{
		var result = Merge(Sword(), A(Stats("WPN_Test_Sword", "Weapon", "WPN_Longsword")), B(Stats("WPN_Test_Sword", "Weapon", "WPN_Greatsword")));
		Assert.Equal(MergeStatus.NeedsDecision, result.GetField("using").Status);
		Assert.Equal("WPN_Greatsword", result.Merged.Using);
	}

	[Fact]
	public void DifferentEntryTypes_PickWinnerAndLeaveToLoadOrder()
	{
		var baseRecord = Sword("Damage", "1d6");
		var result = Merge(baseRecord, A(Sword("Damage", "2d6")), B(Stats("WPN_Test_Sword", "Armor", "_BaseArmor", "ArmorClass", "12")));

		Assert.Equal(MergeStatus.PickedWinner, result.Status);
		Assert.Null(result.Merged);
		Assert.Equal(MergeStatus.PickedWinner, result.GetField("type").Status);
		Assert.Equal(MergeTestRecords.ModB, result.GetField("type").ChosenModUUID);
		Assert.Contains("Mod B, loaded last, is used as-is", result.Explanation);
	}

	[Fact]
	public void TypeChangedTheSameWayByBoth_IsMerged()
	{
		var result = Merge(Sword(), A(Stats("WPN_Test_Sword", "Armor", "", "A", "1")), B(Stats("WPN_Test_Sword", "Armor", "", "B", "2")));
		Assert.NotNull(result.Merged);
		Assert.Equal("Armor", result.Merged.Type);
		Assert.Equal("", result.Merged.Using);
	}

	[Fact]
	public void ListField_PassivesOnEquip_IsUnioned()
	{
		var baseRecord = Sword("PassivesOnEquip", "MAG_Passive_1");
		var result = Merge(baseRecord, A(Sword("PassivesOnEquip", "MAG_Passive_1;MAG_Passive_A")), B(Sword("PassivesOnEquip", "MAG_Passive_1;MAG_Passive_B")));

		var passives = result.GetField("PassivesOnEquip");
		Assert.Equal(MergeStatus.AutoMerged, passives.Status);
		Assert.Equal("MAG_Passive_1;MAG_Passive_A;MAG_Passive_B", result.Merged.GetValue("PassivesOnEquip"));
		Assert.Equal("Mod A and Mod B both add passives; the merged list keeps all of them.", passives.Explanation);
		Assert.Equal(new[] { MergeListItemState.Kept, MergeListItemState.Added, MergeListItemState.Added }, passives.Items.Select(x => x.State));
		Assert.Equal(new[] { MergeTestRecords.ModB }, passives.Items[2].ModUUIDs);
	}

	[Fact]
	public void ListField_RemovalIsExplained()
	{
		var baseRecord = Sword("PassivesOnEquip", "P1;P2");
		var result = Merge(baseRecord, A(Sword("PassivesOnEquip", "P1")), B(Sword("PassivesOnEquip", "P1;P2;P3")));

		Assert.Equal("P1;P3", result.Merged.GetValue("PassivesOnEquip"));
		Assert.Equal("Mod B adds P3. Mod A removes P2, so the merged list doesn't have it.", result.GetField("PassivesOnEquip").Explanation);
	}

	[Fact]
	public void BoostsAreOpaque_DifferentChangesClashAsWholeValues()
	{
		var baseRecord = Sword("Boosts", "Skill(Athletics,1)");
		var result = Merge(baseRecord, A(Sword("Boosts", "Skill(Athletics,1);RollBonus(SavingThrow, 1, Strength)")), B(Sword("Boosts", "Skill(Athletics,2)")));

		var boosts = result.GetField("Boosts");
		Assert.Equal(MergeStatus.NeedsDecision, boosts.Status);
		Assert.Empty(boosts.Items);
		Assert.Equal("Skill(Athletics,2)", result.Merged.GetValue("Boosts"));
	}

	[Fact]
	public void NewEntryFromTwoMods_MergesAgainstNothing()
	{
		var result = Merge(null, A(Sword("Damage", "2d6", "Weight", "1")), B(Sword("Damage", "2d6", "Value", "10")));

		Assert.Null(result.Base);
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal(new[] { "Damage", "Weight", "Value" }, result.Merged.Fields.Select(x => x.Name));
	}

	[Fact]
	public void FieldOrder_IsBaseOrderThenNewFieldsInLoadOrder()
	{
		var baseRecord = Sword("B", "1", "A", "1");
		var result = Merge(baseRecord, A(Sword("Z", "1", "B", "1", "A", "1")), B(Sword("B", "1", "A", "1", "Y", "1")));
		Assert.Equal(new[] { "B", "A", "Z", "Y" }, result.Merged.Fields.Select(x => x.Name));
	}

	[Fact]
	public void MergedRecordKeepsIdentityAndUsesLastSourcePath()
	{
		var b = Sword("Damage", "2d6");
		b.SourcePath = "Public/ModB/Stats/Generated/Data/Weapon.txt";
		var result = Merge(Sword("Damage", "1d6"), A(Sword("Weight", "2")), B(b));
		Assert.Equal("WPN_Test_Sword", result.Merged.Key);
		Assert.Equal("Weapon", result.Merged.Type);
		Assert.Equal("_BaseWeapon", result.Merged.Using);
		Assert.Equal(b.SourcePath, result.Merged.SourcePath);
	}

	[Fact]
	public void LongValues_AreNotQuotedInExplanations()
	{
		var longA = "IF(not Dead()):ApplyStatus(BURNING,100,2);DealDamage(1d4,Fire)";
		var longB = "IF(not Dead()):ApplyStatus(FROZEN,100,2);DealDamage(1d4,Cold)";
		var result = Merge(Sword("WeaponFunctors", "DealDamage(1d4,Fire)"), A(Sword("WeaponFunctors", longA)), B(Sword("WeaponFunctors", longB)));
		Assert.StartsWith("Mod A and Mod B change WeaponFunctors in different ways.", result.GetField("WeaponFunctors").Explanation);
	}

	[Fact]
	public void ThreeContenders_GroupSameValues()
	{
		var result = Merge(Sword("Damage", "1d6"), A(Sword("Damage", "2d6")), B(Sword("Damage", "3d6")), C(Sword("Damage", "2d6")));
		Assert.StartsWith("Mod A and Mod C set Damage to 2d6, Mod B to 3d6.", result.GetField("Damage").Explanation);
		Assert.StartsWith("Mod A, Mod B and Mod C all change", result.Explanation);
	}

	[Fact]
	public void EmptyValues_AreNamedInExplanations()
	{
		var result = Merge(Sword("Icon", "Sword_Icon"), A(Sword("Icon", "")), B(Sword("Icon", "")));
		Assert.Equal("Mod A and Mod B both set Icon to an empty value.", result.GetField("Icon").Explanation);
	}

	[Fact]
	public void RecordExplanation_ShortensLongFieldLists()
	{
		var names = Enumerable.Range(1, 6).Select(x => $"Field{x}").ToList();
		var baseRecord = Sword(names.SelectMany(x => new[] { x, "0" }).ToArray());
		var changed = Sword(names.SelectMany(x => new[] { x, "1" }).ToArray());
		var other = changed.Clone();
		other.Fields.Add(new MergeField { Name = "Weight", Value = "2" });
		var result = Merge(baseRecord, A(changed), B(other));
		Assert.EndsWith("Combined automatically: Field1, Field2, Field3 and 3 more.", result.Explanation);
	}
}
