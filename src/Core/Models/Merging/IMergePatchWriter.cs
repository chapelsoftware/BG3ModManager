namespace DivinityModManager.Models.Merging;

/// <summary>
/// Writes the merge patch pak. The implementation uses LSLib.
/// </summary>
public interface IMergePatchWriter
{
	/// <summary>
	/// Writes a pak containing the given files (path inside the pak -> text content), replacing pakPath atomically.
	/// Files whose path ends in ".loca.xml" are converted to binary .loca, dropping the ".xml",
	/// and files whose path ends in ".lsf.lsx" are converted to binary .lsf, dropping the ".lsx" (used for RootTemplates).
	/// The same input must produce a byte-identical pak.
	/// </summary>
	void Write(string pakPath, IReadOnlyDictionary<string, string> files);
}
