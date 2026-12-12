using System;

namespace DeepSpaceFriendBook;

/// <summary>
/// 词条台词本地化：Localization/TraitLines.json。
/// id 形如 trait.&lt;traitId&gt;#&lt;variant&gt;，同一词条的多个条目为随机候选。
/// </summary>
internal static class TraitLines
{
	internal static string[] GetLines(string id)
	{
		string[] lines = Localization.PickLines("trait." + id);
		if (lines != null)
		{
			return lines;
		}
		string[] fallback = Localization.Group("trait.default");
		return fallback.Length > 0 ? fallback : new string[1] { "" };
	}

}
