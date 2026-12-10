namespace DivinityModManager.Util.Merging;

/// <summary>
/// Keeps the merge patch at the end of the load order. If Compatibility Framework is active, it stays last, right after the patch,
/// since it applies its changes on top of whatever static data loads before it.
/// </summary>
public static class MergePatchOrder
{
	/// <summary>
	/// The order with the patch moved to the end, followed by Compatibility Framework. Everything else keeps its order.
	/// If the patch isn't in the order, the order is returned unchanged.
	/// </summary>
	public static List<T> PinPatch<T>(IEnumerable<T> order, Func<T, bool> isPatch, Func<T, bool> isCompatibilityFramework)
	{
		var items = order.ToList();
		if (!items.Any(isPatch))
		{
			return items;
		}
		return Pin(items, isPatch, isCompatibilityFramework);
	}

	private static List<T> Pin<T>(List<T> items, Func<T, bool> isPatch, Func<T, bool> isCompatibilityFramework)
	{
		var result = new List<T>(items.Count);
		var pinned = new List<T>();
		var last = new List<T>();
		foreach (var item in items)
		{
			if (isPatch(item))
			{
				pinned.Add(item);
			}
			else if (isCompatibilityFramework(item))
			{
				last.Add(item);
			}
			else
			{
				result.Add(item);
			}
		}
		result.AddRange(pinned);
		result.AddRange(last);
		return result;
	}

	/// <summary>
	/// True if the patch (when present) is already where PinPatch would put it.
	/// </summary>
	public static bool IsPinned<T>(IReadOnlyList<T> order, Func<T, bool> isPatch, Func<T, bool> isCompatibilityFramework)
	{
		var pinned = PinPatch(order, isPatch, isCompatibilityFramework);
		for (var i = 0; i < pinned.Count; i++)
		{
			if (!EqualityComparer<T>.Default.Equals(pinned[i], order[i]))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// The order the patch is built from: the load order as it will be once the patch is pinned (Compatibility Framework last),
	/// without the patch itself. This is the same whether or not the patch is in the order yet, so adding the patch after a build
	/// doesn't change the inputs.
	/// </summary>
	public static List<T> GetInputOrder<T>(IEnumerable<T> order, Func<T, bool> isPatch, Func<T, bool> isCompatibilityFramework)
	{
		return Pin(order.ToList(), isPatch, isCompatibilityFramework).Where(x => !isPatch(x)).ToList();
	}
}
