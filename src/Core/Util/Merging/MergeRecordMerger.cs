using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges one record that several mods change: field by field, applying saved decisions, then builds the merged record.
/// Subclasses handle what's special about each kind of record.
/// </summary>
internal abstract class MergeRecordMerger
{
	protected MergeRules Rules { get; }
	protected MergeKindRules KindRules { get; }
	protected MergeRecordKind Kind { get; }

	public MergeRecordResult Merge(MergeRecord baseRecord, List<MergeRecordLayer> contenders, MergeDecisionStore decisions, bool defaultToLaterMod)
	{
		var layers = contenders.Where(x => x?.Record != null && !IsCooperative(x)).ToList();
		var key = baseRecord?.Key ?? contenders.FirstOrDefault(x => x?.Record != null)?.Record.Key ?? "";
		var result = new MergeRecordResult
		{
			Kind = Kind,
			Key = key,
			Base = baseRecord,
			Contenders = layers
		};

		if (layers.Count == 0)
		{
			result.Explanation = "No competing mod changes this record, so there is nothing to merge.";
			return result;
		}

		var merges = new List<MergeFieldMerge>();
		AddFields(baseRecord, layers, merges);
		var plan = AddChildren(baseRecord, layers, merges);

		ApplyLabels(merges);

		if (DiffersOnlyInMetadata(baseRecord, layers.Select(x => x.Record), KindRules))
		{
			// Re-saved without real changes (e.g. by a newer toolkit), so any version will do and nothing is written.
			result.Fields = GetFieldResults(merges);
			var verb = layers.Count == 1 ? "only re-saves" : "only re-save";
			result.Explanation = $"{MergeExplanations.JoinNames(layers.Select(MergeExplanations.GetModName))} {verb} {GetRecordLabel(layers[layers.Count - 1].Record)} "
				+ "without changing what it does, so there is nothing to merge.";
			return result;
		}

		if (layers.Count > 1 && VersionsAgree(layers.Select(x => x.Record), KindRules))
		{
			// Every mod ships the same version, which the game gets whatever the order, so nothing is written.
			foreach (var merge in merges)
			{
				merge.Result.Status = MergeStatus.Unchanged;
			}
			result.Fields = GetFieldResults(merges);
			var quantifier = layers.Count == 2 ? "both" : "all";
			result.Explanation = $"{MergeExplanations.JoinNames(layers.Select(MergeExplanations.GetModName))} {quantifier} use the same version of {GetRecordLabel(layers[layers.Count - 1].Record)}, "
				+ "so the game gets it whatever the load order and there is nothing to merge.";
			return result;
		}

		var cooperative = FindCooperativeReason(baseRecord, layers);
		if (cooperative != null)
		{
			// The game combines these versions itself, so nothing is written.
			foreach (var merge in merges)
			{
				merge.Result.Status = MergeStatus.Unchanged;
			}
			result.Fields = GetFieldResults(merges);
			result.Explanation = cooperative;
			return result;
		}

		var unmergeable = FindUnmergeableReason(baseRecord, layers);
		if (unmergeable != null)
		{
			var winner = layers.Count - 1;
			foreach (var merge in merges.Where(x => !x.IsMetadata))
			{
				var differs = merge.ValuesDiffer;
				merge.TakeWholeValue(winner);
				if (differs)
				{
					merge.Result.Status = MergeStatus.PickedWinner;
					merge.Result.Explanation += $" {MergeExplanations.GetModName(layers[winner])}'s value is used because the versions can't be combined.";
				}
				else
				{
					merge.Result.Status = MergeStatus.Unchanged;
				}
			}
			result.Explanation = unmergeable;
		}
		else
		{
			ApplyDecisions(result.Id, merges, decisions, defaultToLaterMod);
			result.Merged = BuildMerged(baseRecord, key, layers, merges, plan);
		}

		result.Fields = GetFieldResults(merges);
		if (unmergeable == null)
		{
			var singleChanges = GetSingleChanges(layers, result.Fields);
			var last = layers.Count - 1;
			result.CombinesChanges = result.Merged != null && (singleChanges.Count > 1 || (singleChanges.Count == 1 && singleChanges[0].Key != last));
			result.Explanation = ExplainRecord(layers, result.Fields, singleChanges);
		}
		return result;
	}

