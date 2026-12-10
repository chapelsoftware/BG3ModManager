using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Layers the base game and the active mods in load order and finds the records two or more mods change.
/// <para>
/// How a record's layers combine, per merge-plan §1: each new definition replaces the record whole, except a stats
/// entry that inherits from itself (using "SameName"), whose fields apply on top of the previous definition.
/// </para>
/// <para>
/// Patch 8 MergedInto rows are left out, and so are treasure tables every mod only appends to (CanMerge 1).
/// </para>
/// <para>
/// To keep memory low, the first pass only indexes which mods define which keys. Full records are read in a second
/// pass, for contested keys only, and base game files are only parsed for the record kinds that are contested.
/// </para>
/// </summary>
public class LayeredRecordStore
{
	private readonly List<IMergeFileSource> _baseSources;
	private readonly List<IMergeFileSource> _modSources;
	private readonly MergeRules _rules;

	private class FileIndex
	{
		public string Path { get; set; }
		public List<string> RecordIds { get; set; }
	}

	private class Definition
	{
		/// <summary>
		/// The mod's index in the load order, or -1 for the base game.
		/// </summary>
		public int ModIndex { get; set; }
		public MergeRecord Record { get; set; }
	}

	/// <param name="baseGameSources">The base game paks, in layer order (Shared, Gustav, GustavX...).</param>
	/// <param name="modSources">The active mods, in effective load order, without the merge patch itself.</param>
	/// <param name="rules">The merge rules, for the metadata fields that don't make versions differ. Defaults to MergeRulesLoader.CreateDefault.</param>
	public LayeredRecordStore(IEnumerable<IMergeFileSource> baseGameSources, IEnumerable<IMergeFileSource> modSources, MergeRules rules = null)
	{
		_baseSources = baseGameSources?.Where(x => x != null).ToList() ?? new List<IMergeFileSource>();
		_modSources = modSources?.Where(x => x != null).ToList() ?? new List<IMergeFileSource>();
		_rules = rules ?? MergeRulesLoader.CreateDefault();
	}

	/// <summary>
	/// Every record that two or more mods change, sorted by kind then key.
	/// </summary>
	public List<MergeConflictSet> FindConflicts(CancellationToken token = default)
	{
		// Pass 1: which mods define which record ids.
		var modsById = new Dictionary<string, List<int>>();
		var modFiles = new List<List<FileIndex>>();
		for (var i = 0; i < _modSources.Count; i++)
		{
			var files = new List<FileIndex>();
			var source = _modSources[i];
			foreach (var path in MergeRecordExtractor.GetRelevantPaths(source))
			{
				token.ThrowIfCancellationRequested();
				var ids = new List<string>();
				foreach (var record in MergeRecordExtractor.ReadFile(path, source.ReadText(path)))
				{
					if (MergeRecordExtractor.IsAdditive(record))
					{
						continue;
					}
					var id = record.Id;
					if (!modsById.TryGetValue(id, out var mods))
					{
						mods = new List<int>();
						modsById.Add(id, mods);
					}
					if (mods.Count == 0 || mods[mods.Count - 1] != i)
					{
						mods.Add(i);
					}
					ids.Add(id);
				}
				if (ids.Count > 0)
				{
					files.Add(new FileIndex { Path = path, RecordIds = ids });
				}
			}
			modFiles.Add(files);
		}

		var contested = new HashSet<string>(modsById.Where(x => x.Value.Count > 1).Select(x => x.Key));
		modsById = null;
		if (contested.Count == 0)
		{
			return new List<MergeConflictSet>();
		}

		// Pass 2: read the full records of contested ids, in layer order.
		var definitions = new Dictionary<string, List<Definition>>();
		void AddDefinition(int modIndex, MergeRecord record)
		{
			if (!definitions.TryGetValue(record.Id, out var list))
			{
				list = new List<Definition>();
				definitions.Add(record.Id, list);
			}
			list.Add(new Definition { ModIndex = modIndex, Record = record });
		}

		var contestedKinds = new HashSet<MergeRecordKind>(contested.Select(x => Enum.Parse<MergeRecordKind>(x.Substring(0, x.IndexOf(':')))));
		foreach (var source in _baseSources)
		{
			foreach (var path in MergeRecordExtractor.GetRelevantPaths(source))
			{
				var kind = MergeRecordExtractor.GetKind(path);
				if (kind == null || !contestedKinds.Contains(kind.Value))
				{
					continue;
				}
				token.ThrowIfCancellationRequested();
				foreach (var record in MergeRecordExtractor.ReadFile(path, source.ReadText(path), contested.Contains))
				{
					if (!MergeRecordExtractor.IsAdditive(record))
					{
						AddDefinition(-1, record);
					}
				}
			}
		}

		for (var i = 0; i < _modSources.Count; i++)
		{
			var source = _modSources[i];
			foreach (var file in modFiles[i])
			{
				if (!file.RecordIds.Any(contested.Contains))
				{
					continue;
				}
				token.ThrowIfCancellationRequested();
				foreach (var record in MergeRecordExtractor.ReadFile(file.Path, source.ReadText(file.Path), contested.Contains))
				{
					if (!MergeRecordExtractor.IsAdditive(record))
					{
						AddDefinition(i, record);
					}
				}
			}
		}

		var results = new List<MergeConflictSet>();
		foreach (var kvp in definitions)
		{
			var conflict = CreateConflict(kvp.Value);
			if (conflict != null)
			{
				results.Add(conflict);
			}
		}
		return results.OrderBy(x => x.Kind).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
	}

