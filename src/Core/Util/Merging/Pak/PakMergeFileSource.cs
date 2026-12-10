using DivinityModManager.Models.Merging;

using LSLib.LS;

namespace DivinityModManager.Util.Merging.Pak;

/// <summary>
/// The files of one mod pak, read with LSLib. The pak is opened on first use and stays open (memory-mapped, no file contents are kept)
/// until the source is disposed. Multi-part paks (Name_1.pak, ...) are opened by LSLib's PackageReader.
/// </summary>
public class PakMergeFileSource : IMergeFileSource, IDisposable
{
	private readonly object _lock = new object();
	private Package _package;
	private Dictionary<string, PackagedFileInfo> _files;
	private List<string> _paths;
	private bool _isDisposed;

	public string ModUUID { get; set; }
	public string ModName { get; set; }
	public string PakPath { get; set; }

	public IEnumerable<string> GetPaths()
	{
		EnsureOpen();
		return _paths;
	}

	public string ReadText(string path)
	{
		EnsureOpen();
		if (_files.TryGetValue(MergePakFileReader.NormalizePath(path), out var file))
		{
			return MergePakFileReader.ReadText(file);
		}
		return null;
	}

	private void EnsureOpen()
	{
		lock (_lock)
		{
			ObjectDisposedException.ThrowIf(_isDisposed, this);
			if (_files != null)
			{
				return;
			}

			_files = new Dictionary<string, PackagedFileInfo>(StringComparer.OrdinalIgnoreCase);
			_paths = new List<string>();
			try
			{
				var pr = new PackageReader();
				_package = pr.Read(PakPath);
				foreach (var file in _package.Files)
				{
					// The same rule as LSLib's VFS for entries of equal priority: the first one wins.
					if (!file.IsDeletion() && _files.TryAdd(file.Name, file))
					{
						_paths.Add(file.Name);
					}
				}
			}
			catch (Exception ex)
			{
				DivinityApp.Log($"Error reading mod pak '{PakPath}':\n{ex}");
			}
		}
	}

	public void Dispose()
	{
		lock (_lock)
		{
			if (!_isDisposed)
			{
				_package?.Dispose();
				_package = null;
				_files = null;
				_paths = null;
				_isDisposed = true;
			}
		}
		GC.SuppressFinalize(this);
	}

	public override string ToString() => $"[PakMergeFileSource] ModName({ModName}) ModUUID({ModUUID}) PakPath({PakPath})";

	public PakMergeFileSource(string pakPath, string modUUID, string modName)
	{
		PakPath = pakPath;
		ModUUID = modUUID ?? "";
		ModName = modName ?? "";
	}
}
