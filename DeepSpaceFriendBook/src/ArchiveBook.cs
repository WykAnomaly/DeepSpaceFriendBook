using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

internal static class ArchiveBook
{
	private const int RowsPerPage = 4;

	private const string Ink = "#3b3327";

	private const string Red = "#a8322a";

	private const string Faint = "#8a7a63";

	private const string ActionPrefix = "rr_del_";

	private const string CancelPrefix = "rr_cancel_";

	private const string CallPrefix = "rr_call_";

	private const string FilePrefix = "rr_file_";

	private const string UncallPrefix = "rr_uncall_";

	private const string FilterPrefix = "rr_filter_";

	private const string TestPrefix = "rr_test_";

	private const string CommissionPrefix = "rr_comm_";

	internal const string GotoPrefix = "rr_goto_";

	private const string SortMetAction = "rr_sort_met";

	private const string SortFavorAction = "rr_sort_favor";

	private const string SortJobAction = "rr_sort_job";

	private const string SortAscAction = "rr_sort_asc";

	private const string SortDescAction = "rr_sort_desc";

	private enum SortMode
	{
		MetTime,
		Favor,
		JobList
	}

	private sealed class OrderSectionLink
	{
		internal string Title;

		internal int Page;
	}

	private static int _filter;

	private static string _confirming;

	private static SortMode _sortMode;

	private static bool _sortDescending;

	internal static void Fill(PaperBookData data)
	{
		if (data == null)
		{
			return;
		}
		try
		{
			data.pages.Clear();
			List<Profile> list = Sorted();
			if (Settings.Debug)
			{
				Log.Msg("档案簿刷新：写入 " + list.Count + " 位熟客（注册表 " + Registry.Count + " 份）");
			}
			int rosterStart = data.pages.Count;
			if (list.Count == 0)
			{
				AddEmptyPage(data);
			}
			else
			{
				for (int i = 0; i < list.Count; i += 4)
				{
					PaperPageData paperPageData = new PaperPageData();
					paperPageData.name = "Page " + (data.pages.Count + 1);
					AddHeader(paperPageData);
					for (int j = 0; j < 4 && i + j < list.Count; j++)
					{
						AddRow(paperPageData, list[i + j], j);
					}
					data.pages.Add(paperPageData);
				}
			}
			List<OrderSectionLink> orderLinks = AddOrderCatalogPages(data);
			int guideIndex = ArchiveGuide.AddPages(data);
			int testPage = -1;
			if (Settings.TestMode)
			{
				int beforeTest = data.pages.Count;
				AddTestPage(data);
				if (data.pages.Count > beforeTest)
				{
					testPage = beforeTest;
				}
			}
			// 目录按钮与页码都按最终的双开页编号；单页内容先照常生成，最后再两页一拼。
			int rosterPage = ArchiveSpreadLayout.ToSpreadPage(rosterStart + 1);
			foreach (OrderSectionLink link in orderLinks)
			{
				link.Page = ArchiveSpreadLayout.ToSpreadPage(link.Page + 1);
			}
			int finalTestPage = testPage >= 0 ? ArchiveSpreadLayout.ToSpreadPage(testPage + 1) : -1;
			int finalGuidePage = guideIndex >= 0 ? ArchiveSpreadLayout.ToSpreadPage(guideIndex + 1) : -1;
			PaperPageData indexPage = BuildIndexPage(rosterPage, orderLinks, finalTestPage, finalGuidePage);
			data.pages.Insert(0, indexPage);
			ArchiveSpreadLayout.Pack(data);
			for (int i = 1; i < data.pages.Count; i++)
			{
				data.pages[i].elements.Add(Button(GotoPrefix + "0", 4f, 14f, 38f, 16f, L10n.T("ui.archive.directory")));
			}
		}
		catch (Exception ex)
		{
			Log.Error("生成档案页失败", ex);
		}
	}

