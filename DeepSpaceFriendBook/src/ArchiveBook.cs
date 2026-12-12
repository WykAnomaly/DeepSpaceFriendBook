using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

internal static class ArchiveBook
{
	private const int RowsPerPage = 4;

	private const float PageW = 314f;

	private const string Ink = "#3b3327";

	private const string Red = "#a8322a";

	private const string Faint = "#8a7a63";

	private const string ActionPrefix = "rr_del_";

	private const string CancelPrefix = "rr_cancel_";

	private const string CallPrefix = "rr_call_";

	private const string UncallPrefix = "rr_uncall_";

	private const string FilterPrefix = "rr_filter_";

	private const string RulePrefix = "rr_rule_";

	private const string TestPrefix = "rr_test_";

	private const int RulesPerPage = 7;

	private static int _filter;

	private static string _confirming;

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
			AddOrderCatalogPages(data);
			if (Settings.TestMode)
			{
				AddTestPage(data);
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
		list.Sort(delegate(Profile a, Profile b)
		{
			int num = ((a.metDay > 0) ? a.metDay : int.MaxValue);
			int num2 = ((b.metDay > 0) ? b.metDay : int.MaxValue);
			if (num != num2)
			{
				return num.CompareTo(num2);
			}
			return (a.favor != b.favor) ? b.favor.CompareTo(a.favor) : string.CompareOrdinal(a.displayName, b.displayName);
		});
		return list;
	}

	private static void AddEmptyPage(PaperBookData data)
	{
		PaperPageData paperPageData = new PaperPageData();
		paperPageData.name = "Page 1";
		AddHeader(paperPageData);
		paperPageData.elements.Add(Text(24f, 176f, 266f, 60f, (_filter == 0) ? L10n.T("ui.e6d1bd388a0f") : L10n.T("ui.2e657ba01516"), "body", "center", "#8a7a63", 9f));
		data.pages.Add(paperPageData);
	}

	private static void AddOrderCatalogPages(PaperBookData data)
	{
		try
		{
			foreach (SideJobTemplates.CatalogSection section in SideJobTemplates.Catalog())
			{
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
			}
		}
		catch (Exception ex)
		{
			Log.Error("生成电话订货表失败", ex);
		}
	}

