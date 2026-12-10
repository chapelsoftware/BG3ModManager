using DivinityModManager.Models.Merging;

using System.Security.Cryptography;
using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The hashes the merge patch uses to tell when it's out of date and when its content changed.
/// All of them are the first 16 hex digits of a SHA-256, so they're stable across platforms and runs.
/// </summary>
public static class MergePatchFingerprint
{
	private static string Hash(StringBuilder sb)
	{
		var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
		return Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();
	}

	private static void AppendValue(StringBuilder sb, string value)
	{
		// Length-prefixed so different splits of the same characters never hash alike, and null differs from empty
		if (value == null)
		{
			sb.Append("-1:");
		}
		else
		{
			sb.Append(value.Length).Append(':').Append(value);
		}
		sb.Append('\n');
	}

	private static void AppendPaks(StringBuilder sb, IEnumerable<MergeInputFingerprint> paks)
	{
		foreach (var pak in paks)
		{
			AppendValue(sb, Path.GetFileName(pak.FilePath ?? ""));
			AppendValue(sb, pak.Size.ToString());
			AppendValue(sb, pak.LastWriteTimeUtc.Ticks.ToString());
		}
	}

	/// <summary>
	/// The fingerprint of a mod's pak files (file name, size and modified time), for the manifest's per-input Fingerprint.
	/// </summary>
	public static string GetPakFingerprint(IEnumerable<MergeInputFingerprint> paks)
	{
		var sb = new StringBuilder();
		AppendPaks(sb, paks);
		return Hash(sb);
	}

	/// <summary>
	/// The fingerprint of everything a patch is built from: the effective load order (UUID, version, and each pak's file name,
	/// size and modified time, in order), the base game fingerprint, the merge rules version, the saved decisions and the generator version.
	/// Pak hashes are left out so this stays cheap enough to recompute on every load order change.
	/// </summary>
	public static string GetInputFingerprint(IEnumerable<MergePatchSourceMod> order, string baseGameFingerprint, string rulesVersion, string decisionsFingerprint, string generatorVersion)
	{
		var sb = new StringBuilder();
		AppendValue(sb, "BG3MM_MergePatch:1");
		AppendValue(sb, generatorVersion ?? "");
		AppendValue(sb, baseGameFingerprint ?? "");
		AppendValue(sb, rulesVersion ?? "");
		AppendValue(sb, decisionsFingerprint ?? "");
		foreach (var mod in order)
		{
			AppendValue(sb, mod.UUID);
			AppendValue(sb, mod.Version64.ToString());
			AppendPaks(sb, mod.PakFingerprints);
			AppendValue(sb, "|");
		}
		return Hash(sb);
	}

	/// <summary>
	/// The fingerprint of a set of saved decisions, independent of the order they're listed in and of when they were made.
	/// </summary>
	public static string GetDecisionsFingerprint(IEnumerable<MergeDecision> decisions)
	{
		var sb = new StringBuilder();
		foreach (var decision in decisions.OrderBy(x => x.RecordId, StringComparer.Ordinal).ThenBy(x => x.FieldName, StringComparer.Ordinal))
		{
			AppendValue(sb, decision.RecordId);
			AppendValue(sb, decision.FieldName);
			AppendValue(sb, decision.ChosenModUUID);
			AppendValue(sb, decision.CustomValue);
			AppendValue(sb, decision.ContenderFingerprint);
		}
		return Hash(sb);
	}

	/// <summary>
	/// The fingerprint of the patch's content: its files (path -> text) except the given ones (meta.lsx, the manifest and
	/// build info, which carry the version), plus its dependencies. Independent of the order the files are listed in.
	/// </summary>
	public static string GetContentHash(IReadOnlyDictionary<string, string> files, IEnumerable<string> excludedPaths, IEnumerable<MergePatchDependency> dependencies)
	{
		var excluded = new HashSet<string>(excludedPaths, StringComparer.OrdinalIgnoreCase);
		var sb = new StringBuilder();
		foreach (var kvp in files.Where(x => !excluded.Contains(x.Key)).OrderBy(x => x.Key, StringComparer.Ordinal))
		{
			AppendValue(sb, kvp.Key);
			AppendValue(sb, kvp.Value);
		}
		AppendValue(sb, "Dependencies");
		foreach (var dependency in dependencies)
		{
			AppendValue(sb, dependency.UUID);
			AppendValue(sb, dependency.Version64.ToString());
		}
		return Hash(sb);
	}
}