	private MergeConflictSet CreateConflict(List<Definition> definitions)
	{
		// Treasure tables that only append (CanMerge 1) cooperate whatever the order.
		if (definitions.Where(x => x.ModIndex >= 0).All(x => TreasureTableReader.IsCanMerge(x.Record)))
		{
			return null;
		}

		var first = definitions[0].Record;
		var kindRules = _rules.GetKindRules(first.Kind);
		var conflict = new MergeConflictSet
		{
			Kind = first.Kind,
			Key = first.Key
		};

		MergeRecord effective = null;
		foreach (var definition in definitions.Where(x => x.ModIndex < 0))
		{
			effective = Apply(effective, definition.Record);
		}

		var started = false;
		foreach (var group in definitions.Where(x => x.ModIndex >= 0).GroupBy(x => x.ModIndex).OrderBy(x => x.Key))
		{
			var mod = _modSources[group.Key];
			if (!started)
			{
				var candidate = Resolve(effective, group.Select(x => x.Record));
				// A mod that defines the record without changing it (metadata aside) doesn't compete: fold it into the base.
				if (effective != null && AreEquivalent(candidate, effective, kindRules))
				{
					conflict.BaseModUUIDs.Add(mod.ModUUID);
					continue;
				}
				started = true;
				conflict.Base = effective;
			}
			conflict.Contenders.Add(new MergeRecordLayer
			{
				ModUUID = mod.ModUUID,
				ModName = mod.ModName,
				Record = Resolve(conflict.Base, group.Select(x => x.Record))
			});
		}

		if (!started)
		{
			conflict.Base = effective;
		}
		if (conflict.Contenders.Count < 2)
		{
			return null;
		}
		// Every mod ships the same version (metadata aside), so the game gets it whatever the order. A later copy of the base
		// version still competes, as it reverts the earlier mods' changes: the first contender always differs from the base.
		var version = conflict.Contenders[0].Record;
		if (conflict.Contenders.All(x => AreEquivalent(x.Record, version, kindRules)))
		{
			return null;
		}
		return conflict;
	}

	/// <summary>
	/// Applies definitions in order on top of a starting record (which may be null) and returns the flat result.
	/// The start record isn't changed.
	/// </summary>
	public static MergeRecord Resolve(MergeRecord start, IEnumerable<MergeRecord> definitions)
	{
		var result = start;
		foreach (var definition in definitions)
		{
			result = Apply(result, definition);
		}
		return result?.Clone();
	}

	/// <summary>
	/// The record after one more definition is loaded on top of previous (which may be null).
	/// A stats entry with using "itself" applies its fields on top of previous and keeps previous's type (unless it
	/// sets one) and using. A treasure table with CanMerge 1 appends its subtables to previous (merge-plan §1.3).
	/// Any other definition replaces the record whole. Returns a new record.
	/// </summary>
	public static MergeRecord Apply(MergeRecord previous, MergeRecord definition)
	{
		if (previous != null && TreasureTableReader.IsCanMerge(definition))
		{
			var merged = previous.Clone();
			merged.SourcePath = definition.SourcePath;
			merged.Children.AddRange(definition.Children.Select(x => x.Clone()));
			return merged;
		}

		if (!IsSelfUsing(definition))
		{
			return definition.Clone();
		}

		if (previous == null)
		{
			// Nothing to inherit from. Drop the broken self reference so the result is flat.
			var orphan = definition.Clone();
			orphan.Using = "";
			return orphan;
		}

		var result = previous.Clone();
		result.SourcePath = definition.SourcePath;
		if (!String.IsNullOrEmpty(definition.Type))
		{
			result.Type = definition.Type;
		}
		foreach (var field in definition.Fields)
		{
			var existing = result.GetField(field.Name);
			if (existing != null)
			{
				existing.Value = field.Value;
				existing.ValueType = field.ValueType;
			}
			else
			{
				result.Fields.Add(field.Clone());
			}
		}
		return result;
	}