	private static void AddTestPage(PaperBookData data)
	{
		try
		{
			PaperPageData paperPageData = new PaperPageData();
			paperPageData.name = "Test";
			paperPageData.elements.Add(Text(16f, 14f, 254f, 26f, L10n.T("ui.8af5f84d2013"), "serif_title", "center", "#3b3327"));
			paperPageData.elements.Add(Line(24f, 44f, 290f, 44f));
			paperPageData.elements.Add(Text(20f, 50f, 274f, 22f, L10n.T("ui.271216434555"), "caption", "center", "#8a7a63", 6.5f));
			AddTestButton(paperPageData, "rr_test_sidejob", 78f, L10n.F("ui.4c7c7cde7800", QuickTest.SideJobLabel()));
			AddTestButton(paperPageData, "rr_test_experience", 108f, L10n.F("ui.cd6a20986afa", QuickTest.ExperienceLabel()));
			AddTestButton(paperPageData, "rr_test_spawn", 138f, L10n.T("ui.c046d95eb20d"));
			AddTestButton(paperPageData, "rr_test_favor", 168f, L10n.T("ui.c428af575b37"));
			AddTestButton(paperPageData, "rr_test_side", 198f, L10n.T("ui.0064e5101012"));
			AddTestButton(paperPageData, "rr_test_exp", 228f, L10n.T("ui.4109d8a7e06c"));
			AddTestButton(paperPageData, "rr_test_book", 258f, L10n.T("ui.14b919123fc9"));
			AddTestButton(paperPageData, "rr_test_export", 288f, L10n.T("ui.b966d40cb75d"));
			AddTestButton(paperPageData, "rr_test_invite", 318f, L10n.T("ui.25b535739caa"));
			data.pages.Add(paperPageData);
		}
		catch (Exception ex)
		{
			Log.Error("生成快速测试页失败", ex);
		}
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

	private static void AddRulePages(PaperBookData data)
	{
		try
		{
			RegularRules.EnsureReady();
			List<KeyValuePair<string, string>> list = RegularRules.Catalog();
			if (list.Count == 0)
			{
				return;
			}
			int num = 0;
			foreach (KeyValuePair<string, string> item in list)
			{
				if (RegularRules.IsAllowed(item.Key))
				{
					num++;
				}
			}
			for (int i = 0; i < list.Count; i += RulesPerPage)
			{
				PaperPageData paperPageData = new PaperPageData();
				paperPageData.name = "Rules " + (data.pages.Count + 1);
				paperPageData.elements.Add(Text(16f, 14f, 254f, 26f, L10n.T("ui.96150ed5a7d9"), "serif_title", "center", "#3b3327"));
				paperPageData.elements.Add(Line(24f, 44f, 290f, 44f));
				paperPageData.elements.Add(Text(20f, 50f, 274f, 22f, L10n.T("ui.cf3bc11f86bf"), "caption", "center", "#8a7a63", 6.5f));
				paperPageData.elements.Add(Text(20f, 68f, 274f, 12f, L10n.F("ui.6859f248712a", num, list.Count), "caption", "center", "#3b3327", 6.5f));
				for (int j = 0; j < RulesPerPage && i + j < list.Count; j++)
				{
					KeyValuePair<string, string> keyValuePair = list[i + j];
					float num2 = 84f + (float)j * 30f;
					bool flag = RegularRules.IsAllowed(keyValuePair.Key);
					paperPageData.elements.Add(Text(20f, num2, 196f, 13f, keyValuePair.Value, "body", "left", flag ? "#2f5d3a" : "#6d6156", 8f));
					paperPageData.elements.Add(Text(20f, num2 + 13f, 196f, 10f, keyValuePair.Key, "caption", "left", "#8a7a63", 5.5f));
					paperPageData.elements.Add(Button(RulePrefix + keyValuePair.Key, 218f, num2, 76f, 17f, flag ? L10n.T("ui.9357a0c56c38") : L10n.T("ui.5d5c706bafa9")));
				}
				data.pages.Add(paperPageData);
			}
		}
		catch (Exception ex)
		{
			Log.Error("生成顾客规则页失败", ex);
		}
	}

	private static void AddHeader(PaperPageData page)	{
		page.elements.Add(Text(16f, 14f, 254f, 26f, L10n.T("ui.ad15ebc1cf23"), "serif_title", "center", "#3b3327"));
		page.elements.Add(Line(24f, 44f, 290f, 44f));
		float num = 20f;
		for (int i = 0; i < 6; i++)
		{
			string text = FilterLabel(i);
			if (i == _filter)
			{
				text = "【" + text + "】";
			}
			page.elements.Add(Button("rr_filter_" + i, num, 48f, 43f, 15f, text));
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

	private static void AddRow(PaperPageData page, Profile p, int index)
	{
		float num = 74f + (float)index * 76f;
		float num2 = (string.IsNullOrEmpty(_confirming) ? 0f : 14f);
		num += num2;
		string color = "#3b3327";
		float fontSize = ((p.displayName.Length > 10) ? 8f : ((p.displayName.Length > 7) ? 10f : 12f));
		page.elements.Add(Text(24f, num, 196f, 18f, p.displayName, "handwritten", "left", color, fontSize));
		string text = Names.FactionDisplayName(p.faction) + "・" + Jobs.Name(p.jobId) + "\u3000" + L10n.T("ui.eb6af1eb0d5a") + " " + p.favor + "\u3000" + StatusText(p);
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

	private static PaperElementData Button(string action, float x, float y, float w, float h, string text)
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
			fontSize = 8f,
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
			ui.OnAction("rr_test_sidejob", delegate
			{
				QuickTest.CycleSideJob();
				Notebook.RefreshBook();
			});
			ui.OnAction("rr_test_experience", delegate
			{
				QuickTest.CycleExperience();
				Notebook.RefreshBook();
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
			foreach (KeyValuePair<string, string> item2 in RegularRules.Catalog())
			{
				string id = item2.Key;
				ui.OnAction(RulePrefix + id, delegate
				{
					OnRuleClicked(id);
				});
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
			Notebook.RefreshBook();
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
				Notebook.RefreshBook();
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
				Notebook.RefreshBook();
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
					Notebook.RefreshBook();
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
			Notebook.RefreshBook();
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
				Notebook.RefreshBook();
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
			Notebook.RefreshBook();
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
				Notebook.RefreshBook();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("切换筛选失败：" + ex.Message);
		}
	}

	internal static void ResetConfirm()
	{
		_confirming = null;
	}

	private static void OnRuleClicked(string id)
	{
		try
		{
			RegularRules.SetAllowed(id, !RegularRules.IsAllowed(id));
			Notebook.RefreshBook();
		}
		catch (Exception ex)
		{
			Log.Error("切换顾客规则失败", ex);
		}
	}
}
