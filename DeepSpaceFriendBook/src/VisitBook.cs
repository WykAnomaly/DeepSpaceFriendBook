using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 串门模式下的档案簿名单。使用与档案页相同的纸张风格，但不显示电话、删除等功能。
/// </summary>
internal static class VisitBook
{
	private const float Width = 1000f;
	private const float Height = 630f;
	private const int RowsPerPage = 4;

	private static PaperUI _ui;

	internal static void Open()
	{
		try
		{
			Close();
			PaperUI ui = PaperUI.Create("dsfb_visit_book", "dossier_paper", Width, Height, Const.ModId);
			if (ui == null)
			{
				return;
			}
			ui.Data.designWidth = Width;
			ui.Data.designHeight = Height;
			ui.SetChrome(close: false, zoom: false, flip: false, pageIndicator: true);
			List<Profile> profiles = VisitSystem.EligibleProfiles();
			if (profiles.Count == 0)
			{
				ui.AddPage("拜访名单");
				AddHeader(ui);
				ui.AddText(50f, 230f, Width - 100f, 50f, L10n.T("ui.visit.empty"), "body", "visit_empty", "center", 24f);
				AddFooter(ui);
			}
			else
			{
				for (int offset = 0; offset < profiles.Count; offset += RowsPerPage)
				{
					ui.AddPage("拜访名单");
					AddHeader(ui);
					for (int row = 0; row < RowsPerPage && offset + row < profiles.Count; row++)
					{
						AddProfileRow(ui, profiles[offset + row], row, offset + row);
					}
					AddFooter(ui);
				}
			}
			_ui = ui;
			ui.Show();
		}
		catch (Exception ex)
		{
			Log.Error("打开串门名单失败", ex);
		}
	}

	private static void AddHeader(PaperUI ui)
	{
		ui.AddText(0f, 70f, Width, 44f, L10n.T("ui.visit.title"), "serif_title", "visit_title", "center", 38f);
		ui.AddText(0f, 120f, Width, 24f, L10n.F("ui.visit.remaining", VisitSystem.Remaining), "body", "visit_remaining", "center", 18f);
	}

	private static void AddFooter(PaperUI ui)
	{
		ui.AddButton(40f, Height - 80f, 150f, 34f, L10n.T("ui.visit.leave"), VisitSystem.LeaveScene, "visit_leave");
		ui.AddButton(Width - 140f, Height - 80f, 44f, 34f, "‹", delegate
		{
			ui.FlipLeft();
		}, "visit_prev");
		ui.AddButton(Width - 90f, Height - 80f, 44f, 34f, "›", delegate
		{
			ui.FlipRight();
		}, "visit_next");
	}

	private static void AddProfileRow(PaperUI ui, Profile p, int row, int index)
	{
		float y = 175f + row * 92f;
		string faction = Names.FactionDisplayName(p.faction);
		string job = string.IsNullOrEmpty(p.jobId) ? "-" : Jobs.Name(p.jobId);
		string line = p.displayName + "　·　" + faction + "　·　" + job + "　·　" + L10n.F("ui.visit.favor", Favor.Format(p.favor));
		ui.AddText(60f, y, 520f, 28f, line, "body", "visit_row_" + index, "left", 20f);
		ui.AddText(60f, y + 30f, 520f, 22f, L10n.T("ui.visit.row_hint"), "caption", "visit_hint_" + index, "left", 15f);
		float buttonX = 610f;
		if (VisitSystem.CanVisitHome(p))
		{
			ui.AddButton(buttonX, y, 160f, 30f, L10n.T("ui.visit.home"), delegate
			{
				VisitSystem.Begin(p, VisitKind.Home);
			}, "visit_home_" + index);
			buttonX += 170f;
		}
		if (VisitSystem.CanVisitShop(p))
		{
			ui.AddButton(buttonX, y, 160f, 30f, L10n.T("ui.visit.shop"), delegate
			{
				VisitSystem.Begin(p, VisitKind.Shop);
			}, "visit_shop_" + index);
		}
	}

	internal static void Close()
	{
		try
		{
			if (_ui != null)
			{
				PaperUI ui = _ui;
				_ui = null;
				ui.Close();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("关闭串门名单失败：" + ex.Message);
		}
	}
}
