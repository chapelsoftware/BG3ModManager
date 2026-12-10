namespace DivinityModManager.Models.Merging;

/// <summary>
/// An in-memory IMergeDecisionStore.
/// </summary>
public class MergeDecisionSet : IMergeDecisionStore
{
	private readonly Dictionary<string, MergeDecision> _decisions = new Dictionary<string, MergeDecision>(StringComparer.Ordinal);

	private static string GetKey(string recordId, string fieldName) => $"{recordId}\n{fieldName}";

	public int Count => _decisions.Count;

	public MergeDecision GetDecision(string recordId, string fieldName)
	{
		if (_decisions.TryGetValue(GetKey(recordId, fieldName), out var decision))
		{
			return decision;
		}
		return null;
	}

	/// <summary>
	/// The decisions sorted by record Id, then field name, so saving them gives the same file for the same choices.
	/// </summary>
	public IReadOnlyList<MergeDecision> GetDecisions()
	{
		return _decisions.Values.OrderBy(x => x.RecordId, StringComparer.Ordinal).ThenBy(x => x.FieldName, StringComparer.Ordinal).ToList();
	}

	public void SetDecision(MergeDecision decision)
	{
		_decisions[GetKey(decision.RecordId, decision.FieldName)] = decision;
	}

	public bool RemoveDecision(string recordId, string fieldName)
	{
		return _decisions.Remove(GetKey(recordId, fieldName));
	}

	public void Clear()
	{
		_decisions.Clear();
	}

	public override string ToString() => $"[MergeDecisionSet] Count({Count})";

	public MergeDecisionSet()
	{
	}

	public MergeDecisionSet(IEnumerable<MergeDecision> decisions)
	{
		foreach (var decision in decisions)
		{
			if (decision != null)
			{
				SetDecision(decision);
			}
		}
	}
}
