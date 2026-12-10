using DivinityModManager.Models.Merging;

using System.Text.RegularExpressions;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Finds the files in a mod (or base game pak) that hold mergeable records, and reads their records.
/// </summary>
public static class MergeRecordExtractor
{
	private static readonly Regex StatsBlockFilePattern = new Regex(@"^Public/[^/]+/Stats/Generated/(Data/)?(?<file>TreasureTable|Equipment|ItemCombos)\.txt$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
	private static readonly Regex StatsPattern = new Regex(@"^Public/[^/]+/Stats/Generated/Data/[^/]+\.txt$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
	private static readonly Regex LsxPattern = new Regex(@"^Public/[^/]+/(?<table>Progressions|Lists|ClassDescriptions|Feats|ActionResourceDefinitions|Races|RootTemplates)/.+\.(lsx|lsf)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
	private static readonly Regex LocaPattern = new Regex(@"^Localization/English/.+\.(loca|xml)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>
	/// The order paths within one source are read in: case-insensitive, so Public/Shared comes before Public/SharedDev
	/// and Public/Gustav before Public/GustavDev and Public/GustavX, matching the base game's layer order.
	/// </summary>
	public static readonly IComparer<string> PathOrder = new PathComparer();

	private class PathComparer : IComparer<string>
	{
		public int Compare(string x, string y)
		{
			var result = StringComparer.OrdinalIgnoreCase.Compare(x, y);
			return result != 0 ? result : StringComparer.Ordinal.Compare(x, y);
		}
	}

	/// <summary>
	/// Uses forward slashes and removes any leading slash.
	/// </summary>
	public static string NormalizePath(string path)
	{
		if (String.IsNullOrEmpty(path))
		{
			return "";
		}
		return path.Replace('\\', '/').TrimStart('/');
	}

	/// <summary>
	/// The kind of record a file holds, or null if the merge patch doesn't read it.
	/// Lists, Progressions and the other table folders also hold files of other tables (e.g. GameColors.lsx,
	/// ProgressionDescriptions.lsx); those match here but produce no records.
	/// TreasureTable.txt, Equipment.txt and ItemCombos.txt are routed by file name, never read as ordinary stats.
	/// </summary>
	public static MergeRecordKind? GetKind(string path)
	{
		path = NormalizePath(path);
		var blockFile = StatsBlockFilePattern.Match(path);
		if (blockFile.Success)
		{
			switch (blockFile.Groups["file"].Value.ToLowerInvariant())
			{
				case "treasuretable":
					return MergeRecordKind.TreasureTable;
				case "equipment":
					return MergeRecordKind.Equipment;
				default:
					return MergeRecordKind.ItemCombo;
			}
		}
		if (StatsPattern.IsMatch(path))
		{
			return MergeRecordKind.StatsEntry;
		}
		if (LocaPattern.IsMatch(path))
		{
			return MergeRecordKind.LocaHandle;
		}
		var match = LsxPattern.Match(path);
		if (match.Success)
		{
			switch (match.Groups["table"].Value.ToLowerInvariant())
			{
				case "progressions":
					return MergeRecordKind.Progression;
				case "lists":
					return MergeRecordKind.List;
				case "classdescriptions":
					return MergeRecordKind.ClassDescription;
				case "feats":
					return MergeRecordKind.Feat;
				case "actionresourcedefinitions":
					return MergeRecordKind.ActionResource;
				case "races":
					return MergeRecordKind.Race;
				case "roottemplates":
					return MergeRecordKind.RootTemplate;
			}
		}
		return null;
	}

	public static bool IsRelevantPath(string path) => GetKind(path) != null;

	/// <summary>
	/// The source's relevant paths, as stored in the source, in PathOrder.
	/// </summary>
	public static List<string> GetRelevantPaths(IMergeFileSource source)
	{
		return source.GetPaths().Where(IsRelevantPath).Distinct().OrderBy(x => NormalizePath(x), PathOrder).ToList();
	}

	/// <summary>
	/// Parses one file's text by the reader its path calls for. SourcePath is set to the normalized path.
	/// </summary>
	/// <param name="idFilter">If set, only records whose Id it accepts are returned.</param>
	public static List<MergeRecord> ReadFile(string path, string text, Predicate<string> idFilter = null)
	{
		var kind = GetKind(path);
		if (kind == null || String.IsNullOrEmpty(text))
		{
			return new List<MergeRecord>();
		}
		var sourcePath = NormalizePath(path);
		List<MergeRecord> records;
		switch (kind.Value)
		{
			case MergeRecordKind.StatsEntry:
				records = StatsTxtReader.Read(text, sourcePath);
				break;
			case MergeRecordKind.TreasureTable:
				records = TreasureTableReader.Read(text, sourcePath);
				break;
			case MergeRecordKind.Equipment:
				records = EquipmentTxtReader.Read(text, sourcePath);
				break;
			case MergeRecordKind.ItemCombo:
				records = ItemCombosTxtReader.Read(text, sourcePath);
				break;
			case MergeRecordKind.LocaHandle:
				records = LocaRecordReader.Read(text, sourcePath);
				break;
			default:
				// The LSX reader filters while streaming, which matters for large RootTemplates files.
				return LsxRecordReader.Read(text, sourcePath, idFilter);
		}
		if (idFilter != null)
		{
			records.RemoveAll(x => !idFilter(x.Id));
		}
		return records;
	}

	/// <summary>
	/// Reads every record in the source, in file order.
	/// </summary>
	/// <param name="includeAdditive">Include Patch 8 MergedInto rows. They add to another list instead of
	/// replacing it, so they never conflict, and LayeredRecordStore leaves them out.</param>
	public static List<MergeRecord> Extract(IMergeFileSource source, bool includeAdditive = false)
	{
		var records = new List<MergeRecord>();
		foreach (var path in GetRelevantPaths(source))
		{
			var fileRecords = ReadFile(path, source.ReadText(path));
			records.AddRange(includeAdditive ? fileRecords : fileRecords.Where(x => !IsAdditive(x)));
		}
		return records;
	}

	/// <summary>
	/// True for a Patch 8 MergedInto row (lists and races): a row with its own UUID that adds to another row.
	/// </summary>
	public static bool IsAdditive(MergeRecord record)
	{
		return LsxTableRules.IsLsxKind(record.Kind) && !String.IsNullOrEmpty(record.GetValue(LsxTableRules.MergedIntoAttribute));
	}
}
