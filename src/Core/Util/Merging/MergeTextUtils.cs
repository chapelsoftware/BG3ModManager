using DivinityModManager.Models.Merging;

using System.Security.Cryptography;
using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Splitting list-like field values and reading function-call items such as "SelectSpells(X,2)".
/// </summary>
public static class MergeTextUtils
{
	public const char ListSeparator = ';';

	/// <summary>
	/// Splits a ';'-separated value into trimmed, non-empty items. Separators inside parentheses don't split.
	/// </summary>
	public static List<string> SplitList(string value)
	{
		var items = new List<string>();
		if (String.IsNullOrEmpty(value))
		{
			return items;
		}

		var depth = 0;
		var start = 0;
		for (var i = 0; i < value.Length; i++)
		{
			var c = value[i];
			if (c == '(')
			{
				depth++;
			}
			else if (c == ')')
			{
				if (depth > 0)
				{
					depth--;
				}
			}
			else if (c == ListSeparator && depth == 0)
			{
				AddItem(items, value.Substring(start, i - start));
				start = i + 1;
			}
		}
		AddItem(items, value.Substring(start));
		return items;
	}

	private static void AddItem(List<string> items, string item)
	{
		item = item.Trim();
		if (item != "")
		{
			items.Add(item);
		}
	}

	public static string JoinList(IEnumerable<string> items) => String.Join(ListSeparator.ToString(), items);

	/// <summary>
	/// Reads "Name(arg1,arg2,...)" into the name and trimmed top-level arguments. False if the item isn't a function call.
	/// </summary>
	public static bool TryParseFunction(string item, out string name, out List<string> args)
	{
		name = "";
		args = new List<string>();
		if (String.IsNullOrEmpty(item))
		{
			return false;
		}

		var open = item.IndexOf('(');
		var close = item.LastIndexOf(')');
		if (open <= 0 || close < open)
		{
			return false;
		}

		name = item.Substring(0, open).Trim();
		var inner = item.Substring(open + 1, close - open - 1);
		var depth = 0;
		var start = 0;
		for (var i = 0; i < inner.Length; i++)
		{
			var c = inner[i];
			if (c == '(')
			{
				depth++;
			}
			else if (c == ')')
			{
				if (depth > 0)
				{
					depth--;
				}
			}
			else if (c == ',' && depth == 0)
			{
				args.Add(inner.Substring(start, i - start).Trim());
				start = i + 1;
			}
		}
		args.Add(inner.Substring(start).Trim());
		return name != "";
	}

	/// <summary>
	/// The function name plus the identifying arguments of a function-call item, or null if the item can't clash with others.
	/// </summary>
	public static string GetClashKey(string item, MergeListFieldRule rule)
	{
		if (rule == null || !TryParseFunction(item, out var name, out var args))
		{
			return null;
		}

		var positions = rule.FunctionClashKeys.FirstOrDefault(x => x.Function == name)?.Args ?? rule.ClashKeyArgs;
		if (positions == null || positions.Count == 0)
		{
			return null;
		}

		var keyArgs = positions.Select(i => i >= 0 && i < args.Count ? args[i] : "");
		return $"{name}({String.Join(",", keyArgs)})";
	}

	/// <summary>
	/// A lowercase hex SHA-256 of the UTF-8 text.
	/// </summary>
	public static string ComputeSha256(string text)
	{
		var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? ""));
		return Convert.ToHexString(bytes).ToLowerInvariant();
	}
}
