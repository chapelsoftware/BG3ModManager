using DivinityModManager.Models.Merging;

using System.Text.RegularExpressions;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Finds the files in a mod (or base game pak) that hold mergeable records, and reads their records.
/// </summary>
public static class MergeRecordExtractor
{
	private static readonly Regex StatsPattern = new Regex(@"^Public/[^/]+/Stats/Generated/Data/[^/]+\.txt$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
	private static readonly Regex LsxPattern = new Regex(@"^Public/[^/]+/(?<table>Progressions|Lists|ClassDescriptions|Feats|ActionResourceDefinitions)/.+\.(lsx|lsf)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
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
	/// </summary>
	public static MergeRecordKind? GetKind(string path)
	{
		path = NormalizePath(path);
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
	public static List<MergeRecord> ReadFile(string path, string text)
	{
		var kind = GetKind(path);
		if (kind == null || String.IsNullOrEmpty(text))
		{
			return new List<MergeRecord>();
		}
		var sourcePath = NormalizePath(path);
		switch (kind.Value)
		{
			case MergeRecordKind.StatsEntry:
				return StatsTxtReader.Read(text, sourcePath);
			case MergeRecordKind.LocaHandle:
				return LocaXmlReader.Read(text, sourcePath);
			default:
				return LsxRecordReader.Read(text, sourcePath);
		}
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
	/// True for a Patch 8 MergedInto row: a list row with its own UUID that adds its items to another list.
	/// </summary>
	public static bool IsAdditive(MergeRecord record)
	{
		return record.Kind != MergeRecordKind.StatsEntry && record.Kind != MergeRecordKind.LocaHandle
			&& !String.IsNullOrEmpty(record.GetValue(LsxTableRules.MergedIntoAttribute));
	}
}
