﻿namespace DivinityModManager.Models.Merging;

/// <summary>
/// The merge outcome for one field (or, for list-like fields, the whole list) of a record.
/// </summary>
public class MergeFieldResult
{
	public string Name { get; set; }

	/// <summary>
	/// The value before the competing mods (base game plus earlier non-competing mods). Null if it wasn't set.
	/// </summary>
	public string BaseValue { get; set; }

	/// <summary>
	/// Each competing mod's value, by mod UUID, in load order. Null means the mod's version doesn't set the field.
	/// </summary>
	public List<KeyValuePair<string, string>> ModValues { get; set; }

	/// <summary>
	/// The value written to the patch. Null removes the field.
	/// </summary>
	public string MergedValue { get; set; }

	public MergeStatus Status { get; set; }

	/// <summary>
	/// The mod whose value was used, when one was picked. Empty when values were combined.
	/// </summary>
	public string ChosenModUUID { get; set; }

	/// <summary>
	/// A short, plain-language explanation, e.g. "Both mods add spells; the merged list keeps all of them."
	/// </summary>
	public string Explanation { get; set; }

	/// <summary>
	/// For list-like fields and child node lists: each item with whether it was kept, added or removed, and by which mods.
	/// Empty for whole-value fields.
	/// </summary>
	public List<MergeListItem> Items { get; set; }

	/// <summary>
	/// A saved decision for this field that no longer applies because the competing values changed since it was made
	/// (e.g. a mod update). Shown as "Previously chose X". Null if there is none.
	/// </summary>
	public MergeDecision PreviousDecision { get; set; }

	public override string ToString() => $"[MergeFieldResult] Name({Name}) Status({Status}) MergedValue({MergedValue})";

	public MergeFieldResult()
	{
		Name = "";
		ModValues = new List<KeyValuePair<string, string>>();
		ChosenModUUID = "";
		Explanation = "";
		Items = new List<MergeListItem>();
	}
}
