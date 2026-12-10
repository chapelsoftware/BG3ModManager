namespace DivinityModManager.Models.Merging;

/// <summary>
/// One mergeable piece of game data from one mod (or the base game): a stats entry, an LSX node or a loca string.
/// Plain data with no LSLib types, so merging can be tested on any platform.
/// </summary>
public class MergeRecord
{
	public MergeRecordKind Kind { get; set; }

	/// <summary>
	/// Unique within Kind. Stats: the entry name. LSX: the UUID. Loca: the contentuid.
	/// </summary>
	public string Key { get; set; }

	/// <summary>
	/// Stats: the entry type (e.g. "SpellData"). LSX: the node id (e.g. "Progression"). Loca: empty.
	/// </summary>
	public string Type { get; set; }

	/// <summary>
	/// The file the record came from, as a path inside the pak. Used to name the patch's output files.
	/// </summary>
	public string SourcePath { get; set; }

	/// <summary>
	/// LSX: the region id (e.g. "Progressions"). Empty for stats and loca.
	/// </summary>
	public string Region { get; set; }

	/// <summary>
	/// Stats: the entry's using "Parent", or empty. Empty for LSX and loca.
	/// </summary>
	public string Using { get; set; }

	/// <summary>
	/// The record's fields, in file order.
	/// </summary>
	public List<MergeField> Fields { get; set; }

	/// <summary>
	/// LSX child nodes, in file order. Empty for stats and loca.
	/// </summary>
	public List<MergeChildNode> Children { get; set; }

	/// <summary>
	/// The record identity used across mods: kind plus key.
	/// </summary>
	public string Id => $"{Kind}:{Key}";

	public MergeField GetField(string name) => Fields.FirstOrDefault(x => x.Name == name);

	public string GetValue(string name) => GetField(name)?.Value;

	public MergeRecord Clone()
	{
		return new MergeRecord
		{
			Kind = Kind,
			Key = Key,
			Type = Type,
			SourcePath = SourcePath,
			Region = Region,
			Using = Using,
			Fields = Fields.Select(x => x.Clone()).ToList(),
			Children = Children.Select(x => x.Clone()).ToList()
		};
	}

	public override string ToString() => $"[MergeRecord] Kind({Kind}) Key({Key}) Type({Type}) SourcePath({SourcePath})";

	public MergeRecord()
	{
		Key = "";
		Type = "";
		SourcePath = "";
		Region = "";
		Using = "";
		Fields = new List<MergeField>();
		Children = new List<MergeChildNode>();
	}
}
