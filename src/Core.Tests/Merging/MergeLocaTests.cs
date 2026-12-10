using DivinityModManager.Models.Merging;

using Xunit;

using static DivinityModManager.Tests.Merging.MergeTestRecords;

namespace DivinityModManager.Tests.Merging;

public class MergeLocaTests
{
	private const string Handle = "h0123456789abcdef";

	[Fact]
	public void OneModChangesText_TakenWithVersionAboveAll()
	{
		var result = Merge(Loca(Handle, "Fire Bolt", "1"), A(Loca(Handle, "Firebolt", "2")), B(Loca(Handle, "Fire Bolt", "5")));

		Assert.Equal("Firebolt", result.Merged.GetValue("Text"));
		Assert.Equal("6", result.Merged.GetValue("Version"));
		Assert.Equal(MergeStatus.Unchanged, result.GetField("Version").Status);
		Assert.Equal(MergeStatus.AutoMerged, result.Status);
	}

	[Fact]
	public void DifferentTexts_NeedDecision()
	{
		var result = Merge(Loca(Handle, "Fire Bolt", "1"), A(Loca(Handle, "Flame Bolt", "1")), B(Loca(Handle, "Fire Dart", "1")));
		var text = result.GetField("Text");
		Assert.Equal(MergeStatus.NeedsDecision, text.Status);
		Assert.StartsWith("Mod A sets Text to Flame Bolt, Mod B to Fire Dart.", text.Explanation);
		Assert.Equal("2", result.Merged.GetValue("Version"));
		Assert.StartsWith("Mod A and Mod B both change the text of handle", result.Explanation);
	}

	[Fact]
	public void MissingVersions_StartAtOne()
	{
		var result = Merge(null, A(Loca(Handle, "One", null)), B(Loca(Handle, "Two", null)));
		Assert.Equal("1", result.Merged.GetValue("Version"));
		Assert.Equal(MergeStatus.NeedsDecision, result.GetField("Text").Status);
	}

	[Fact]
	public void VersionIsCappedAtTheEngineMaximum()
	{
		var result = Merge(null, A(Loca(Handle, "One", "65535")), B(Loca(Handle, "Two", "3")));
		Assert.Equal("65535", result.Merged.GetValue("Version"));
	}
}
