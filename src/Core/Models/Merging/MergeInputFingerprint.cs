namespace DivinityModManager.Models.Merging;

/// <summary>
/// Identifies one input file of the merge patch (a mod pak or base game pak), so a changed input marks the patch as out of date.
/// </summary>
public class MergeInputFingerprint
{
	public string FilePath { get; set; }
	public long Size { get; set; }
	public DateTime LastWriteTimeUtc { get; set; }

	/// <summary>
	/// The xxHash64 of the file contents as 16 lowercase hex digits, or empty if it wasn't computed.
	/// </summary>
	public string Hash { get; set; }

	/// <summary>
	/// True if the file still has the same size and modified time (and the same hash, if both have one).
	/// </summary>
	public bool Matches(MergeInputFingerprint other)
	{
		if (other == null)
		{
			return false;
		}
		if (Size != other.Size || LastWriteTimeUtc != other.LastWriteTimeUtc)
		{
			return false;
		}
		if (!String.IsNullOrEmpty(Hash) && !String.IsNullOrEmpty(other.Hash))
		{
			return Hash == other.Hash;
		}
		return true;
	}

	public override string ToString() => $"[MergeInputFingerprint] FilePath({FilePath}) Size({Size}) LastWriteTimeUtc({LastWriteTimeUtc:o}) Hash({Hash})";

	public MergeInputFingerprint()
	{
		FilePath = "";
		Hash = "";
	}
}