	/// <summary>
	/// True if the versions differ from the base only in metadata fields (MergeKindRules.MetadataFields) or in the order they list
	/// keyed children (MergeChildNodes.GetCanonicalOrder), i.e. they were re-saved without real changes, so there is nothing to merge.
	/// False if there is no base, or the versions are all exactly the base.
	/// </summary>
	public static bool DiffersOnlyInMetadata(MergeRecord baseRecord, IEnumerable<MergeRecord> versions, MergeKindRules kindRules)
	{
		if (baseRecord == null || kindRules == null)
		{
			return false;
		}
		var records = versions.Where(x => x != null).ToList();
		return records.Count > 0
			&& records.All(x => LayeredRecordStore.AreEquivalent(x, baseRecord, kindRules))
			&& !records.All(x => LayeredRecordStore.AreEquivalent(x, baseRecord));
	}

	/// <summary>
	/// True if there are two or more versions and they are all the same, metadata fields (MergeKindRules.MetadataFields) aside.
	/// </summary>
	public static bool VersionsAgree(IEnumerable<MergeRecord> versions, MergeKindRules kindRules)
	{
		var records = versions.Where(x => x != null).ToList();
		return records.Count > 1 && records.All(x => LayeredRecordStore.AreEquivalent(x, records[0], kindRules));
	}

	/// <summary>
	/// The field results shown for the record: every field but the metadata ones.
	/// </summary>
	private static List<MergeFieldResult> GetFieldResults(List<MergeFieldMerge> merges) => merges.Where(x => !x.IsMetadata).Select(x => x.Result).ToList();

	private bool IsCooperative(MergeRecordLayer layer)
	{
		if (Rules.IsCooperativeMod(layer.ModUUID))
		{
			return true;
		}
		return KindRules.CooperativeFields.Any(x => !String.IsNullOrEmpty(layer.Record.GetValue(x)));
	}

	/// <summary>
	/// Field names in output order: the base's order, then fields new in the mods, in load order.
	/// </summary>
	protected static List<string> GetFieldNames(MergeRecord baseRecord, List<MergeRecordLayer> layers)
	{
		var names = new List<string>();
		var seen = new HashSet<string>(StringComparer.Ordinal);
		var records = new List<MergeRecord>();
		if (baseRecord != null)
		{
			records.Add(baseRecord);
		}
		records.AddRange(layers.Select(x => x.Record));
		foreach (var record in records)
		{
			foreach (var field in record.Fields)
			{
				if (seen.Add(field.Name))
				{
					names.Add(field.Name);
				}
			}
		}
		return names;
	}

	protected MergeFieldMerge CreateFieldMerge(string name, MergeRecord baseRecord, List<MergeRecordLayer> layers)
	{
		var baseField = baseRecord?.GetField(name);
		var values = layers.Select(x => x.Record.GetValue(name)).ToList();
		var valueTypes = layers.Select(x => x.Record.GetField(name)?.ValueType ?? "").ToList();
		if (KindRules.IsMetadataField(name))
		{
			return new MergeMetadataFieldMerge(name, baseField?.Value, baseField?.ValueType, layers, values, valueTypes);
		}
		var rule = KindRules.GetListField(name);
		if (rule != null)
		{
			return new MergeListFieldMerge(name, rule, baseField?.Value, baseField?.ValueType, layers, values, valueTypes);
		}
		return new MergeScalarFieldMerge(name, baseField?.Value, baseField?.ValueType, layers, values, valueTypes);
	}

	protected virtual void AddFields(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges)
	{
		foreach (var name in GetFieldNames(baseRecord, layers))
		{
			merges.Add(CreateFieldMerge(name, baseRecord, layers));
		}
	}

	/// <summary>
	/// Adds field merges for child nodes and returns the plan that builds the merged children, or null if the kind has none.
	/// </summary>
	protected virtual MergeChildPlan AddChildren(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges) => null;

	private void ApplyLabels(List<MergeFieldMerge> merges)
	{
		foreach (var merge in merges)
		{
			var label = KindRules.GetLabel(merge.Result.Name);
			if (!String.IsNullOrEmpty(label))
			{
				merge.Result.Explanation = $"{Char.ToUpperInvariant(label[0])}{label.Substring(1)}: {merge.Result.Explanation}";
			}
		}
	}

	/// <summary>
	/// Why the game combines the versions on its own, so nothing needs writing, or null if it doesn't.
	/// </summary>
	protected virtual string FindCooperativeReason(MergeRecord baseRecord, List<MergeRecordLayer> layers) => null;

