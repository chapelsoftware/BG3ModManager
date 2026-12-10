namespace DivinityModManager.Models.Merging;

/// <summary>
/// The files of one mod (or base game pak) that the merge patch reads.
/// The pak-backed implementation uses LSLib; tests use an in-memory one.
/// </summary>
public interface IMergeFileSource
{
	/// <summary>
	/// The mod UUID, or MergeRecordLayer.BaseGameUUID for base game paks.
	/// </summary>
	string ModUUID { get; }
	string ModName { get; }

	/// <summary>
	/// The paths of the files in the source, as stored in the pak.
	/// </summary>
	IEnumerable<string> GetPaths();

	/// <summary>
	/// Reads a file as text: .txt and .lsx as-is, .lsf converted to LSX XML, .loca converted to loca XML.
	/// Returns null if the file doesn't exist or can't be converted.
	/// </summary>
	string ReadText(string path);
}
