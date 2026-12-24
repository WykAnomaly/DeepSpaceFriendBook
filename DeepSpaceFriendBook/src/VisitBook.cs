using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 串门模式下的档案簿名单。使用与档案页相同的纸张风格；店铺与家分成独立名单，并保留档案簿的筛选和排序功能。
/// </summary>
internal static class VisitBook
{
	private const float Width = 1000f;
	private const float Height = 630f;
	private const int RowsPerPage = 5;
	private const float ListTop = 234f;
	private const float RowSpacing = 64f;

	private enum SortMode
	{
		MetTime,
		Favor,
		JobList
	}

	private static PaperUI _ui;
	private static VisitKind _kind = VisitKind.Shop;
	private static int _filter;
	private static SortMode _sortMode;
	private static bool _sortDescending;

	internal static bool IsVisible => _ui != null && _ui.IsAlive && _ui.IsVisible;

	internal static bool RestoreIfHidden()
	{
		try
		{
			PaperUI ui = _ui;
			if (ui == null || !ui.IsAlive)
			{
				return false;
			}
			if (!ui.IsVisible)
			{
				ui.Root.SetActive(true);
				PaperPanelFocusStamp.BumpPanel(ui.Root);
			}
			return ui.IsVisible;
		}
		catch (Exception ex)
		{
			Log.Warn("恢复串门名单失败：" + ex.Message);
			return false;
		}
	}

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
			BuildPages(ui);
			_ui = ui;
			ui.Show();
		}
		catch (Exception ex)
		{
			Log.Error("打开串门名单失败", ex);
		}
	}

	private static void Refresh()
	{
		try
		{
			PaperUI ui = _ui;
			if (ui == null || !ui.IsAlive)
			{
				return;
			}
			BuildPages(ui);
			ui.Rebuild();
		}
		catch (Exception ex)
		{
			Log.Error("刷新串门名单失败", ex);
		}
	}

	private static void BuildPages(PaperUI ui)
	{
		if (ui == null)
		{
			return;
		}
		ui.ResetBindings();
		ui.Data.pages.Clear();
		List<Profile> modeProfiles = new List<Profile>();
		foreach (Profile profile in VisitSystem.EligibleProfiles())
		{
			if (profile != null && IsModeAvailable(profile, _kind))
			{
				modeProfiles.Add(profile);
			}
		}
		List<Profile> profiles = new List<Profile>();
		foreach (Profile profile2 in modeProfiles)
		{
			if (MatchesFilter(profile2))
			{
				profiles.Add(profile2);
			}
		}
		profiles.Sort(CompareProfiles);
		if (profiles.Count == 0)
		{
			ui.AddPage("拜访名单");
			AddPageHeader(ui);
			string message = ((modeProfiles.Count == 0) ? L10n.T(_kind == VisitKind.Home ? "ui.visit.empty.home" : "ui.visit.empty.shop") : L10n.T("ui.visit.empty.filtered"));
			ui.AddText(60f, 300f, Width - 120f, 60f, message, "body", "visit_empty", "center", 22f);
			AddFooter(ui);
			return;
		}
		for (int offset = 0; offset < profiles.Count; offset += RowsPerPage)
		{
			ui.AddPage("拜访名单");
			AddPageHeader(ui);
			int count = Math.Min(RowsPerPage, profiles.Count - offset);
			for (int row = 0; row < count; row++)
			{
				AddProfileRow(ui, profiles[offset + row], row);
			}
			AddFooter(ui);
		}
	}

	private static void AddPageHeader(PaperUI ui)
	{
		AddHeader(ui);
		AddModeTabs(ui);
		AddFilterRow(ui);
		AddSortRow(ui);
		AddDivider(ui);
	}

	private static void AddHeader(PaperUI ui)
	{
		ui.AddText(0f, 24f, Width, 44f, L10n.T("ui.visit.title"), "serif_title", "visit_title", "center", 38f);
		ui.AddText(0f, 76f, Width, 24f, L10n.F("ui.visit.remaining", VisitSystem.Remaining), "body", "visit_remaining", "center", 18f);
	}

	private static void AddModeTabs(PaperUI ui)
	{
		AddModeTab(ui, VisitKind.Shop, 190f, 108f, 300f, 48f);
		AddModeTab(ui, VisitKind.Home, 510f, 108f, 300f, 48f);
	}

	private static void AddModeTab(PaperUI ui, VisitKind kind, float x, float y, float w, float h)
	{
		string text = L10n.T(kind == VisitKind.Home ? "ui.visit.mode.home" : "ui.visit.mode.shop");
		if (_kind == kind)
		{
			text = "【" + text + "】";
		}
		VisitKind target = kind;
		ui.AddButton(x, y, w, h, text, delegate
		{
			SelectKind(target);
		}, kind == VisitKind.Home ? "visit_tab_home" : "visit_tab_shop");
		if (ui.Last != null)
		{
			ui.Last.fontSize = 27f;
		}
		if (_kind == kind)
		{
			ui.AddLine(x, y + h + 1f, x + w, y + h + 1f, 2f, "#3b3327");
		}
	}

	private static void AddFilterRow(PaperUI ui)
	{
		float y = 164f;
		ui.AddText(40f, y + 3f, 54f, 24f, L10n.T("ui.visit.filter.title"), "caption", null, "left", 16f);
		for (int i = 0; i < 6; i++)
		{
			string text = FilterLabel(i);
			if (i == _filter)
			{
				text = "【" + text + "】";
			}
			int filter = i;
			ui.AddButton(98f + i * 138f, y, 130f, 26f, text, delegate
			{
				SelectFilter(filter);
			}, "visit_filter_" + i);
			if (ui.Last != null)
			{
				ui.Last.fontSize = 15f;
			}
		}
	}

	private static void AddSortRow(PaperUI ui)
	{
		float y = 194f;
		ui.AddText(40f, y + 3f, 54f, 24f, L10n.T("ui.visit.sort.title"), "caption", null, "left", 16f);
		AddSortModeButton(ui, SortMode.MetTime, 98f, y, 170f, "visit_sort_met");
		AddSortModeButton(ui, SortMode.Favor, 276f, y, 125f, "visit_sort_favor");
		AddSortModeButton(ui, SortMode.JobList, 409f, y, 215f, "visit_sort_job");
		AddSortDirectionButton(ui, ascending: true, 632f, y, 105f, "visit_sort_asc");
		AddSortDirectionButton(ui, ascending: false, 745f, y, 105f, "visit_sort_desc");
	}

	private static void AddSortModeButton(PaperUI ui, SortMode mode, float x, float y, float w, string id)
	{
		string text = SortModeLabel(mode);
		SortMode target = mode;
		ui.AddButton(x, y, w, 26f, text, delegate
		{
			SelectSort(target);
		}, id);
		if (ui.Last != null)
		{
			ui.Last.fontSize = 15f;
		}
	}

	private static void AddSortDirectionButton(PaperUI ui, bool ascending, float x, float y, float w, string id)
	{
		string text = SortDirectionLabel(ascending);
		ui.AddButton(x, y, w, 26f, text, delegate
		{
			SelectSortDirection(!ascending);
		}, id);
		if (ui.Last != null)
		{
			ui.Last.fontSize = 15f;
		}
	}

	private static void AddDivider(PaperUI ui)
	{
		ui.AddLine(40f, 226f, Width - 40f, 226f, 1f, "#8a7a63");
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

	private static void AddProfileRow(PaperUI ui, Profile p, int row)
	{
		float y = ListTop + row * RowSpacing;
		string faction = Names.FactionDisplayName(p.faction);
		string job = string.IsNullOrEmpty(p.jobId) ? "-" : Jobs.Name(p.jobId);
		string line = p.displayName + "　·　" + faction + "　·　" + job + "　·　" + L10n.F("ui.visit.favor", Favor.Format(p.favor));
		ui.AddText(60f, y, 680f, 32f, line, "body", "visit_row_" + p.id, "left", 20f);
		VisitKind kind = _kind;
		string buttonText = L10n.T(kind == VisitKind.Home ? "ui.visit.home" : "ui.visit.shop");
		ui.AddButton(780f, y, 180f, 32f, buttonText, delegate
		{
			VisitSystem.Begin(p, kind);
		}, "visit_go_" + p.id);
	}

	private static bool IsModeAvailable(Profile p, VisitKind kind)
	{
		return (kind == VisitKind.Home) ? VisitSystem.CanVisitHome(p) : VisitSystem.CanVisitShop(p);
	}

	private static bool MatchesFilter(Profile p)
	{
		if (p == null)
		{
			return false;
		}
		if (_filter == 0)
		{
			return true;
		}
		string faction = (_filter switch
		{
			1 => "FACTION_LOWER_LEVEL",
			2 => "FACTION_UPPER_LEVEL",
			3 => "FACTION_BLACK_MARKET",
			4 => "FACTION_REVOLUTION",
			5 => "FACTION_SECURITY",
			_ => "",
		});
		return p.faction == faction;
	}

	private static int CompareProfiles(Profile a, Profile b)
	{
		int primary = 0;
		switch (_sortMode)
		{
		case SortMode.Favor:
			primary = a.favor.CompareTo(b.favor);
			if (primary != 0)
			{
				return _sortDescending ? (-primary) : primary;
			}
			break;
		case SortMode.JobList:
			primary = CompareJobListOrder(a, b);
			if (primary != 0)
			{
				return primary;
			}
			break;
		default:
			primary = CompareMetDayOrder(a, b);
			if (primary != 0)
			{
				return primary;
			}
			break;
		}
		if (a.favor != b.favor)
		{
			return b.favor.CompareTo(a.favor);
		}
		int metOrder = CompareMetDayAscending(a, b);
		if (metOrder != 0)
		{
			return metOrder;
		}
		return string.CompareOrdinal(a.displayName, b.displayName);
	}

	private static int CompareMetDayOrder(Profile a, Profile b)
	{
		bool knownA = a.metDay > 0;
		bool knownB = b.metDay > 0;
		if (knownA != knownB)
		{
			return knownA ? (-1) : 1;
		}
		int order = a.metDay.CompareTo(b.metDay);
		return _sortDescending ? (-order) : order;
	}

	private static int CompareMetDayAscending(Profile a, Profile b)
	{
		bool knownA = a.metDay > 0;
		bool knownB = b.metDay > 0;
		if (knownA != knownB)
		{
			return knownA ? (-1) : 1;
		}
		return a.metDay.CompareTo(b.metDay);
	}

	private static int CompareJobListOrder(Profile a, Profile b)
	{
		int orderA = Jobs.ListOrder(a.jobId);
		int orderB = Jobs.ListOrder(b.jobId);
		bool knownA = orderA != int.MaxValue;
		bool knownB = orderB != int.MaxValue;
		if (knownA != knownB)
		{
			return knownA ? (-1) : 1;
		}
		int order = orderA.CompareTo(orderB);
		return _sortDescending ? (-order) : order;
	}

	private static string FilterLabel(int f)
	{
		return f switch
		{
			1 => L10n.T("ui.ee1e1548899d"),
			2 => L10n.T("ui.25d952fdc9a1"),
			3 => L10n.T("ui.252ad49f0d60"),
			4 => L10n.T("ui.847f1996a032"),
			5 => L10n.T("ui.ab8fb8d28cd3"),
			_ => L10n.T("ui.bafb97cd5327"),
		};
	}

	private static string SortModeText(SortMode mode)
	{
		return mode switch
		{
			SortMode.Favor => L10n.T("ui.archive.sort.favor"),
			SortMode.JobList => L10n.T("ui.archive.sort.job"),
			_ => L10n.T("ui.archive.sort.met"),
		};
	}

	private static string SortModeLabel(SortMode mode)
	{
		string text = SortModeText(mode);
		return (_sortMode == mode) ? ("【" + text + "】") : text;
	}

	private static string SortDirectionLabel(bool ascending)
	{
		string text = L10n.T(ascending ? "ui.archive.sort.asc" : "ui.archive.sort.desc");
		return (_sortDescending == !ascending) ? ("【" + text + "】") : text;
	}

	private static void SelectKind(VisitKind kind)
	{
		if (_kind == kind)
		{
			return;
		}
		_kind = kind;
		Log.Msg("串门名单分类：" + (kind == VisitKind.Home ? "家" : "店铺"));
		Refresh();
	}

	private static void SelectFilter(int filter)
	{
		if (_filter == filter)
		{
			return;
		}
		_filter = filter;
		Log.Msg("串门名单筛选：" + FilterLabel(filter));
		Refresh();
	}

	private static void SelectSort(SortMode mode)
	{
		if (_sortMode == mode)
		{
			return;
		}
		_sortMode = mode;
		Log.Msg("串门名单排序：" + SortModeText(mode) + " / " + (_sortDescending ? "倒序" : "正序"));
		Refresh();
	}

	private static void SelectSortDirection(bool descending)
	{
		if (_sortDescending == descending)
		{
			return;
		}
		_sortDescending = descending;
		Log.Msg("串门名单排序方向：" + (descending ? "倒序" : "正序"));
		Refresh();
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
