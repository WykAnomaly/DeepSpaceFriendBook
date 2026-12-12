using System;

namespace DeepSpaceFriendBook;

/// <summary>
/// 对话本地化：Localization/DialogueLines.json。
/// id 形如 dialogue.&lt;key&gt;#&lt;variant&gt;，同一 key 的多个条目为随机候选。
/// </summary>
internal static class Lines
{
	internal static string[] GetLines(string key)
	{
		string[] lines = Localization.PickLines("dialogue." + key);
		return lines ?? new string[1] { key };
	}

	internal static string Get(string key)
	{
		return string.Join("\n", GetLines(key));
	}

	internal static string GetFormat(string key, params object[] args)
	{
		string text = Get(key);
		try
		{
			return string.Format(text, args);
		}
		catch
		{
			return text;
		}
	}

	internal static string Hint(string prefixKey, string hintKey)
	{
		string prefix = Get(prefixKey);
		string hint = "<i>" + Get(hintKey) + "</i>";
		return string.IsNullOrWhiteSpace(prefix) || prefix == prefixKey ? hint : (prefix + " " + hint);
	}


}