	/// <summary>
	/// Why the versions can't be combined at all, or null if they can.
	/// </summary>
	protected virtual string FindUnmergeableReason(MergeRecord baseRecord, List<MergeRecordLayer> layers)
	{
		var label = GetRecordLabel(layers[layers.Count - 1].Record);
		var winnerName = MergeExplanations.GetModName(layers[layers.Count - 1]);
		foreach (var field in KindRules.IdentityFields)
		{
			var values = new List<string>();
			if (baseRecord?.GetValue(field) is string baseValue)
			{
				values.Add(baseValue);
			}
			values.AddRange(layers.Select(x => x.Record.GetValue(field)).Where(x => x != null));
			var distinct = values.Distinct(StringComparer.Ordinal).ToList();
			if (distinct.Count > 1)
			{
				var names = MergeExplanations.JoinNames(layers.Select(MergeExplanations.GetModName));
				return $"{names} give {label} different {field} values ({MergeExplanations.JoinNames(distinct)}), so they are really different entries reusing the same ID. "
					+ $"They can't be combined; {winnerName}, loaded last, is used as-is.";
			}
		}
		return null;
	}

	/// <summary>
	/// How the record is named in explanations.
	/// </summary>
	protected virtual string GetRecordLabel(MergeRecord record)
	{
		var name = record.GetValue("Name");
		if (!String.IsNullOrEmpty(name))
		{
			return $"{record.Type} \"{name}\"";
		}
		return $"{record.Type} {record.Key}";
	}

	/// <summary>
	/// Sets merged values that don't go in the record's field list (e.g. a stats entry's type and using).
	/// </summary>
	protected virtual void ApplySpecialFields(MergeRecord merged, List<MergeFieldMerge> merges) { }

	private void ApplyDecisions(string recordId, List<MergeFieldMerge> merges, MergeDecisionStore decisions, bool defaultToLaterMod)
	{
		foreach (var merge in merges)
		{
			var field = merge.Result;
			if (field.Status != MergeStatus.NeedsDecision)
			{
				continue;
			}

			var applied = false;
			var decision = decisions?.Find(recordId, field.Name);
			if (decision != null)
			{
				if (decision.ContenderFingerprint == MergeDecisionStore.ComputeFingerprint(field))
				{
					if (!String.IsNullOrEmpty(decision.ChosenModUUID))
					{
						var index = merge.Layers.FindIndex(x => x.ModUUID == decision.ChosenModUUID);
						if (index >= 0)
						{
							merge.Choose(index);
							field.Status = MergeStatus.UserResolved;
							field.Explanation += $" You chose {MergeExplanations.GetModName(merge.Layers[index])}'s version.";
							applied = true;
						}
					}
					else if (decision.CustomValue != null && merge.AllowsCustomValue)
					{
						merge.SetCustomValue(decision.CustomValue);
						field.Status = MergeStatus.UserResolved;
						field.Explanation += " You entered a custom value.";
						applied = true;
					}
				}
				if (!applied)
				{
					field.PreviousDecision = decision;
					field.Explanation += " " + DescribePreviousDecision(decision, merge);
				}
			}

			if (!applied)
			{
				if (defaultToLaterMod && merge.LatestChange >= 0)
				{
					merge.Choose(merge.LatestChange);
					field.Status = MergeStatus.DefaultedToLaterMod;
					field.Explanation += $" Using {MergeExplanations.GetModName(merge.Layers[merge.LatestChange])}'s version, the mod loaded last.";
				}
				else
				{
					field.Explanation += " Choose which version to keep.";
				}
			}
		}
	}

	private static string DescribePreviousDecision(MergeDecision decision, MergeFieldMerge merge)
	{
		string chosen;
		if (String.IsNullOrEmpty(decision.ChosenModUUID))
		{
			chosen = "a custom value";
		}
		else
		{
			var layer = merge.Layers.FirstOrDefault(x => x.ModUUID == decision.ChosenModUUID);
			chosen = layer != null ? $"{MergeExplanations.GetModName(layer)}'s version" : "the version from a mod that no longer competes";
		}

		var changed = new List<string>();
		for (var i = 0; i < merge.Layers.Count; i++)
		{
			var current = merge.Result.ModValues[i];
			var same = decision.ModValues.Any(x => x.Key == current.Key && String.Equals(x.Value, current.Value, StringComparison.Ordinal));
			if (!same)
			{
				changed.Add(MergeExplanations.GetModName(merge.Layers[i]));
			}
		}

		if (changed.Count > 0)
		{
			return $"Previously chose {chosen}; {MergeExplanations.JoinNames(changed)} changed this field since.";
		}
		return $"Previously chose {chosen}; the competing mods changed since.";
	}

