using System;

namespace DeepSpaceFriendBook;

internal static class Json
{
	internal static bool Flag(string json, string key)
	{
		if (!string.IsNullOrEmpty(json))
		{
			return json.Contains("\"" + key + "\":true");
		}
		return false;
	}

	internal static int Int(string json, string key, int fallback)
	{
		if (string.IsNullOrEmpty(json))
		{
			return fallback;
		}
		string text = "\"" + key + "\":";
		int num = json.IndexOf(text, StringComparison.Ordinal);
		if (num < 0)
		{
			return fallback;
		}
		num += text.Length;
		int i;
		for (i = num; i < json.Length && (char.IsDigit(json[i]) || json[i] == '-'); i++)
		{
		}
		if (!int.TryParse(json.Substring(num, i - num), out var result))
		{
			return fallback;
		}
		return result;
	}
}
