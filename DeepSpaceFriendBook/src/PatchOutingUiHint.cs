using System;
using HarmonyLib;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 只在“特质列表”和“会客室/外出地点面板”这两个隐藏目标窗口里追加
/// “按{快捷键}显示/隐藏UI”提示；其他窗口不加。显示后顺带收紧会客室面板高度。
/// </summary>
[HarmonyPatch(typeof(CustomUIBuilder), nameof(CustomUIBuilder.Show))]
internal static class PatchOutingUiHint
{
	private const string HintElementId = "dsfb_hide_ui_hint";

	internal static void Prefix(CustomUIBuilder __instance)
	{
		try
		{
			if (__instance == null)
			{
				return;
			}
			CustomUIWindow window = __instance.Handle;
			if (window == null || window.root == null || !OutingUiVisibility.IsTargetWindow(window.id))
			{
				return;
			}
			if (window.root.GetComponent<OutingUiHintMarker>() != null)
			{
				return;
			}
			CustomUIManager manager = CustomUIManager.Instance;
			if (manager == null)
			{
				return;
			}
			CustomUIBuilder builder = new CustomUIBuilder(manager, window);
			builder.AddLabel(L10n.F("ui.hide_ui.hint", OutingUiVisibility.HotkeyLabel), HintElementId);
			CustomUIElement label = builder.Last;
			if (label != null && label.root != null)
			{
				label.root.transform.SetAsFirstSibling();
			}
			window.root.AddComponent<OutingUiHintMarker>();
		}
		catch (Exception ex)
		{
			Log.Warn("写入隐藏快捷键提示失败：" + ex.Message);
		}
	}

	internal static void Postfix(CustomUIBuilder __instance)
	{
		try
		{
			CustomUIWindow window = __instance?.Handle;
			if (window == null || window.id != "afterhour_location")
			{
				return;
			}
			MapUIManager map = MapUIManager.Instance;
			if (map == null || map.Current == null || map.Current.Id != "commission_room")
			{
				return;
			}
			WindowFit.FitHeight(window);
		}
		catch (Exception ex)
		{
			Log.Warn("会客室面板高度自适应失败：" + ex.Message);
		}
	}
}

/// <summary>标记该窗口已经写入过隐藏快捷键提示，避免重复注入。</summary>
public sealed class OutingUiHintMarker : MonoBehaviour
{
}
