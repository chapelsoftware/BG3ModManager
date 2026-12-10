using DivinityModManager.Models.Merging;

namespace DivinityModManager.Tests.Merging;

/// <summary>
/// An in-memory IMergeFileSource for tests. Counts reads so tests can check what was loaded.
/// </summary>
public class TestFileSource : IMergeFileSource
{
	public string ModUUID { get; set; }
	public string ModName { get; set; }
	public Dictionary<string, string> Files { get; set; }
	public Dictionary<string, int> ReadCounts { get; set; }

	public IEnumerable<string> GetPaths() => Files.Keys;

	public string ReadText(string path)
	{
		ReadCounts[path] = ReadCounts.TryGetValue(path, out var count) ? count + 1 : 1;
		return Files.TryGetValue(path, out var text) ? text : null;
	}

	public TestFileSource Add(string path, string text)
	{
		Files[path] = text;
		return this;
	}

	public static TestFileSource Mod(string name) => new TestFileSource { ModUUID = name + "-uuid", ModName = name };

	public static TestFileSource BaseGame(string name) => new TestFileSource { ModUUID = MergeRecordLayer.BaseGameUUID, ModName = name };

	public override string ToString() => $"[TestFileSource] ModName({ModName})";

	public TestFileSource()
	{
		ModUUID = "";
		ModName = "";
		Files = new Dictionary<string, string>();
		ReadCounts = new Dictionary<string, int>();
	}
}
