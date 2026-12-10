using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges stats entries field by field. The entry's type and using parent are merged like fields.
/// Entries are already flattened, so a field missing from a mod's version means the mod removes it.
/// </summary>
internal class MergeStatsEntryMerger : MergeRecordMerger
{
	public const string TypeFieldName = "type";
	public const string UsingFieldName = "using";

	private static string EmptyToNull(string value) => String.IsNullOrEmpty(value) ? null : value;

	protected override void AddFields(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges)
	{
		var noTypes = layers.Select(x => "").ToList();

		var type = new MergeScalarFieldMerge(TypeFieldName, EmptyToNull(baseRecord?.Type), "", layers, layers.Select(x => EmptyToNull(x.Record.Type)).ToList(), noTypes);
		type.Target = MergeFieldTarget.Type;
		merges.Add(type);

		var usingMerge = new MergeScalarFieldMerge(UsingFieldName, baseRecord != null ? EmptyToNull(baseRecord.Using) : null, "", layers, layers.Select(x => EmptyToNull(x.Record.Using)).ToList(), noTypes);
		usingMerge.Target = MergeFieldTarget.Using;
		merges.Add(usingMerge);

		base.AddFields(baseRecord, layers, merges);
	}

	protected override string FindUnmergeableReason(MergeRecord baseRecord, List<MergeRecordLayer> layers)
	{
		var types = layers.Select(x => x.Record.Type ?? "").Distinct(StringComparer.Ordinal).ToList();
		if (types.Count > 1)
		{
			var parts = layers.Select(x => $"{MergeExplanations.GetModName(x)} as {x.Record.Type}");
			var winnerName = MergeExplanations.GetModName(layers[layers.Count - 1]);
			return $"The mods define {GetRecordLabel(layers[layers.Count - 1].Record)} as different types of entry ({MergeExplanations.JoinNames(parts)}). "
				+ $"Entries of different types can't be combined; {winnerName}, loaded last, is used as-is.";
		}
		return base.FindUnmergeableReason(baseRecord, layers);
	}

	protected override string GetRecordLabel(MergeRecord record) => $"the stats entry {record.Key}";

	protected override void ApplySpecialFields(MergeRecord merged, List<MergeFieldMerge> merges)
	{
		var type = merges.FirstOrDefault(x => x.Target == MergeFieldTarget.Type);
		if (type?.Result.MergedValue != null)
		{
			merged.Type = type.Result.MergedValue;
		}
		var usingMerge = merges.FirstOrDefault(x => x.Target == MergeFieldTarget.Using);
		if (usingMerge != null)
		{
			merged.Using = usingMerge.Result.MergedValue ?? "";
		}
	}

	public MergeStatsEntryMerger(MergeRules rules) : base(rules, MergeRecordKind.StatsEntry) { }
}