	private MergeRecord BuildMerged(MergeRecord baseRecord, string key, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges, MergeChildPlan plan)
	{
		var winner = layers[layers.Count - 1].Record;
		var merged = (baseRecord ?? winner).Clone();
		merged.Kind = Kind;
		merged.Key = key;
		merged.Type = winner.Type;
		merged.Using = winner.Using;
		merged.SourcePath = winner.SourcePath;
		if (!String.IsNullOrEmpty(winner.Region))
		{
			merged.Region = winner.Region;
		}

		merged.Fields = merges
			.Where(x => x.Target == MergeFieldTarget.Field && x.Result.MergedValue != null)
			.Select(x => new MergeField { Name = x.Result.Name, Value = x.Result.MergedValue, ValueType = x.ValueType })
			.ToList();
		merged.Children = plan != null ? plan.Build() : new List<MergeChildNode>();
		ApplySpecialFields(merged, merges);
		return merged;
	}

	/// <summary>
	/// The fields only one mod changes, taken from that mod, grouped by the mod's position in load order (in that order).
	/// </summary>
	private static List<KeyValuePair<int, List<string>>> GetSingleChanges(List<MergeRecordLayer> layers, List<MergeFieldResult> fields)
	{
		var changes = new List<KeyValuePair<int, List<string>>>();
		for (var i = 0; i < layers.Count; i++)
		{
			var modUUID = layers[i].ModUUID;
			var names = fields.Where(x => x.Status == MergeStatus.Unchanged && !String.IsNullOrEmpty(x.ChosenModUUID) && x.ChosenModUUID == modUUID).Select(x => x.Name).ToList();
			if (names.Count > 0)
			{
				changes.Add(new KeyValuePair<int, List<string>>(i, names));
			}
		}
		return changes;
	}

	/// <summary>
	/// The explanation for a record where no field is changed by more than one mod: which mod changes what, and whether the merge
	/// keeps anything load order alone would lose.
	/// </summary>
	private static string ExplainSingleChanges(List<MergeRecordLayer> layers, List<KeyValuePair<int, List<string>>> singleChanges)
	{
		if (singleChanges.Count == 0)
		{
			return " No field is changed by more than one mod, so all their changes are kept.";
		}

		var last = layers.Count - 1;
		if (singleChanges.Count == 1)
		{
			var only = singleChanges[0];
			var onlyName = MergeExplanations.GetModName(layers[only.Key]);
			var fields = MergeExplanations.ListItems(only.Value);
			if (only.Key == last)
			{
				return $" Only {onlyName}, loaded last, changes anything ({fields}), so the merged version is the same as load order gives.";
			}
			return $" Only {onlyName} changes anything ({fields}). The merged version keeps those changes, where load order alone would use "
				+ $"{MergeExplanations.GetModName(layers[last])}'s version.";
		}

		var parts = singleChanges.Select(x => $"{MergeExplanations.GetModName(layers[x.Key])} changes {MergeExplanations.ListItems(x.Value)}");
		var kept = singleChanges.Count == 2 ? "both sets of changes" : "all their changes";
		return $" {String.Join("; ", parts)}. The merged version keeps {kept}.";
	}

	private string ExplainRecord(List<MergeRecordLayer> layers, List<MergeFieldResult> fields, List<KeyValuePair<int, List<string>>> singleChanges)
	{
		var names = layers.Select(MergeExplanations.GetModName).ToList();
		var verb = names.Count == 1 ? "changes" : names.Count == 2 ? "both change" : "all change";
		var label = GetRecordLabel(layers[layers.Count - 1].Record);
		var text = $"{MergeExplanations.JoinNames(names)} {verb} {label}.";

		string list(MergeStatus status)
		{
			var names = fields.Where(x => x.Status == status).Select(x => x.Name).ToList();
			return names.Count > 0 ? MergeExplanations.ListItems(names) : "";
		}
		var parts = new List<KeyValuePair<string, string>>
		{
			new KeyValuePair<string, string>("Combined automatically", list(MergeStatus.AutoMerged)),
			new KeyValuePair<string, string>("Needs your decision", list(MergeStatus.NeedsDecision)),
			new KeyValuePair<string, string>("Your choices", list(MergeStatus.UserResolved)),
			new KeyValuePair<string, string>("Using the mod loaded last", list(MergeStatus.DefaultedToLaterMod)),
		};
		var any = false;
		foreach (var part in parts)
		{
			if (part.Value != "")
			{
				text += $" {part.Key}: {part.Value}.";
				any = true;
			}
		}
		if (!any)
		{
			text += ExplainSingleChanges(layers, singleChanges);
		}
		return text;
	}

	protected MergeRecordMerger(MergeRules rules, MergeRecordKind kind)
	{
		Rules = rules;
		Kind = kind;
		KindRules = rules.GetKindRules(kind) ?? new MergeKindRules { Kind = kind };
	}
}
