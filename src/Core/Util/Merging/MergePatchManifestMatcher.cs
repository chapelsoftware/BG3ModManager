using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Compares the mods a merge patch was built from with a local load order, e.g. when importing a patch another player exported.
/// </summary>
public static class MergePatchManifestMatcher
{
	/// <param name="manifest">The patch's manifest.</param>
	/// <param name="localOrder">The local effective load order without the patch.</param>
	/// <param name="contributorsOnly">Only compare the mods the patch has records from. Other mods don't change the patch's content,
	/// but the game still wants every player to have the same mods.</param>
	public static MergePatchManifestComparison Compare(MergePatchManifest manifest, IReadOnlyList<MergePatchManifestMod> localOrder, bool contributorsOnly = false)
	{
		var result = new MergePatchManifestComparison();
		var expected = (contributorsOnly ? manifest.ContributingMods : manifest.Mods).ToList();
		var localByUUID = new Dictionary<string, MergePatchManifestMod>(StringComparer.OrdinalIgnoreCase);
		foreach (var mod in localOrder)
		{
			localByUUID.TryAdd(mod.UUID, mod);
		}
		var expectedUUIDs = new HashSet<string>(expected.Select(x => x.UUID), StringComparer.OrdinalIgnoreCase);

		foreach (var mod in expected)
		{
			if (localByUUID.TryGetValue(mod.UUID, out var local))
			{
				if (local.Version != mod.Version)
				{
					result.VersionMismatches.Add(new MergePatchVersionMismatch { Expected = mod, Local = local });
				}
			}
			else
			{
				result.Missing.Add(mod);
			}
		}

		if (!contributorsOnly)
		{
			result.Extra.AddRange(localOrder.Where(x => !expectedUUIDs.Contains(x.UUID)));
		}

		var expectedCommon = expected.Where(x => localByUUID.ContainsKey(x.UUID)).Select(x => x.UUID).ToList();
		var localCommon = localOrder.Where(x => expectedUUIDs.Contains(x.UUID)).Select(x => x.UUID).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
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
			lines.Add($"Missing: {mod.Name}");
		}
		foreach (var mismatch in comparison.VersionMismatches)
		{
			lines.Add($"Different version: {mismatch.Expected.Name} (patch built with {FormatVersion(mismatch.Expected.Version)}, you have {FormatVersion(mismatch.Local.Version)})");
		}
		foreach (var mod in comparison.Extra)
		{
			lines.Add($"Not in the patch's load order: {mod.Name}");
		}
		if (comparison.OrderDiffers)
		{
			lines.Add("The mods are in a different order.");
		}
		return lines;
	}

	/// <summary>
	/// Formats a Version64 as major.minor.revision.build.
	/// </summary>
	public static string FormatVersion(ulong version)
	{
		return $"{version >> 55}.{(version >> 47) & 0xFF}.{(version >> 31) & 0xFFFF}.{version & 0x7FFFFFFFUL}";
	}
}
