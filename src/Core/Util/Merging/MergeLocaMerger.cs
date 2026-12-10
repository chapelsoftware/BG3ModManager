using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges a localization handle: the text 3-way. The merged version is one above every competing version,
/// so the patch's text wins whether the game goes by version or by load order.
/// </summary>
internal class MergeLocaMerger : MergeRecordMerger
{
	public const int MaxVersion = UInt16.MaxValue;

	protected override void AddFields(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges)
	{
		base.AddFields(baseRecord, layers, merges);

		var versionName = Rules.LocaVersionField;
		var version = merges.FirstOrDefault(x => x.Result.Name == versionName);
		if (version == null)
		{
			version = CreateFieldMerge(versionName, baseRecord, layers);
			merges.Add(version);
		}

		var max = 0;
		foreach (var value in new[] { version.Result.BaseValue }.Concat(version.Result.ModValues.Select(x => x.Value)))
		{
			if (Int32.TryParse(value, out var number) && number > max)
			{
				max = number;
			}
		}
		var merged = Math.Min(max + 1, MaxVersion);

		var result = version.Result;
		result.MergedValue = merged.ToString();
		result.Status = MergeStatus.Unchanged;
		result.ChosenModUUID = "";
		result.Items.Clear();
		result.Explanation = $"The version is set to {merged}, above every competing version, so the merged text takes priority.";
	}

	protected override string GetRecordLabel(MergeRecord record) => $"the text of handle {record.Key}";

	public MergeLocaMerger(MergeRules rules) : base(rules, MergeRecordKind.LocaHandle) { }
}
