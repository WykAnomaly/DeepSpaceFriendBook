using System;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 登门后的住宅/店铺面板。住宅为只读招待桌；店铺接入 DrJackson 商店。
/// </summary>
internal static class VisitViews
{
	private static CustomUIWindow _window;
	private static Profile _profile;
	private static VisitKind _kind;

	internal static bool IsOpen => _window != null && _window.IsAlive;

	internal static void Open(Profile p, VisitKind kind)
	{
		Close();
		if (p == null)
		{
			return;
		}
		_profile = p;
		_kind = kind;
		try
		{
			if (kind == VisitKind.Home)
			{
				VisitLocation.SetBackground(VisitSystem.HomeKey(p));
				VisitLocation.ShowHomeComposition(p, VisitSystem.HomeGuest(p));
				OpenHome(p);
			}
			else
			{
				VisitLocation.SetBackground("dsfb_visit_shop");
				OpenShop(p);
			}
		}
		catch (Exception ex)
		{
			Log.Error("打开登门场景失败", ex);
			VisitSystem.ReturnToBook();
		}
	}

	private static void OpenHome(Profile p)
	{
		if (CustomUIManager.Instance == null)
		{
			VisitSystem.ReturnToBook();
			return;
		}
		Profile commissionTarget = CommissionSystem.HomeCounterTarget(p);
		if (commissionTarget != null)
		{
			CommissionSystem.OpenHomeCounter(commissionTarget);
		}
		HomeTableDisplay.Show(p, VisitSystem.HomeKey(p));
		CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("dsfb_visit_home", L10n.F("ui.visit.home_title", p.displayName), "meta");
		builder.SetSize(360f, 100f).SetPosition(new Vector2(0f, 8f)).SetCloseOnEscape(false);
		if (builder.Handle != null && builder.Handle.frame != null && builder.Handle.frame.closeButton != null)
		{
			builder.Handle.frame.closeButton.gameObject.SetActive(false);
		}
		RectTransform rect = builder.Handle?.Rect;
		if (rect != null)
		{
			// 固定在画面底部，只保留操作按钮；桌面物品由上方只读物品区承担。
			rect.anchorMin = new Vector2(0.5f, 0f);
			rect.anchorMax = new Vector2(0.5f, 0f);
			rect.pivot = new Vector2(0.5f, 0f);
			rect.anchoredPosition = new Vector2(0f, 8f);
		}
		builder.BeginRow(4f, TextAnchor.MiddleCenter);
		builder.AddButton(L10n.T("ui.visit.back"), VisitSystem.ReturnToBook);
		builder.AddButton(L10n.T("ui.visit.leave"), VisitSystem.LeaveScene);
		builder.End();
		_window = builder.Show();
	}

	private static void OpenShop(Profile p)
	{
		VisitShop.Open(p);
	}

	internal static void Close()
	{
		try
		{
			VisitShop.Close();
			VisitLocation.ClearHomeLayers();
			HomeTableDisplay.Close();
			CommissionSystem.CloseHomeCounter();
			if (_window != null && _window.IsAlive)
			{
				_window.Close();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("关闭登门面板失败：" + ex.Message);
		}
		_window = null;
		_profile = null;
	}
}
