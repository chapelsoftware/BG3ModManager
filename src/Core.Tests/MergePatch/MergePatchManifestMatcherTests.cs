using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergePatchManifestMatcherTests
{
	private static MergePatchManifestMod Mod(string name, ulong version = 1, bool contributes = true)
	{
		return new MergePatchManifestMod { UUID = name + "-uuid", Name = name, Version = version, Contributes = contributes };
	}

	private static MergePatchManifest Manifest(params MergePatchManifestMod[] mods)
	{
		return new MergePatchManifest { Mods = mods.ToList() };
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
		Assert.Equal("B", Assert.Single(result.Missing).Name);
		Assert.Equal("D", Assert.Single(result.Extra).Name);
		var mismatch = Assert.Single(result.VersionMismatches);
		Assert.Equal(5ul, mismatch.Expected.Version);
		Assert.Equal(6ul, mismatch.Local.Version);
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
	public void ContributorsOnly_IgnoresOtherMods()
	{
		var manifest = Manifest(Mod("A"), Mod("X", contributes: false), Mod("B"));
		var result = MergePatchManifestMatcher.Compare(manifest, new[] { Mod("A"), Mod("B"), Mod("Y") }, true);
		Assert.True(result.IsMatch);
		Assert.False(MergePatchManifestMatcher.Compare(manifest, new[] { Mod("A"), Mod("B"), Mod("Y") }).IsMatch);
	}

	[Fact]
	public void FormatVersion()
	{
		Assert.Equal("1.0.0.0", MergePatchManifestMatcher.FormatVersion(MergePatchIdentity.InitialVersion));
		Assert.Equal("1.0.0.1", MergePatchManifestMatcher.FormatVersion(MergePatchIdentity.GetNextVersion(MergePatchIdentity.InitialVersion)));
		Assert.Equal(MergePatchIdentity.InitialVersion, MergePatchIdentity.GetNextVersion(0));
	}
}
