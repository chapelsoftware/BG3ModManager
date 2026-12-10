using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Compares the mods a merge patch was built from with a local load order, e.g. when importing a patch another player exported.
/// The base game input is left out: its fingerprint depends on file times, which differ between machines.
/// </summary>
public static class MergePatchManifestMatcher
{
	/// <param name="manifest">The patch's manifest.</param>
	/// <param name="localOrder">The local effective load order without the patch.</param>
	public static MergePatchManifestComparison Compare(MergePatchManifest manifest, IReadOnlyList<MergePatchInput> localOrder)
	{
		var result = new MergePatchManifestComparison();
		var expected = manifest.Inputs.Where(x => x != null && x.ModUUID != MergeRecordLayer.BaseGameUUID).ToList();
		var local = localOrder.Where(x => x.ModUUID != MergeRecordLayer.BaseGameUUID).ToList();
		var localByUUID = new Dictionary<string, MergePatchInput>(StringComparer.OrdinalIgnoreCase);
		foreach (var mod in local)
		{
			localByUUID.TryAdd(mod.ModUUID, mod);
		}
		var expectedUUIDs = new HashSet<string>(expected.Select(x => x.ModUUID), StringComparer.OrdinalIgnoreCase);

		foreach (var mod in expected)
		{
			if (localByUUID.TryGetValue(mod.ModUUID, out var localMod))
			{
				if (localMod.Version64 != mod.Version64)
				{
					result.VersionMismatches.Add(new MergePatchVersionMismatch { Expected = mod, Local = localMod });
				}
			}
			else
			{
				result.Missing.Add(mod);
			}
		}

		result.Extra.AddRange(local.Where(x => !expectedUUIDs.Contains(x.ModUUID)));

		var expectedCommon = expected.Where(x => localByUUID.ContainsKey(x.ModUUID)).Select(x => x.ModUUID).ToList();
		var localCommon = local.Where(x => expectedUUIDs.Contains(x.ModUUID)).Select(x => x.ModUUID).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		result.OrderDiffers = !expectedCommon.SequenceEqual(localCommon, StringComparer.OrdinalIgnoreCase);

		return result;
	}

	/// <summary>
	/// A plain-language description of the differences, one line each, for warnings.
	/// </summary>
	public static List<string> GetSummaryLines(MergePatchManifestComparison comparison)
	{
		var lines = new List<string>();
		foreach (var mod in comparison.Missing)
		{
			lines.Add($"Missing: {mod.ModName}");
		}
		foreach (var mismatch in comparison.VersionMismatches)
		{
			lines.Add($"Different version: {mismatch.Expected.ModName} (patch built with {MergePatchLayout.FormatVersion(mismatch.Expected.Version64)}, you have {MergePatchLayout.FormatVersion(mismatch.Local.Version64)})");
		}
		foreach (var mod in comparison.Extra)
		{
			lines.Add($"Not in the patch's load order: {mod.ModName}");
		}
		if (comparison.OrderDiffers)
		{
			lines.Add("The mods are in a different order.");
		}
		return lines;
	}
}
