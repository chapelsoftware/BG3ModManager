using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergePatchManifestMatcherTests
{
	private static MergePatchInput Mod(string name, long version = 1)
	{
		return new MergePatchInput { ModUUID = name + "-uuid", ModName = name, Version64 = version };
	}

	private static MergePatchManifest Manifest(params MergePatchInput[] mods)
	{
		return new MergePatchManifest { Inputs = mods.ToList() };
	}

	[Fact]
	public void SameMods_Match()
	{
		var result = MergePatchManifestMatcher.Compare(Manifest(Mod("A"), Mod("B")), new[] { Mod("A"), Mod("B") });
		Assert.True(result.IsMatch);
		Assert.Empty(MergePatchManifestMatcher.GetSummaryLines(result));
	}

	[Fact]
	public void MissingExtraAndVersion()
	{
		var result = MergePatchManifestMatcher.Compare(Manifest(Mod("A"), Mod("B"), Mod("C", 5)), new[] { Mod("A"), Mod("C", 6), Mod("D") });
		Assert.False(result.IsMatch);
		Assert.Equal("B", Assert.Single(result.Missing).ModName);
		Assert.Equal("D", Assert.Single(result.Extra).ModName);
		var mismatch = Assert.Single(result.VersionMismatches);
		Assert.Equal(5L, mismatch.Expected.Version64);
		Assert.Equal(6L, mismatch.Local.Version64);
		Assert.False(result.OrderDiffers);
		Assert.Equal(3, MergePatchManifestMatcher.GetSummaryLines(result).Count);
	}

	[Fact]
	public void DifferentOrder()
	{
		var result = MergePatchManifestMatcher.Compare(Manifest(Mod("A"), Mod("B")), new[] { Mod("B"), Mod("A") });
		Assert.True(result.OrderDiffers);
		Assert.False(result.IsMatch);
	}

	[Fact]
	public void BaseGameInputIgnored()
	{
		var baseGame = new MergePatchInput { ModUUID = MergeRecordLayer.BaseGameUUID, ModName = "Base Game", Fingerprint = "x" };
		Assert.True(MergePatchManifestMatcher.Compare(Manifest(baseGame, Mod("A")), new[] { Mod("A") }).IsMatch);
	}

	[Fact]
	public void FormatVersion()
	{
		Assert.Equal("1.0.0.0", MergePatchLayout.FormatVersion(MergePatchLayout.InitialVersion));
		Assert.Equal("1.0.0.1", MergePatchLayout.FormatVersion(MergePatchLayout.GetNextVersion(MergePatchLayout.InitialVersion)));
		Assert.Equal(MergePatchLayout.InitialVersion, MergePatchLayout.GetNextVersion(0));
		Assert.Equal("BG3MM_MergedPatch_1234abcd", MergePatchLayout.GetFolder("1234abcd-0000-1111-2222-333344445555"));
		Assert.True(MergePatchLayout.IsManifestPath("Mods/BG3MM_MergedPatch_1234abcd/BG3MM_MergePatch.json"));
		Assert.False(MergePatchLayout.IsManifestPath("Mods/A/B/BG3MM_MergePatch.json"));
	}
}
