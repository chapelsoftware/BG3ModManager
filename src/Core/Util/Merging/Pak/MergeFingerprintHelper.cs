using DivinityModManager.Models.Merging;

using LSLib.LS;

using System.IO.Hashing;
using System.Text;

namespace DivinityModManager.Util.Merging.Pak;

/// <summary>
/// Fingerprints of the merge patch's input files, for the patch manifest and staleness checks.
/// </summary>
public static class MergeFingerprintHelper
{
	/// <summary>
	/// The size and modified time of a file, and optionally the xxHash64 of its contents.
	/// Returns a fingerprint with Size -1 if the file doesn't exist.
	/// </summary>
	public static MergeInputFingerprint GetFileFingerprint(string filePath, bool computeHash)
	{
		var result = new MergeInputFingerprint()
		{
			FilePath = filePath ?? "",
			Size = -1
		};

		try
		{
			var info = new FileInfo(filePath);
			if (info.Exists)
			{
				result.Size = info.Length;
				result.LastWriteTimeUtc = info.LastWriteTimeUtc;
				if (computeHash)
				{
					result.Hash = ComputeFileHash(filePath);
				}
			}
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error getting fingerprint for '{filePath}':\n{ex}");
		}
		return result;
	}

	/// <summary>
	/// Fingerprints of a mod pak and of the extra parts of a multi-part pak (Name_1.pak, Name_2.pak, ...).
	/// </summary>
	public static List<MergeInputFingerprint> GetModPakFingerprints(string pakPath, bool computeHash = true)
	{
		var results = new List<MergeInputFingerprint>
		{
			GetFileFingerprint(pakPath, computeHash)
		};

		for (var part = 1; ; part++)
		{
			var partPath = Package.MakePartFilename(pakPath, part);
			if (!File.Exists(partPath))
			{
				break;
			}
			results.Add(GetFileFingerprint(partPath, computeHash));
		}
		return results;
	}

	/// <summary>
	/// Fingerprints (size and modified time only) of the base game paks BaseGameMergeSources reads.
	/// </summary>
	public static List<MergeInputFingerprint> GetBaseGameFingerprints(string gameDataPath)
	{
		return BaseGameMergeSources.GetBaseGamePaks(gameDataPath).Select(x => GetFileFingerprint(x, false)).ToList();
	}

	/// <summary>
	/// One xxHash64 (16 hex digits) over a list of fingerprints, in the given order.
	/// </summary>
	public static string Combine(IEnumerable<MergeInputFingerprint> fingerprints)
	{
		var hash = new XxHash64();
		foreach (var f in fingerprints)
		{
			var line = $"{f.FilePath}|{f.Size}|{f.LastWriteTimeUtc.Ticks}|{f.Hash}\n";
			hash.Append(Encoding.UTF8.GetBytes(line));
		}
		return Convert.ToHexString(hash.GetCurrentHash()).ToLowerInvariant();
	}

	/// <summary>
	/// The xxHash64 of a file's contents, as 16 lowercase hex digits.
	/// </summary>
	public static string ComputeFileHash(string filePath)
	{
		var hash = new XxHash64();
		using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 1024, FileOptions.SequentialScan))
		{
			hash.Append(stream);
		}
		return Convert.ToHexString(hash.GetCurrentHash()).ToLowerInvariant();
	}
}
