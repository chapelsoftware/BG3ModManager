using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class MergeThreeWayTests
{
	private static List<string> L(string value) => value != null ? MergeTextUtils.SplitList(value) : null;

	private static MergeSetResult<string> Set(string baseValue, params string[] modValues)
	{
		var rule = new MergeListFieldRule { Name = "Selectors", ClashKeyArgs = new List<int> { 0 } };
		return MergeThreeWay.MergeSet<string>(L(baseValue), modValues.Select(L).ToList(), x => x, x => MergeTextUtils.GetClashKey(x, rule));
	}

	[Fact]
	public void Scalar_NoChange_Unchanged()
	{
		var result = MergeThreeWay.MergeScalar("1d6", new[] { "1d6", "1d6" });
		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.Equal("1d6", result.Value);
		Assert.Empty(result.ChangedBy);
	}

	[Fact]
	public void Scalar_OneChange_TakesIt()
	{
		var result = MergeThreeWay.MergeScalar("1d6", new[] { "1d6", "2d6", "1d6" });
		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.Equal("2d6", result.Value);
		Assert.Equal(new[] { 1 }, result.ChangedBy);
	}

	[Fact]
	public void Scalar_SameChange_AutoMerged()
	{
		var result = MergeThreeWay.MergeScalar("1d6", new[] { "2d6", "2d6" });
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal("2d6", result.Value);
	}

	[Fact]
	public void Scalar_DifferentChanges_NeedsDecisionDefaultingToLastChanger()
	{
		var result = MergeThreeWay.MergeScalar("1d6", new[] { "2d6", "3d6", "1d6" });
		Assert.Equal(MergeStatus.NeedsDecision, result.Status);
		Assert.Equal("3d6", result.Value);
		Assert.Equal(1, result.LatestChange);
	}

	[Fact]
	public void Scalar_RemovalAgainstChange_Clashes()
	{
		var result = MergeThreeWay.MergeScalar("1d6", new[] { null, "2d6" });
		Assert.Equal(MergeStatus.NeedsDecision, result.Status);
	}

	[Fact]
	public void Scalar_NoBase_AdditionByOne()
	{
		var result = MergeThreeWay.MergeScalar(null, new[] { "5", null });
		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.Equal("5", result.Value);
	}

	[Fact]
	public void Set_AdditionsUnionedInBaseThenLoadOrder()
	{
		var result = Set("A;B", "A;B;C", "A;B;D;C", "A;B;E");
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.True(result.Combined);
		Assert.Equal(new[] { "A", "B", "C", "D", "E" }, result.Items);
		Assert.Equal(new[] { 0, 1 }, result.Added.Single(x => x.Text == "C").ModIndexes);
	}

	[Fact]
	public void Set_RemovalByOneMod_IsApplied()
	{
		var result = Set("A;B;C", "A;C", "A;B;C;D");
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal(new[] { "A", "C", "D" }, result.Items);
		var removed = Assert.Single(result.Removed);
		Assert.Equal("B", removed.Text);
		Assert.Equal(new[] { 0 }, removed.ModIndexes);
	}

	[Fact]
	public void Set_OneChange_UsesThatModsListAndOrder()
	{
		var result = Set("A;B", "A;B", "B;A;C");
		Assert.Equal(MergeStatus.Unchanged, result.Status);
		Assert.False(result.Combined);
		Assert.Equal(new[] { "B", "A", "C" }, result.Items);
	}

	[Fact]
	public void Set_SameChange_AutoMergedWithoutCombining()
	{
		var result = Set("A", "A;B", "A;B");
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.False(result.Combined);
		Assert.Equal(new[] { "A", "B" }, result.Items);
	}

	[Fact]
	public void Set_Unordered_ReorderIsNotAChangeAndBaseOrderIsKept()
	{
		IReadOnlyList<string> items(params string[] x) => x;
		var reorder = MergeThreeWay.MergeSet(items("A", "B"), new[] { items("B", "A"), items("A", "B") }, x => x, null, false);
		Assert.Empty(reorder.ChangedBy);
		Assert.Equal(new[] { "A", "B" }, reorder.Items);

		var same = MergeThreeWay.MergeSet(items("A", "B"), new[] { items("C", "B", "A"), items("A", "C", "B") }, x => x, null, false);
		Assert.Equal(MergeStatus.AutoMerged, same.Status);
		Assert.Equal(new[] { "A", "B", "C" }, same.Items);

		var ordered = MergeThreeWay.MergeSet(items("A", "B"), new[] { items("B", "A"), items("A", "B") }, x => x);
		Assert.Equal(new[] { 0 }, ordered.ChangedBy);
	}

	[Fact]
	public void Set_WhitespaceOnlyDifference_IsNotAChange()
	{
		var result = Set("A;B", "A; B", "A;B");
		Assert.Empty(result.ChangedBy);
	}

	[Fact]
	public void Set_SameSelectorChangedDifferently_Clashes()
	{
		var result = Set("SelectSpells(X,2);AddSpells(Y)", "SelectSpells(X,3);AddSpells(Y)", "SelectSpells(X,4);AddSpells(Y)");
		Assert.Equal(MergeStatus.NeedsDecision, result.Status);
		var group = Assert.Single(result.ClashGroups);
		Assert.Equal("SelectSpells(X)", group.Key);
		Assert.Equal(new[] { "SelectSpells(X,3)", "SelectSpells(X,4)" }, group.Texts);
		// The default settles the clash in favour of the last mod.
		Assert.Equal(new[] { "AddSpells(Y)", "SelectSpells(X,4)" }, result.Items);
		Assert.Equal(new[] { "AddSpells(Y)", "SelectSpells(X,3)" }, MergeThreeWay.ResolveSet(result, 0));
	}

	[Fact]
	public void Set_SelectorChangedByOneAndOtherAddsElsewhere_NoClash()
	{
		var result = Set("SelectSpells(X,2)", "SelectSpells(X,3)", "SelectSpells(X,2);AddSpells(Z)");
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Equal(new[] { "SelectSpells(X,3)", "AddSpells(Z)" }, result.Items);
	}

	[Fact]
	public void Set_SameKeyItemsTogetherInOneMod_AreNotAClash()
	{
		var result = Set("AddSpells(Y)", "AddSpells(Y);SelectSpells(X,1);SelectSpells(X,2)", "AddSpells(Y);AddSpells(Z)");
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
		Assert.Empty(result.ClashGroups);
		Assert.Equal(new[] { "AddSpells(Y)", "SelectSpells(X,1)", "SelectSpells(X,2)", "AddSpells(Z)" }, result.Items);
	}

	[Fact]
	public void Set_NewSelectorAddedDifferentlyByTwoMods_Clashes()
	{
		var result = Set(null, "SelectPassives(P,1)", "SelectPassives(P,2)");
		Assert.Equal(MergeStatus.NeedsDecision, result.Status);
	}

	[Fact]
	public void Set_ModWithoutTheList_RemovesEverything()
	{
		var result = Set("A;B", null, "A;B;C");
		Assert.Equal(new[] { "C" }, result.Items);
		Assert.Equal(2, result.Removed.Count);
	}

	[Fact]
	public void SplitList_KeepsSeparatorsInsideParentheses()
	{
		Assert.Equal(new[] { "IF(A;B):X()", "Y" }, MergeTextUtils.SplitList(" IF(A;B):X() ;; Y ;"));
		Assert.Empty(MergeTextUtils.SplitList(""));
		Assert.Empty(MergeTextUtils.SplitList(null));
	}

	[Fact]
	public void TryParseFunction_ReadsTopLevelArguments()
	{
		Assert.True(MergeTextUtils.TryParseFunction("SelectSpells(abc, 2, Max(1,2))", out var name, out var args));
		Assert.Equal("SelectSpells", name);
		Assert.Equal(new[] { "abc", "2", "Max(1,2)" }, args);
		Assert.False(MergeTextUtils.TryParseFunction("Shout_Rage", out _, out _));
	}

	[Fact]
	public void GetClashKey_UsesPerFunctionArguments()
	{
		var rule = new MergeListFieldRule { Name = "Boosts" };
		rule.FunctionClashKeys.Add(new MergeClashKeyRule { Function = "ActionResource", Args = new List<int> { 0, 2 } });
		Assert.Equal("ActionResource(Rage,0)", MergeTextUtils.GetClashKey("ActionResource(Rage,2,0)", rule));
		Assert.Null(MergeTextUtils.GetClashKey("Proficiency(LightArmor)", rule));
	}
}