	private static List<Profile> Sorted()
	{
		List<Profile> list = new List<Profile>();
		foreach (Profile item in Registry.All)
		{
			if (MatchesFilter(item))
			{
				list.Add(item);
			}
		}
		list.Sort(CompareProfiles);
		return list;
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
				return _sortDescending ? -primary : primary;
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
			return knownA ? -1 : 1;
		}
		int order = a.metDay.CompareTo(b.metDay);
		return _sortDescending ? -order : order;
	}

	private static int CompareMetDayAscending(Profile a, Profile b)
	{
		bool knownA = a.metDay > 0;
		bool knownB = b.metDay > 0;
		if (knownA != knownB)
		{
			return knownA ? -1 : 1;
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
			return knownA ? -1 : 1;
		}
		int order = orderA.CompareTo(orderB);
		return _sortDescending ? -order : order;
	}

	private static void AddEmptyPage(PaperBookData data)
	{
		PaperPageData paperPageData = new PaperPageData();
		paperPageData.name = "Page 1";
		AddHeader(paperPageData);
		paperPageData.elements.Add(Text(24f, 176f, 266f, 60f, (_filter == 0) ? L10n.T("ui.e6d1bd388a0f") : L10n.T("ui.2e657ba01516"), "body", "center", "#8a7a63", 9f));
		data.pages.Add(paperPageData);
	}

	private static PaperPageData BuildIndexPage(int rosterPage, List<OrderSectionLink> orderLinks, int testPage, int guidePage)
	{
		PaperPageData paperPageData = new PaperPageData();
		paperPageData.name = "Index";
		paperPageData.elements.Add(Text(16f, 14f, 254f, 26f, L10n.T("ui.archive.index_title"), "serif_title", "center", "#3b3327"));
		paperPageData.elements.Add(Line(24f, 44f, 290f, 44f));
		try
		{
			float y = 50f;
			bool roomAvailable = PlayerStore.Instance != null && PlayerStore.Instance.isAfterhoursIntroduced && AfterhourLocation.Get("commission_room") != null && CommissionRoomUnlock.Unlocked;
			if (roomAvailable)
			{
				paperPageData.elements.Add(Button("rr_room_enter", 50f, y, 214f, 24f, L10n.T("ui.commission.room_direct_enter")));
				y += 30f;
				paperPageData.elements.Add(Text(20f, y, 274f, 16f, L10n.T("ui.commission.room_hint"), "caption", "center", "#3b3327", 7f));
				y += 17f;
				paperPageData.elements.Add(Text(20f, y, 274f, 26f, L10n.T("ui.commission.room_direct_hint"), "caption", "center", "#8a7a63", 6.5f));
				y += 30f;
			}
			paperPageData.elements.Add(Text(20f, y, 274f, 14f, SalonSystem.ArchiveSummary(), "caption", "left", "#8a7a63", 6.3f));
			y += 16f;
			AddSectionTitle(paperPageData, ref y, L10n.T("ui.archive.reservation_title"));
			List<Profile> reservations = NightOuting.TodayReservations();
			if (reservations.Count == 0)
			{
				paperPageData.elements.Add(Text(20f, y, 274f, 14f, L10n.T("ui.archive.reservation_empty"), "caption", "center", "#8a7a63", 7f));
				y += 16f;
			}
			else
			{
				int count = Math.Min(3, reservations.Count);
				for (int i = 0; i < count; i++)
				{
					Profile profile = reservations[i];
					string location = "";
					try
					{
						NightLocation nightLocation = NightOuting.FindLocation(profile.nightInviteLocation);
						location = nightLocation?.Title ?? profile.nightInviteLocation ?? "";
					}
					catch
					{
					}
					paperPageData.elements.Add(Text(24f, y, 266f, 14f, L10n.F("ui.archive.reservation_row", i + 1, profile.displayName, location), "body", "left", "#3b3327", 7.2f));
					y += 15f;
				}
			}
			y += 4f;
			AddSectionTitle(paperPageData, ref y, L10n.T("ui.archive.jump_title"));
			bool hasGuide = guidePage >= 0;
			bool hasTest = testPage >= 0;
			if (hasGuide && hasTest)
			{
				// 测试模式下这一行要放三个入口，缩小按钮和字号，避免把目录页挤出纸面。
				paperPageData.elements.Add(Button(GotoPrefix + rosterPage, 20f, y, 86f, 16f, DirectoryPageLabel(L10n.T("ui.archive.directory.roster"), rosterPage), 6.5f));
				paperPageData.elements.Add(Button(GotoPrefix + guidePage, 112f, y, 86f, 16f, DirectoryPageLabel(L10n.T("ui.guide.index.title"), guidePage), 6.5f));
				paperPageData.elements.Add(Button(GotoPrefix + testPage, 204f, y, 86f, 16f, DirectoryPageLabel(L10n.T("ui.archive.directory.test"), testPage), 6.5f));
			}
			else
			{
				paperPageData.elements.Add(Button(GotoPrefix + rosterPage, 20f, y, 130f, 16f, DirectoryPageLabel(L10n.T("ui.archive.directory.roster"), rosterPage)));
				if (hasGuide)
				{
					paperPageData.elements.Add(Button(GotoPrefix + guidePage, 164f, y, 130f, 16f, DirectoryPageLabel(L10n.T("ui.guide.index.title"), guidePage)));
				}
				else if (hasTest)
				{
					paperPageData.elements.Add(Button(GotoPrefix + testPage, 164f, y, 130f, 16f, DirectoryPageLabel(L10n.T("ui.archive.directory.test"), testPage)));
				}
			}
			y += 20f;
			if (orderLinks != null && orderLinks.Count > 0)
			{
				paperPageData.elements.Add(Text(20f, y, 274f, 12f, L10n.T("ui.archive.directory.orders"), "caption", "left", "#3b3327", 7.5f));
				y += 14f;
				for (int i = 0; i < orderLinks.Count; i++)
				{
					OrderSectionLink link = orderLinks[i];
					int column = i % 2;
					float x = ((column == 0) ? 20f : 164f);
					paperPageData.elements.Add(Button(GotoPrefix + link.Page, x, y, 130f, 16f, DirectoryPageLabel(link.Title, link.Page)));
					if (column == 1 || i == orderLinks.Count - 1)
					{
						y += 20f;
					}
				}
				y += 2f;
			}
			else
			{
				y += 6f;
			}
			AddSectionTitle(paperPageData, ref y, L10n.T("ui.archive.sort.title"));
			paperPageData.elements.Add(Button(SortMetAction, 20f, y, 88f, 16f, SortModeLabel(SortMode.MetTime)));
			paperPageData.elements.Add(Button(SortFavorAction, 110f, y, 88f, 16f, SortModeLabel(SortMode.Favor)));
			paperPageData.elements.Add(Button(SortJobAction, 200f, y, 88f, 16f, SortModeLabel(SortMode.JobList)));
			y += 20f;
			paperPageData.elements.Add(Button(SortAscAction, 20f, y, 88f, 16f, SortDirectionLabel(ascending: true)));
			paperPageData.elements.Add(Button(SortDescAction, 110f, y, 88f, 16f, SortDirectionLabel(ascending: false)));
			y += 20f;
			try
			{
				TradeTraits.Summary trade = TradeTraits.Current();
				if (!trade.HasAny)
				{
					PaperElementData tradeNone = Text(20f, y, 274f, 11f, L10n.T("ui.archive.trade.none"), "body", "left", "#3b3327", 6.3f);
					tradeNone.wrap = false;
					paperPageData.elements.Add(tradeNone);
				}
				else
				{
					string favorText = L10n.F("ui.archive.trade.favor", Favor.Format(trade.InitialFavor), Favor.Format(trade.VisitFavor), Favor.Format(trade.DealFavor), Favor.Format(trade.CrimeReductionPercent));
					if (trade.PhilanthropistLevel > 0)
					{
						favorText += L10n.F("ui.archive.trade.philanthropist_suffix", Favor.Format(trade.PhilanthropistLevel * 5f));
					}
					if (trade.ImmunityLevel > 0)
					{
						favorText += L10n.F("ui.archive.trade.immunity_suffix", TraitDaily.ImmunityRemaining(trade.ImmunityLevel));
					}
					float favorFontSize = 6.3f;
					if (trade.PhilanthropistLevel > 0 && trade.ImmunityLevel > 0)
					{
						favorFontSize = 5.2f;
					}
					else if (trade.PhilanthropistLevel > 0 || trade.ImmunityLevel > 0)
					{
						favorFontSize = 5.8f;
					}
					PaperElementData tradeFavor = Text(20f, y, 274f, 11f, favorText, "body", "left", "#3b3327", favorFontSize);
					tradeFavor.wrap = false;
					paperPageData.elements.Add(tradeFavor);
					PaperElementData tradeBudget = Text(20f, y + 12f, 274f, 11f, L10n.F("ui.archive.trade.budget", Favor.Format(trade.LowerBudgetPercent), Favor.Format(trade.UpperBudgetPercent), Favor.Format(trade.BlackMarketBudgetPercent), Favor.Format(trade.SecurityBudgetPercent), Favor.Format(trade.RevolutionBudgetPercent)), "body", "left", "#3b3327", 6.3f);
					tradeBudget.wrap = false;
					paperPageData.elements.Add(tradeBudget);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("生成交易特质加成摘要失败：" + ex.Message);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("生成档案目录页失败：" + ex.Message);
		}
		return paperPageData;
	}

	private static void AddSectionTitle(PaperPageData page, ref float y, string title)
	{
		page.elements.Add(Text(20f, y, 274f, 14f, title, "body", "left", "#3b3327", 9f));
		y += 18f;
	}

	internal static string DirectoryPageLabel(string title, int pageIndex)
	{
		return L10n.F("ui.archive.directory.page", title, pageIndex + 1);
	}

	private static string SortModeLabel(SortMode mode)
	{
		string text;
		switch (mode)
		{
		case SortMode.Favor:
			text = L10n.T("ui.archive.sort.favor");
			break;
		case SortMode.JobList:
			text = L10n.T("ui.archive.sort.job");
			break;
		default:
			text = L10n.T("ui.archive.sort.met");
			break;
		}
		return (_sortMode == mode) ? ("【" + text + "】") : text;
	}

	private static string SortDirectionLabel(bool ascending)
	{
		string text = L10n.T(ascending ? "ui.archive.sort.asc" : "ui.archive.sort.desc");
		return (_sortDescending == !ascending) ? ("【" + text + "】") : text;
	}

	private static List<OrderSectionLink> AddOrderCatalogPages(PaperBookData data)
	{
		List<OrderSectionLink> links = new List<OrderSectionLink>();
		try
		{
			foreach (SideJobTemplates.CatalogSection section in SideJobTemplates.Catalog())
			{
				int firstPage = data.pages.Count;
				int pages = Math.Max(1, (section.Lines.Count + 8) / 9);
				for (int pageIndex = 0; pageIndex < pages; pageIndex++)
				{
					PaperPageData paperPageData = new PaperPageData();
					paperPageData.name = "Order " + section.SideJobId + " " + (pageIndex + 1);
					AddHeader(paperPageData);
					string title = ((pages > 1) ? (L10n.F("ui.519e4b07f7a8", section.Title) + " (" + (pageIndex + 1) + "/" + pages + ")") : L10n.F("ui.519e4b07f7a8", section.Title));
					paperPageData.elements.Add(Text(20f, 70f, 274f, 16f, title, "body", "center", "#3b3327", 10f));
					paperPageData.elements.Add(Line(24f, 90f, 290f, 90f));
					int start = pageIndex * 9;
					int count = Math.Min(9, section.Lines.Count - start);
					for (int i = 0; i < count; i++)
					{
						SideJobTemplates.CatalogLine line = section.Lines[start + i];
						paperPageData.elements.Add(Text(28f, 100f + (float)i * 18f, 258f, 15f, line.Code + "   " + line.Label, "body", "left", "#3b3327", 9f));
					}
					if (pageIndex == pages - 1)
					{
						paperPageData.elements.Add(Text(20f, 108f + (float)count * 18f, 274f, 24f, section.Note, "caption", "center", "#8a7a63", 6.5f));
					}
					data.pages.Add(paperPageData);
				}
				links.Add(new OrderSectionLink
				{
					Title = section.Title,
					Page = firstPage
				});
			}
		}
		catch (Exception ex)
		{
			Log.Error("生成电话订货表失败", ex);
		}
		return links;
	}

	private static void AddTestPage(PaperBookData data)
	{
		try
		{
			AddTestPage(data, 1);
			AddTestPage(data, 2);
		}
		catch (Exception ex)
		{
			Log.Error("生成快速测试页失败", ex);
		}
	}

	private static void AddTestPage(PaperBookData data, int part)
	{
		bool second = part == 2;
		PaperPageData paperPageData = new PaperPageData();
		paperPageData.name = second ? "Test 2" : "Test";
		paperPageData.elements.Add(Text(16f, 14f, 254f, 26f, L10n.T(second ? "ui.test.page2_title" : "ui.8af5f84d2013"), "serif_title", "center", "#3b3327"));
		paperPageData.elements.Add(Line(24f, 44f, 290f, 44f));
		paperPageData.elements.Add(Text(20f, 50f, 274f, 22f, L10n.T(second ? "ui.test.page2_hint" : "ui.271216434555"), "caption", "center", "#8a7a63", 6.5f));
		if (!second)
		{
			AddTestButton(paperPageData, "rr_test_sidejob", 78f, L10n.F("ui.4c7c7cde7800", QuickTest.SideJobLabel()));
			AddTestButton(paperPageData, "rr_test_experience", 108f, L10n.F("ui.cd6a20986afa", QuickTest.ExperienceLabel()));
			AddTestButton(paperPageData, "rr_test_spawn", 138f, L10n.T("ui.c046d95eb20d"));
			AddTestButton(paperPageData, "rr_test_favor", 168f, L10n.T("ui.c428af575b37"));
			AddTestButton(paperPageData, "rr_test_side", 198f, L10n.T("ui.0064e5101012"));
			AddTestButton(paperPageData, "rr_test_exp", 228f, L10n.T("ui.4109d8a7e06c"));
			AddTestButton(paperPageData, "rr_test_delivery", 258f, L10n.T("ui.test.delivery_now"));
		}
		else
		{
			AddTestButton(paperPageData, "rr_test_book", 78f, L10n.T("ui.14b919123fc9"));
			AddTestButton(paperPageData, "rr_test_export", 108f, L10n.T("ui.b966d40cb75d"));
			AddTestButton(paperPageData, "rr_test_invite", 138f, L10n.T("ui.25b535739caa"));
			AddTestButton(paperPageData, "rr_test_commission", 168f, L10n.T("ui.test.commission_start"));
			AddTestButton(paperPageData, "rr_test_commission_target", 198f, L10n.T("ui.test.commission_target"));
			AddTestButton(paperPageData, "rr_test_reroll_traits", 228f, L10n.T("ui.test.reroll_all_traits"));
			AddTestButton(paperPageData, "rr_test_convert_foodbank", 258f, L10n.T("ui.test.conversion_food_bank_supplier"));
		}
		data.pages.Add(paperPageData);
	}

	private static void AddTestButton(PaperPageData page, string action, float y, string label)
	{
		page.elements.Add(new PaperElementData
		{
			type = "button",
			action = action,
			x = 50f,
			y = y,
			w = 214f,
			h = 22f,
			style = "button",
			fontSize = 8f,
			text = label
		});
	}

	internal static void AddHeader(PaperPageData page)	{
		page.elements.Add(Text(16f, 14f, 254f, 26f, L10n.T("ui.ad15ebc1cf23"), "serif_title", "center", "#3b3327"));
		page.elements.Add(Line(24f, 44f, 290f, 44f));
		float num = 20f;
		for (int i = 0; i < 6; i++)
		{
			string text = FilterLabel(i) + " " + CountForFilter(i);
			if (i == _filter)
			{
				text = "【" + text + "】";
			}
			page.elements.Add(Button("rr_filter_" + i, num, 48f, 43f, 15f, text, 7f));
			num += 45f;
		}
		if (!string.IsNullOrEmpty(_confirming))
		{
			Profile profile = Registry.Get(_confirming);
			if (profile != null)
			{
				page.elements.Add(Text(20f, 64f, 274f, 12f, L10n.F("ui.ecf121613ec7", profile.displayName, Pron.He(profile)), "caption", "center", "#a8322a", 6.5f));
			}
		}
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

	private static bool MatchesFilter(Profile p)
	{
		if (p == null || p.trades == 0)
		{
			return false;
		}
		if (_filter == 0)
		{
			return true;
		}
		return string.Equals(p.faction, FactionOfFilter(_filter), StringComparison.Ordinal);
	}

	private static string FactionOfFilter(int f)
	{
		return f switch
		{
			1 => "FACTION_LOWER_LEVEL",
			2 => "FACTION_UPPER_LEVEL",
			3 => "FACTION_BLACK_MARKET",
			4 => "FACTION_REVOLUTION",
			5 => "FACTION_SECURITY",
			_ => "",
		};
	}

	/// <summary>对应阵营筛选按钮上显示的熟客数量；口径与名单一致（已有成交记录的熟客）。</summary>
	private static int CountForFilter(int f)
	{
		string faction = FactionOfFilter(f);
		int count = 0;
		foreach (Profile profile in Registry.All)
		{
			if (profile == null || profile.trades == 0)
			{
				continue;
			}
			if (f == 0 || string.Equals(profile.faction, faction, StringComparison.Ordinal))
			{
				count++;
			}
		}
		return count;
	}

	private static void AddRow(PaperPageData page, Profile p, int index)
	{
		float num = 74f + (float)index * 76f;
		float num2 = (string.IsNullOrEmpty(_confirming) ? 0f : 14f);
		num += num2;
		string color = "#3b3327";
		float fontSize = ((p.displayName.Length > 10) ? 8f : ((p.displayName.Length > 7) ? 10f : 12f));
		page.elements.Add(Text(24f, num, 196f, 18f, p.displayName, "handwritten", "left", color, fontSize));
		string text = Names.FactionDisplayName(p.faction) + "・" + Jobs.Name(p.jobId) + "\u3000" + L10n.T("ui.eb6af1eb0d5a") + " " + Favor.Format(p.favor) + "\u3000" + StatusText(p);
		page.elements.Add(Text(24f, num + 19f, 198f, 13f, text, "caption", "left", color, 7f));
		string text2 = L10n.T("ui.a990159868ff") + " " + p.visits + "\u3000" + L10n.T("ui.6d8d1d738a57") + " " + p.trades + ("\u3000" + L10n.T("ui.91efa1dbba71") + " " + p.gracePoints) + ((p.phoneNumber > 0) ? ("\u3000" + L10n.T("ui.53e8684fa21e") + " " + p.phoneNumber) : "");
		page.elements.Add(Text(24f, num + 33f, 198f, 13f, text2, "caption", "left", color, 7f));
		page.elements.Add(Text(24f, num + 47f, 198f, 12f, Traits.DisplayLine(p), "caption", "left", color, 6.5f));
		if (p.favoriteSongKnown && !string.IsNullOrEmpty(p.favoriteSongId))
		{
			page.elements.Add(Text(24f, num + 60f, 198f, 11f, L10n.F("ui.favorite_song", SongCatalog.DisplayName(p.favoriteSongId)), "caption", "left", color, 6.2f));
		}
		if (Settings.TestMode)
		{
			page.elements.Add(Button("rr_shop_" + p.id, 236f, num + 45f, 52f, 13f, L10n.T("ui.8b78fb1ef70c")));
			page.elements.Add(Button("rr_job_" + p.id, 224f, num + 60f, 17f, 11f, L10n.T("ui.fa2d3712219e")));
			page.elements.Add(Button("rr_side_" + p.id, 243f, num + 60f, 17f, 11f, L10n.T("ui.e8bd576113e7")));
			page.elements.Add(Button("rr_exp_" + p.id, 262f, num + 60f, 17f, 11f, L10n.T("ui.7fc49618df51")));
			page.elements.Add(Button("rr_invite_" + p.id, 281f, num + 60f, 17f, 11f, L10n.T("ui.test_invite")));
		}
		if (Settings.TestMode && CommissionSystem.IsTargetCandidate(p))
		{
			page.elements.Add(Button(CommissionPrefix + p.id, 236f, num + 38f, 52f, 15f, L10n.T("ui.commission.show")));
		}
		page.elements.Add(Button(FilePrefix + p.id, 236f, num + 20f, 52f, 17f, L10n.T("ui.dossier.button")));
		bool num3 = _confirming == p.id;
		if (num3)
		{
			page.elements.Add(Button("rr_del_" + p.id, 200f, num + 1f, 42f, 17f, L10n.T("ui.0b47b71bf895")));
			page.elements.Add(Button("rr_cancel_" + p.id, 246f, num + 1f, 50f, 17f, L10n.T("ui.20053d1c8e1b")));
			return;
		}
		page.elements.Add(Button("rr_del_" + p.id, 236f, num + 1f, 52f, 17f, L10n.T("ui.6cba6a2c0801")));
	}

	private static bool CanCall(Profile p)
	{
		if (p != null && p.trades >= 1)
		{
			return p.favor >= Const.ContactFavor;
		}
		return false;
	}

	private static bool Booked(Profile p)
	{
		if (p != null && p.summonedDay > 0)
		{
			return p.summonedDay >= Registry.Day();
		}
		return false;
	}

	private static PaperElementData Button(string action, float x, float y, float w, float h, string text, float fontSize = 8f)
	{
		return new PaperElementData
		{
			type = "button",
			action = action,
			x = x,
			y = y,
			w = w,
			h = h,
			style = "button",
			fontSize = fontSize,
			text = text
		};
	}

	private static string StatusText(Profile p)
	{
		if (p.friend)
		{
			return L10n.T("ui.4296e307a7bb");
		}
		if (p.trades > 0)
		{
			return L10n.T("ui.b55344ba2f31");
		}
		return L10n.T("ui.479980864a78");
	}

	private static PaperElementData Text(float x, float y, float w, float h, string text, string style, string align, string color, float fontSize = 0f)
	{
		return new PaperElementData
		{
			type = "text",
			x = x,
			y = y,
			w = w,
			h = h,
			text = text,
			style = style,
			align = align,
			valign = "top",
			color = color,
			fontSize = fontSize,
			wrap = true
		};
	}

	private static PaperElementData Line(float x, float y, float x2, float y2)
	{
		return new PaperElementData
		{
			type = "line",
			x = x,
			y = y,
			x2 = x2,
			y2 = y2,
			thickness = 1f,
			color = "#8a7a63"
		};
	}

	internal static void RegisterActions(PaperUI ui)
	{
		if (ui == null)
		{
			return;
		}
		try
		{
			for (int i = 0; i < ui.PageCount; i++)
			{
				int page = i;
				ui.OnAction(GotoPrefix + i, delegate
				{
					ui.FlipTo(page);
				});
			}
			ui.OnAction(SortMetAction, delegate
			{
				OnSortClicked(SortMode.MetTime);
			});
			ui.OnAction(SortFavorAction, delegate
			{
				OnSortClicked(SortMode.Favor);
			});
			ui.OnAction(SortJobAction, delegate
			{
				OnSortClicked(SortMode.JobList);
			});
			ui.OnAction(SortAscAction, delegate
			{
				OnSortDirection(false);
			});
			ui.OnAction(SortDescAction, delegate
			{
				OnSortDirection(true);
			});
			foreach (Profile item in Registry.All)
			{
				if (item != null && !string.IsNullOrEmpty(item.id))
				{
					string id = item.id;
					ui.OnAction("rr_del_" + id, delegate
					{
						OnDeleteClicked(id);
					});
					ui.OnAction("rr_cancel_" + id, delegate
					{
						OnCancelClicked(id);
					});
					ui.OnAction("rr_call_" + id, delegate
					{
						OnCallClicked(id);
					});
					ui.OnAction("rr_uncall_" + id, delegate
					{
						OnUncallClicked(id);
					});
					ui.OnAction(CommissionPrefix + id, delegate
					{
						if (!Settings.TestMode)
						{
							return;
						}
						CommissionSystem.ShowSlip(Registry.Get(id));
					});
					ui.OnAction(FilePrefix + id, delegate
					{
						ProfileDossier.Open(id);
					});
				}
			}
			for (int i = 0; i < 6; i++)
			{
				int v = i;
				ui.OnAction("rr_filter_" + i, delegate
				{
					OnFilterClicked(v);
				});
			}
			ui.OnAction("rr_room_enter", delegate
			{
				CommissionSystem.TryEnterMeetingRoomDirect();
			});
			ui.OnAction("rr_test_sidejob", delegate
			{
				QuickTest.CycleSideJob();
				Notebook.RefreshBookNow();
			});
			ui.OnAction("rr_test_experience", delegate
			{
				QuickTest.CycleExperience();
				Notebook.RefreshBookNow();
			});
			ui.OnAction("rr_test_exp", delegate
			{
				QuickTest.ForceExperience();
			});
			ui.OnAction("rr_test_spawn", delegate
			{
				QuickTest.SpawnRegular();
			});
			ui.OnAction("rr_test_favor", delegate
			{
				QuickTest.BumpFavor();
			});
			ui.OnAction("rr_test_side", delegate
			{
				QuickTest.ForceSideJob();
			});
			ui.OnAction("rr_test_book", delegate
			{
				QuickTest.GiveBook();
			});
			ui.OnAction("rr_test_export", delegate
			{
				QuickTest.ExportItemTable();
			});
			ui.OnAction("rr_test_invite", delegate
			{
				QuickTest.TestInvite();
			});
			ui.OnAction("rr_test_commission", delegate
			{
				QuickTest.ForceCommission();
			});
			ui.OnAction("rr_test_commission_target", delegate
			{
				QuickTest.ForceCommissionTarget();
			});
			ui.OnAction("rr_test_reroll_traits", delegate
			{
				QuickTest.RerollAllTraits();
			});
			ui.OnAction("rr_test_delivery", delegate
			{
				QuickTest.ForceDeliveryNow();
			});
			ui.OnAction("rr_test_convert_foodbank", delegate
			{
				QuickTest.SpawnConvertibleFoodBankSupplier();
			});
			foreach (Profile item in Registry.All)
			{
				if (item != null && !string.IsNullOrEmpty(item.id))
				{
					string profileId = item.id;
					ui.OnAction("rr_shop_" + profileId, delegate
					{
						QuickTest.ForceShopping(profileId);
					});
					ui.OnAction("rr_job_" + profileId, delegate
					{
						QuickTest.ForceProfileVisit(profileId, "main");
					});
					ui.OnAction("rr_side_" + profileId, delegate
					{
						QuickTest.ForceProfileVisit(profileId, "side");
					});
					ui.OnAction("rr_exp_" + profileId, delegate
					{
						QuickTest.ForceProfileVisit(profileId, "exp");
					});
					ui.OnAction("rr_invite_" + profileId, delegate
					{
						QuickTest.ForceInvite(profileId);
					});
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("挂接删除按钮失败", ex);
		}
	}

	private static void OnDeleteClicked(string id)
	{
		try
		{
			Profile profile = Registry.Get(id);
			if (profile == null)
			{
				_confirming = null;
				return;
			}
			if (_confirming == id)
			{
				_confirming = null;
				RegularRemoval.TryRemove(profile, false, "档案删除");
			}
			else
			{
				_confirming = id;
			}
			Notebook.RefreshBookNow();
		}
		catch (Exception ex)
		{
			Log.Error("删除档案失败", ex);
		}
	}

	private static void OnCancelClicked(string id)
	{
		try
		{
			if (!(_confirming != id))
			{
				_confirming = null;
				Log.Msg("已取消删除");
				Notebook.RefreshBookNow();
			}
		}
		catch (Exception ex)
		{
			Log.Error("取消删除失败", ex);
		}
	}

	private static void OnCallClicked(string id)
	{
		try
		{
			Profile profile = Registry.Get(id);
			if (!CanCall(profile))
			{
				return;
			}
			int num = Registry.Day();
			if (Booked(profile))
			{
				StoreUIManager.Instance.Notify(L10n.F("ui.061db5c78057", profile.displayName));
				Notebook.RefreshBookNow();
				return;
			}
			if (Settings.PhoneBookingsPerDay > 0)
			{
				int num2 = 0;
				foreach (Profile item in Registry.All)
				{
					if (item != null && item != profile && item.summonedDay == num + 1)
					{
						num2++;
					}
				}
				if (num2 >= Settings.PhoneBookingsPerDay)
				{
					StoreUIManager.Instance.Notify(L10n.T("ui.5bab7c56a5e4"));
					Notebook.RefreshBookNow();
					return;
				}
			}
			profile.summonedDay = num + 1;
			Registry.SaveMain();
			Log.Msg("电话预约：" + profile.displayName + " 明天到店（不占每日名额）");
			try
			{
				StoreUIManager.Instance.Notify(L10n.F("ui.bcfd4fda2cd3", profile.displayName, Pron.He(profile)));
			}
			catch
			{
			}
			Notebook.RefreshBookNow();
		}
		catch (Exception ex)
		{
			Log.Error("打电话失败", ex);
		}
	}

	private static void OnUncallClicked(string id)
	{
		try
		{
			Profile p = Registry.Get(id);
			if (p == null)
			{
				return;
			}
			if (!Booked(p))
			{
				Notebook.RefreshBookNow();
				return;
			}
			p.summonedDay = 0;
			Registry.SaveMain();
			Log.Msg("取消电话预约：" + p.displayName);
			try
			{
				List<string> list = ((PlayerStore.Instance != null) ? PlayerStore.Instance.nightLogs : null);
				if (list != null)
				{
					string tail = L10n.T("ui.a17e9b105fbe");
					int num = list.RemoveAll((string s) => s != null && s.Contains(p.displayName) && s.Contains(tail));
					if (num > 0)
					{
						Log.Msg("已撤掉电话预约夜报 " + num + " 条");
					}
				}
			}
			catch (Exception ex)
			{
				if (Settings.Debug)
				{
					Log.Warn("撤夜报失败：" + ex.Message);
				}
			}
			try
			{
				StoreUIManager.Instance.Notify(L10n.F("ui.be89cd575f95", p.displayName));
			}
			catch
			{
			}
			Notebook.RefreshBookNow();
		}
		catch (Exception ex2)
		{
			Log.Error("取消电话预约失败", ex2);
		}
	}

	private static void OnFilterClicked(int f)
	{
		try
		{
			if (_filter != f)
			{
				_filter = f;
				_confirming = null;
				Log.Msg("档案簿筛选：" + FilterLabel(f));
				Notebook.RefreshBookNow();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("切换筛选失败：" + ex.Message);
		}
	}

	private static void OnSortClicked(SortMode mode)
	{
		try
		{
			if (_sortMode != mode)
			{
				_sortMode = mode;
				_confirming = null;
				Log.Msg("档案簿排序：" + SortModeLabel(mode) + " / " + (_sortDescending ? "倒序" : "正序"));
				Notebook.RefreshBookNow();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("切换排序失败：" + ex.Message);
		}
	}

	private static void OnSortDirection(bool descending)
	{
		try
		{
			if (_sortDescending != descending)
			{
				_sortDescending = descending;
				_confirming = null;
				Log.Msg("档案簿排序方向：" + (descending ? "倒序" : "正序"));
				Notebook.RefreshBookNow();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("切换排序方向失败：" + ex.Message);
		}
	}

	internal static void ResetConfirm()
	{
		_confirming = null;
	}

}
