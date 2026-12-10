using DivinityModManager.Models.Merging;

using LSLib.LS;

namespace DivinityModManager.Util.Merging.Pak;

/// <summary>
/// One base game layer (a base module such as Shared or GustavX, or the localization files), over pak entries already resolved
/// by BaseGameMergeSources. The entries stay readable until the BaseGameMergeSources that made the source is disposed.
/// </summary>
public class BaseGameMergeFileSource : IMergeFileSource
{
	private readonly Dictionary<string, PackagedFileInfo> _files;
	private readonly List<string> _paths;

	public string ModUUID { get; set; }
	public string ModName { get; set; }

	/// <summary>
	/// The base module folder (e.g. "GustavX"), or empty for the localization layer.
	/// </summary>
	public string Folder { get; set; }

	public IEnumerable<string> GetPaths() => _paths;

	public string ReadText(string path)
	{
		if (_files.TryGetValue(MergePakFileReader.NormalizePath(path), out var file))
		{
			return MergePakFileReader.ReadText(file);
		}
		return null;
	}

	/// <summary>
	/// The pak each file is read from, for diagnostics.
	/// </summary>
	public string GetPakPath(string path)
	{
		if (_files.TryGetValue(MergePakFileReader.NormalizePath(path), out var file))
		{
			return file.Package?.PackagePath;
		}
		return null;
	}

	public override string ToString() => $"[BaseGameMergeFileSource] ModName({ModName}) Folder({Folder}) Files({_paths.Count})";

	public BaseGameMergeFileSource(string name, string folder, IEnumerable<PackagedFileInfo> files)
	{
		ModUUID = MergeRecordLayer.BaseGameUUID;
		ModName = name ?? "";
		Folder = folder ?? "";
		_files = new Dictionary<string, PackagedFileInfo>(StringComparer.OrdinalIgnoreCase);
		_paths = new List<string>();
		foreach (var file in files)
		{
			if (_files.TryAdd(file.Name, file))
			{
				_paths.Add(file.Name);
			}
		}
	}
}
