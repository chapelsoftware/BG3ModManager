using DivinityModManager.Models.Merging;

using LSLib.LS;
using LSLib.LS.Enums;

namespace DivinityModManager.Util.Merging.Pak;

/// <summary>
/// The base game data the merge patch reads, as one IMergeFileSource per base module in load order, plus a last layer for localization.
/// <para>The game's paks are attached to an LSLib VFS the same way DivinityModDataLoader.LoadBuiltinModsAsync does it, so a file that
/// is in more than one pak (e.g. a hotfix pak replacing a file from Gustav.pak) resolves like VFS.AddFile: the higher header priority wins,
/// and for equal priorities the first pak attached wins.</para>
/// <para>Only the files the merge reads are exposed (see MergePakFileReader.IsMergeDataPath). The paks stay open (memory-mapped)
/// until this object is disposed; the sources it returns can't be read after that.</para>
/// </summary>
public class BaseGameMergeSources : IDisposable
{
	private static readonly ResourceLoadParameters _loadParams = ResourceLoadParameters.FromGameVersion(Game.BaldursGate3);

	private static readonly EnumerationOptions _flatEnumerationOptions = new EnumerationOptions()
	{
		RecurseSubdirectories = false,
		IgnoreInaccessible = true,
		MatchCasing = MatchCasing.CaseInsensitive
	};

	private static readonly EnumerationOptions _localizationEnumerationOptions = new EnumerationOptions()
	{
		RecurseSubdirectories = true,
		IgnoreInaccessible = true,
		MaxRecursionDepth = 3,
		MatchCasing = MatchCasing.CaseInsensitive
	};

	/// <summary>
	/// Modules the engine always loads first. They aren't listed as dependencies in any meta.lsx.
	/// </summary>
	public static readonly string[] ImplicitModules = ["Shared", "SharedDev"];

	/// <summary>
	/// The order used if the base modules' meta.lsx files can't be read. Matches the dependencies as of Patch 8.
	/// </summary>
	public static readonly string[] DefaultModuleOrder = ["Shared", "SharedDev", "Gustav", "GustavDev", "GustavX"];
	public static readonly string[] DefaultHonourModuleOrder = ["Shared", "SharedDev", "Gustav", "GustavDev", "GustavX", "Honour", "HonourX"];

	private readonly object _lock = new object();
	private VFS _vfs;
	private List<BaseGameMergeFileSource> _sources;
	private bool _isDisposed;

	/// <summary>
	/// The game's Data folder (DivinityModManagerSettings.GameDataPath).
	/// </summary>
	public string GameDataPath { get; set; }

	/// <summary>
	/// Load the Honour mode modules (Honour, HonourX) on top of the main campaign.
	/// </summary>
	public bool HonourMode { get; set; }

	/// <summary>
	/// The localization folder to read, i.e. Localization/&lt;Language&gt;.
	/// </summary>
	public string Language { get; set; }

	/// <summary>
	/// The base module folders in load order, once the sources are loaded. Includes modules with no files the merge reads.
	/// </summary>
	public List<string> ModuleOrder { get; private set; }

	/// <summary>
	/// The paks that were attached, in the order they were attached.
	/// </summary>
	public List<string> PakPaths { get; private set; }

	/// <summary>
	/// The base game layers in load order: one per base module with merge data, then the localization layer (if it has files).
	/// All of them use MergeRecordLayer.BaseGameUUID as ModUUID. Loads the paks' file tables on first use.
	/// </summary>
	public IReadOnlyList<BaseGameMergeFileSource> GetSources()
	{
		lock (_lock)
		{
			ObjectDisposedException.ThrowIf(_isDisposed, this);
			_sources ??= LoadSources();
			return _sources;
		}
	}

	/// <summary>
	/// All base game layers as one source, with the files in layer order. Paths never repeat across layers
	/// (each layer has its own Public/&lt;Folder&gt;), so this is equivalent to the list from GetSources.
	/// </summary>
	public BaseGameMergeFileSource CreateCombinedSource()
	{
		var sources = GetSources();
		var files = new List<PackagedFileInfo>();
		foreach (var source in sources)
		{
			foreach (var path in source.GetPaths())
			{
				var file = _vfs.FindVFSFile(path);
				if (file != null)
				{
					files.Add(file);
				}
			}
		}
		return new BaseGameMergeFileSource("Base Game", "", files);
	}

	/// <summary>
	/// The paks the game loads data from, in the order they're attached: Data/*.pak, then Data/Localization/**/*.pak,
	/// leaving out the asset paks and extra parts of multi-part paks, as LSLib's VFS.AttachGameDirectory does.
	/// </summary>
	public static List<string> GetBaseGamePaks(string gameDataPath)
	{
		var results = new List<string>();
		if (String.IsNullOrEmpty(gameDataPath) || !Directory.Exists(gameDataPath))
		{
			return results;
		}

		results.AddRange(GetPaksInDirectory(gameDataPath, _flatEnumerationOptions));
		results.AddRange(GetPaksInDirectory(Path.Join(gameDataPath, "Localization"), _localizationEnumerationOptions));
		return results;
	}

