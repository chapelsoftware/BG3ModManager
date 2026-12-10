namespace DivinityModManager.Models.Merging;

/// <summary>
/// One field the mods disagree on and the user hasn't decided yet (MergeStatus.NeedsDecision), as shown in the step-through dialog.
/// A saved choice that no longer applies is in Field.PreviousDecision.
/// </summary>
public class MergeClash
{
	public MergeRecordResult Record { get; set; }
	public MergeFieldResult Field { get; set; }

	public string RecordId => Record?.Id ?? "";
	public string FieldName => Field?.Name ?? "";

	public override string ToString() => $"[MergeClash] RecordId({RecordId}) FieldName({FieldName})";
}

/// <summary>
/// The user's answer for one clash: a mod's value, or a custom value when ChosenModUUID is empty.
/// </summary>
public class MergeClashChoice
{
	public MergeClash Clash { get; set; }
	public string ChosenModUUID { get; set; }
	public string CustomValue { get; set; }

	public override string ToString() => $"[MergeClashChoice] Clash({Clash?.RecordId}:{Clash?.FieldName}) ChosenModUUID({ChosenModUUID})";

	public MergeClashChoice()
	{
		ChosenModUUID = "";
	}
}

/// <summary>
/// How the user answered the step-through dialog.
/// </summary>
public class MergeClashResolution
{
	/// <summary>
	/// False if the user cancelled. Choices made before cancelling are still in Choices and are saved.
	/// </summary>
	public bool Completed { get; set; }

	public List<MergeClashChoice> Choices { get; set; }

	/// <summary>
	/// "Use the later mod for all the rest": the clashes without a choice let the mod loaded last win, flagged as
	/// MergeStatus.DefaultedToLaterMod. These aren't saved, so they're asked again the next time the patch is rebuilt.
	/// </summary>
	public bool UseLaterModForRest { get; set; }

	public override string ToString() => $"[MergeClashResolution] Completed({Completed}) Choices({Choices.Count}) UseLaterModForRest({UseLaterModForRest})";

	public MergeClashResolution()
	{
		Choices = new List<MergeClashChoice>();
	}
}
