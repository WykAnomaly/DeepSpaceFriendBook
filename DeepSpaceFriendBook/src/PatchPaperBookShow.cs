using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 原版书籍物品直接通过 PaperBookRegistry.Open 打开，不经过 Notebook.Show。
/// PaperUI.Show 同时覆盖首次创建和隐藏后重开，在显示前刷新一次档案数据。
/// </summary>
[HarmonyPatch(typeof(PaperUI), "Show")]
internal static class PatchPaperBookShow
{
	internal static void Prefix(PaperUI __instance)
	{
		try
		{
			if (__instance != null && string.Equals(__instance.Id, Notebook.FullId, StringComparison.Ordinal))
			{
				Notebook.PrepareForOpen();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("打开前刷新档案簿失败：" + ex.Message);
		}
	}
}
