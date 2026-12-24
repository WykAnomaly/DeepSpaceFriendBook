using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 串门名单是离开串门场景的唯一入口。原版 Esc 目标扫描会直接停用任意 PaperUI，
/// 即使串门名单已经禁用了关闭按钮；被这样藏起来后会没有返回/离开按钮可用。
/// 这里在该扫描刚藏起名单时立即恢复，并照常打开暂停菜单。其他 Esc 目标的关闭逻辑保持不变。
/// </summary>
[HarmonyPatch(typeof(StoreUIManager), "CloseTopmostEscapeTarget")]
internal static class PatchVisitBookEscape
{
	private static bool _wasVisible;

	[HarmonyPrefix]
	private static void Prefix()
	{
		MapUIManager map = MapUIManager.Instance;
		_wasVisible = VisitBook.IsVisible && map != null && map.Current != null && map.Current.Id == "visit";
	}

	[HarmonyPostfix]
	private static void Postfix(bool __result, StoreUIManager __instance)
	{
		try
		{
			if (!__result || !_wasVisible || VisitBook.IsVisible)
			{
				return;
			}
			if (!VisitBook.RestoreIfHidden())
			{
				return;
			}
			if (__instance != null && __instance.escapeUIManager != null)
			{
				__instance.escapeUIManager.OpenEscapeMenu();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("处理串门名单 Esc 保护失败：" + ex.Message);
		}
	}
}
