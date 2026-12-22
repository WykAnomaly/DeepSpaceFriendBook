using System;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSpaceFriendBook;

/// <summary>按 CustomUI 窗口根节点的首选高度收紧窗口，避免默认窗口留下大块空白。</summary>
internal static class WindowFit
{
	internal static void FitHeight(CustomUIWindow window)
	{
		if (window == null || window.Rect == null)
		{
			return;
		}
		try
		{
			float height = window.Rect.rect.height;
			LayoutRebuilder.ForceRebuildLayoutImmediate(window.Rect);
			float target = Mathf.Ceil(LayoutUtility.GetPreferredHeight(window.Rect));
			if (target <= 0f || float.IsNaN(target) || float.IsInfinity(target) || Mathf.Abs(target - height) < 0.5f)
			{
				return;
			}
			float width = window.Rect.rect.width;
			if (width <= 0f || float.IsNaN(width) || float.IsInfinity(width))
			{
				return;
			}
			if (Settings.Debug)
			{
				Log.Msg("窗口高度自适应：" + window.id + " " + height + " -> " + target);
			}
			window.SetSize(width, target);
			Vector2 position = window.Rect.anchoredPosition;
			position.y += (1f - window.Rect.pivot.y) * (height - target);
			window.Rect.anchoredPosition = position;
		}
		catch (Exception ex)
		{
			Log.Warn("窗口高度自适应失败：" + ex.Message);
		}
	}
}