	private static IEnumerable<string> GetPaksInDirectory(string directoryPath, EnumerationOptions opts)
	{
		if (!Directory.Exists(directoryPath))
		{
			return [];
		}
		return Directory.GetFiles(directoryPath, "*.pak", opts).Where(x =>
		{
			var name = Path.GetFileName(x);
			return !VFS.PackageBlacklistBG3.Contains(name) && !ModPathVisitor.archivePartRe.IsMatch(name);
		}).Order(StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>
	/// A fingerprint of the base game paks (path, size and modified time), which changes when the game is updated.
	/// </summary>
	public static string GetFingerprint(string gameDataPath)
	{
		return MergeFingerprintHelper.Combine(MergeFingerprintHelper.GetBaseGameFingerprints(gameDataPath));
	}

	private List<BaseGameMergeFileSource> LoadSources()
	{
		var sources = new List<BaseGameMergeFileSource>();
		PakPaths = GetBaseGamePaks(GameDataPath);
		ModuleOrder = new List<string>();

		if (PakPaths.Count == 0)
		{
			DivinityApp.Log($"No base game paks found in '{GameDataPath}'.");
			return sources;
		}

		var currentTime = DateTime.Now;

		_vfs = new VFS();
		foreach (var pakPath in PakPaths)
		{
			try
			{
				_vfs.AttachPackage(pakPath);
			}
			catch (Exception ex)
			{
				DivinityApp.Log($"Error reading base game pak '{pakPath}':\n{ex}");
			}
		}
		_vfs.FinishBuild();

		ModuleOrder = GetModuleOrder();

		foreach (var folder in ModuleOrder)
		{
			var paths = _vfs.EnumerateFiles($"{ModPathVisitor.PublicPath}/{folder}", true).Where(x => MergePakFileReader.IsMergeDataPath(x, Language));
			var source = CreateSource(folder, folder, paths);
			if (source != null)
			{
				sources.Add(source);
			}
		}

		var locaPaths = _vfs.EnumerateFiles($"Localization/{Language}", true).Where(x => MergePakFileReader.IsMergeDataPath(x, Language));
		var locaSource = CreateSource($"Localization ({Language})", "", locaPaths);
		if (locaSource != null)
		{
			sources.Add(locaSource);
		}

		DivinityApp.Log($"Took {DateTime.Now - currentTime:s\\.ff} second(s) to load base game merge data ({String.Join(";", sources.Select(x => x.ModName))}).");
		return sources;
	}

	private BaseGameMergeFileSource CreateSource(string name, string folder, IEnumerable<string> paths)
	{
		var files = paths.Order(StringComparer.OrdinalIgnoreCase).Select(x => _vfs.FindVFSFile(x)).Where(x => x != null && !x.IsDeletion()).ToList();
		if (files.Count == 0)
		{
			return null;
		}
		return new BaseGameMergeFileSource(name, folder, files);
	}

	/// <summary>
	/// The implicit modules, then the campaign module (GustavX, or HonourX in Honour mode) after its dependencies,
	/// read recursively from each module's meta.lsx.
	/// </summary>
	private List<string> GetModuleOrder()
	{
		var campaign = HonourMode ? "HonourX" : "GustavX";
		if (!_vfs.FileExists(GetMetaPath(campaign)))
		{
			var fallback = HonourMode ? DefaultHonourModuleOrder : DefaultModuleOrder;
			DivinityApp.Log($"'{GetMetaPath(campaign)}' not found in the base game paks. Using the default module order ({String.Join(";", fallback)}).");
			return fallback.ToList();
		}

		var order = new List<string>();
		var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var folder in ImplicitModules)
		{
			AddModule(folder, order, visited);
		}
		AddModule(campaign, order, visited);
		return order;
	}

	private void AddModule(string folder, List<string> order, HashSet<string> visited)
	{
		if (!visited.Add(folder))
		{
			return;
		}
		foreach (var dependency in GetDependencyFolders(folder))
		{
			AddModule(dependency, order, visited);
		}
		order.Add(folder);
	}

	private static string GetMetaPath(string folder) => $"{ModPathVisitor.ModsPath}/{folder}/meta.lsx";

	private List<string> GetDependencyFolders(string folder)
	{
		var results = new List<string>();
		try
		{
			if (_vfs.TryOpen(GetMetaPath(folder), out var stream))
			{
				Resource resource;
				using (stream)
				{
					resource = ResourceUtils.LoadResource(stream, ResourceFormat.LSX, _loadParams);
				}
				if (resource.Regions.TryGetValue("Config", out var config))
				{
					var dependencies = FindNode(config, "Dependencies");
					if (dependencies != null && dependencies.Children.TryGetValue("ModuleShortDesc", out var modules))
					{
						foreach (var module in modules)
						{
							if (module.Attributes.TryGetValue("Folder", out var attribute) && !String.IsNullOrEmpty(attribute.Value?.ToString()))
							{
								results.Add(attribute.Value.ToString());
							}
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error reading '{GetMetaPath(folder)}':\n{ex}");
		}
		return results;
	}

	private static Node FindNode(Node node, string name)
	{
		if (node.Children.TryGetValue(name, out var nodes) && nodes.Count > 0)
		{
			return nodes[0];
		}
		foreach (var child in node.Children.Values.SelectMany(x => x))
		{
			var match = FindNode(child, name);
			if (match != null)
			{
				return match;
			}
		}
		return null;
	}

	public void Dispose()
	{
		lock (_lock)
		{
			if (!_isDisposed)
			{
				_vfs?.Dispose();
				_vfs = null;
				_sources = null;
				_isDisposed = true;
			}
		}
		GC.SuppressFinalize(this);
	}

	public override string ToString() => $"[BaseGameMergeSources] GameDataPath({GameDataPath}) HonourMode({HonourMode}) Language({Language})";

	public BaseGameMergeSources(string gameDataPath, bool honourMode = false, string language = "English")
	{
		GameDataPath = gameDataPath ?? "";
		HonourMode = honourMode;
		Language = String.IsNullOrEmpty(language) ? "English" : language;
		ModuleOrder = new List<string>();
		PakPaths = new List<string>();
	}
}
