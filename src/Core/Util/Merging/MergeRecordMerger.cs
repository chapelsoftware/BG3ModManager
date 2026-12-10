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

		var cooperative = FindCooperativeReason(baseRecord, layers);
		if (cooperative != null)
		{
			// The game combines these versions itself, so nothing is written.
			foreach (var merge in merges)
			{
				merge.Result.Status = MergeStatus.Unchanged;
			}
			result.Fields = merges.Select(x => x.Result).ToList();
			result.Explanation = cooperative;
			return result;
		}

		var unmergeable = FindUnmergeableReason(baseRecord, layers);
		if (unmergeable != null)
		{
			var winner = layers.Count - 1;
			foreach (var merge in merges)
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

		result.Fields = merges.Select(x => x.Result).ToList();
		if (unmergeable == null)
		{
			result.Explanation = ExplainRecord(layers, result.Fields);
		}
		return result;
	}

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

	private string ExplainRecord(List<MergeRecordLayer> layers, List<MergeFieldResult> fields)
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
			text += " No field is changed by more than one mod, so all their changes are kept.";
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
