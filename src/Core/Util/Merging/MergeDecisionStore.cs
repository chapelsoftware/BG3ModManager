using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The user's merge decisions, saved as JSON so they apply again on every rebuild. A decision only applies while the competing values
/// are the ones it was made for (checked with a fingerprint); when a mod update changes them, the field needs a decision again
/// and the old one is shown as PreviousDecision.
/// </summary>
public class MergeDecisionStore
{
	private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private readonly List<MergeDecision> _decisions = new List<MergeDecision>();

	/// <summary>
	/// The decisions, sorted by RecordId, then FieldName.
	/// </summary>
	public IReadOnlyList<MergeDecision> Decisions => _decisions;

	public MergeDecision Find(string recordId, string fieldName) => _decisions.FirstOrDefault(x => x.RecordId == recordId && x.FieldName == fieldName);

	/// <summary>
	/// A stable hash of the competing values of a field: SHA-256 (hex) over each mod's UUID and value, sorted by UUID,
	/// so it survives load order changes but not value changes.
	/// </summary>
	public static string ComputeFingerprint(MergeFieldResult field)
	{
		var builder = new StringBuilder();
		builder.Append(field.Name).Append('\u001e');
		foreach (var kvp in field.ModValues.OrderBy(x => x.Key, StringComparer.Ordinal))
		{
			builder.Append(kvp.Key).Append('\u001f');
			builder.Append(kvp.Value == null ? "\u0000" : kvp.Value);
			builder.Append('\u001e');
		}
		return MergeTextUtils.ComputeSha256(builder.ToString());
	}

	/// <summary>
	/// Saves a choice for a field: a mod's version, or a custom value when chosenModUUID is empty. Replaces any earlier choice.
	/// </summary>
	public MergeDecision Record(MergeRecordResult record, MergeFieldResult field, string chosenModUUID, string customValue = null, DateTimeOffset? decidedAt = null)
	{
		var decision = new MergeDecision
		{
			RecordId = record.Id,
			FieldName = field.Name,
			ChosenModUUID = chosenModUUID ?? "",
			CustomValue = String.IsNullOrEmpty(chosenModUUID) ? customValue : null,
			ContenderFingerprint = ComputeFingerprint(field),
			ModValues = field.ModValues.ToList(),
			DecidedAt = decidedAt ?? DateTimeOffset.Now
		};
		Add(decision);
		return decision;
	}

	/// <summary>
	/// Saves the mods currently picked for fields that were settled in favour of the mod loaded last, so they become user decisions.
	/// Only call this when the user chose to keep those defaults. Returns the number saved.
	/// </summary>
	public int RecordDefaultedChoices(IEnumerable<MergeRecordResult> results, DateTimeOffset? decidedAt = null)
	{
		var count = 0;
		foreach (var record in results)
		{
			foreach (var field in record.Fields.Where(x => x.Status == MergeStatus.DefaultedToLaterMod && !String.IsNullOrEmpty(x.ChosenModUUID)))
			{
				Record(record, field, field.ChosenModUUID, null, decidedAt);
				count++;
			}
		}
		return count;
	}

	/// <summary>
	/// Adds a decision, replacing any with the same record and field.
	/// </summary>
	public void Add(MergeDecision decision)
	{
		Remove(decision.RecordId, decision.FieldName);
		var index = _decisions.FindIndex(x => Compare(x, decision) > 0);
		if (index < 0)
		{
			_decisions.Add(decision);
		}
		else
		{
			_decisions.Insert(index, decision);
		}
	}

	public bool Remove(string recordId, string fieldName) => _decisions.RemoveAll(x => x.RecordId == recordId && x.FieldName == fieldName) > 0;

	public void Clear() => _decisions.Clear();

	private static int Compare(MergeDecision a, MergeDecision b)
	{
		var result = String.CompareOrdinal(a.RecordId, b.RecordId);
		return result != 0 ? result : String.CompareOrdinal(a.FieldName, b.FieldName);
	}

	public string ToJson()
	{
		var file = new MergeDecisionFile { Decisions = _decisions.ToList() };
		return JsonSerializer.Serialize(file, _jsonOptions);
	}

	public static MergeDecisionStore FromJson(string json)
	{
		var store = new MergeDecisionStore();
		if (String.IsNullOrWhiteSpace(json))
		{
			return store;
		}
		var file = JsonSerializer.Deserialize<MergeDecisionFile>(json, _jsonOptions);
		if (file?.Decisions != null)
		{
			foreach (var decision in file.Decisions.Where(x => x != null && !String.IsNullOrEmpty(x.RecordId)))
			{
				decision.ModValues ??= new List<KeyValuePair<string, string>>();
				store.Add(decision);
			}
		}
		return store;
	}

	/// <summary>
	/// Loads the decisions from a JSON file. A missing file gives an empty store.
	/// </summary>
	public static MergeDecisionStore Load(string path)
	{
		if (!File.Exists(path))
		{
			return new MergeDecisionStore();
		}
		return FromJson(File.ReadAllText(path));
	}

	/// <summary>
	/// Saves the decisions to a JSON file, replacing it atomically.
	/// </summary>
	public void Save(string path)
	{
		var directory = Path.GetDirectoryName(path);
		if (!String.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}
		var tempPath = path + ".tmp";
		File.WriteAllText(tempPath, ToJson(), new UTF8Encoding(false));
		File.Move(tempPath, path, true);
	}
}