	public static bool IsSelfUsing(MergeRecord record)
	{
		return record.Kind == MergeRecordKind.StatsEntry && !String.IsNullOrEmpty(record.Using) && record.Using == record.Key;
	}

	/// <summary>
	/// True if the records mean the same to the game: same type, using, field values (in any order) and children
	/// (in order). Source paths and LSX value types are ignored.
	/// </summary>
	public static bool AreEquivalent(MergeRecord a, MergeRecord b) => AreEquivalent(a, b, (ICollection<string>)null);

	/// <summary>
	/// True if the records mean the same to the game, as AreEquivalent(a, b), not counting the named attributes of the records themselves
	/// (e.g. MergeKindRules.MetadataFields). Children's attributes are all compared.
	/// </summary>
	/// <param name="ignoredFields">Record attributes to leave out of the comparison. Optional.</param>
	public static bool AreEquivalent(MergeRecord a, MergeRecord b, ICollection<string> ignoredFields)
	{
		if (a == null || b == null)
		{
			return a == b;
		}
		return a.Kind == b.Kind && a.Key == b.Key && a.Type == b.Type && a.Using == b.Using
			&& FieldsEqual(WithoutFields(a.Fields, ignoredFields), WithoutFields(b.Fields, ignoredFields)) && ChildrenEqual(a.Children, b.Children, null);
	}

	/// <summary>
	/// True if the records mean the same to the game under the kind's rules: metadata fields (MergeKindRules.MetadataFields) aren't
	/// compared, and children are compared in canonical order (MergeChildNodes.GetCanonicalOrder), so keyed children match by node id
	/// and key whatever their order, as the mergers match them.
	/// </summary>
	public static bool AreEquivalent(MergeRecord a, MergeRecord b, MergeKindRules kindRules)
	{
		if (kindRules == null)
		{
			return AreEquivalent(a, b);
		}
		if (a == null || b == null)
		{
			return a == b;
		}
		return a.Kind == b.Kind && a.Key == b.Key && a.Type == b.Type && a.Using == b.Using
			&& FieldsEqual(WithoutFields(a.Fields, kindRules.MetadataFields), WithoutFields(b.Fields, kindRules.MetadataFields))
			&& ChildrenEqual(a.Children, b.Children, kindRules);
	}

	private static List<MergeField> WithoutFields(List<MergeField> fields, ICollection<string> ignoredFields)
	{
		if (ignoredFields == null || ignoredFields.Count == 0)
		{
			return fields;
		}
		return fields.Where(x => !ignoredFields.Contains(x.Name)).ToList();
	}

	private static bool FieldsEqual(List<MergeField> a, List<MergeField> b)
	{
		if (a.Count != b.Count)
		{
			return false;
		}
		var values = new Dictionary<string, string>();
		foreach (var field in a)
		{
			values[field.Name] = field.Value;
		}
		return b.All(x => values.TryGetValue(x.Name, out var value) && value == x.Value);
	}

	/// <param name="rules">Compares children in canonical order under these rules, or in their own order if null.</param>
	private static bool ChildrenEqual(List<MergeChildNode> a, List<MergeChildNode> b, MergeKindRules rules)
	{
		if (a.Count != b.Count)
		{
			return false;
		}
		if (rules != null)
		{
			a = MergeChildNodes.GetCanonicalOrder(a, rules);
			b = MergeChildNodes.GetCanonicalOrder(b, rules);
		}
		for (var i = 0; i < a.Count; i++)
		{
			if (a[i].Id != b[i].Id || !FieldsEqual(a[i].Fields, b[i].Fields) || !ChildrenEqual(a[i].Children, b[i].Children, rules))
			{
				return false;
			}
		}
		return true;
	}
}
