namespace DivinityModManager.Models.Merging;

/// <summary>
/// A choice the user made for a field the mods disagree on. Saved so it applies again on every rebuild.
/// </summary>
public class MergeDecision
{
	/// <summary>
	/// The record's Id (kind plus key).
	/// </summary>
	public string RecordId { get; set; }
	public string FieldName { get; set; }

	/// <summary>
	/// The mod whose value the user picked, or empty when they typed a custom value.
	/// </summary>
	public string ChosenModUUID { get; set; }
	public string CustomValue { get; set; }

	/// <summary>
	/// A hash of the competing values when the choice was made. If a mod update changes them, the choice is asked again.
	/// </summary>
	public string ContenderFingerprint { get; set; }

	/// <summary>
	/// Each competing mod's value when the choice was made, by mod UUID, so the UI can say which mod changed the field since.
	/// </summary>
	public List<KeyValuePair<string, string>> ModValues { get; set; }

	/// <summary>
	/// True if the value came from "Use the later mod for all the rest" rather than a choice for this field.
	/// The merge engine reports such fields as MergeStatus.DefaultedToLaterMod, so they stay flagged.
	/// </summary>
	public bool IsDefaulted { get; set; }

	public DateTimeOffset DecidedAt { get; set; }

	public override string ToString() => $"[MergeDecision] RecordId({RecordId}) FieldName({FieldName}) ChosenModUUID({ChosenModUUID})";

	public MergeDecision()
	{
		RecordId = "";
		FieldName = "";
		ChosenModUUID = "";
		ContenderFingerprint = "";
		ModValues = new List<KeyValuePair<string, string>>();
	}
}
