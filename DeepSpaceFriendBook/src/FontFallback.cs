using System;
using System.Collections.Generic;
using TMPro;

namespace DeepSpaceFriendBook;

/// <summary>
/// 给手写字体补上回退字体：手写字体缺少某个字时，TMP 会继续从回退字体里找字形。
/// 只修改内存中的 TMP_FontAsset 回退表，不替换字体本身，也不改原版类。
/// </summary>
internal static class FontFallback
{
	internal static void Ensure()
	{
		try
		{
			FontLoader loader = FontLoader.Instance;
			if (loader == null)
			{
				return;
			}
			int added = 0;
			added += Add(loader.simplifiedChineseHandwrittenFont, loader.simplifiedChineseFont, loader.japaneseFont, loader.koreanFont, loader.notoSans);
			added += Add(loader.japaneseHandwrittenFont, loader.japaneseFont, loader.simplifiedChineseFont, loader.koreanFont, loader.notoSans);
			added += Add(loader.koreanHandwrittenFont, loader.koreanFont, loader.simplifiedChineseFont, loader.japaneseFont, loader.notoSans);
			added += Add(loader.caveat, loader.notoSans, loader.simplifiedChineseFont, loader.japaneseFont, loader.koreanFont);
			if (added > 0)
			{
				Log.Msg("手写字体回退已设置，共补充 " + added + " 项。");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("设置手写字体回退失败：" + ex.Message);
		}
	}

	private static int Add(TMP_FontAsset font, params TMP_FontAsset[] fallbacks)
	{
		if (font == null)
		{
			return 0;
		}
		if (font.fallbackFontAssetTable == null)
		{
			font.fallbackFontAssetTable = new List<TMP_FontAsset>();
		}
		int added = 0;
		foreach (TMP_FontAsset fallback in fallbacks)
		{
			if (fallback == null || fallback == font || font.fallbackFontAssetTable.Contains(fallback))
			{
				continue;
			}
			font.fallbackFontAssetTable.Add(fallback);
			added++;
		}
		return added;
	}
}
