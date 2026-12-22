using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 档案簿的“玩法概述”章节：首页为玩法索引，后面按玩法分节。
/// 正文全部从 Localization/Guide.json 读取。
/// </summary>
internal static class ArchiveGuide
{
	private sealed class SectionLink
	{
		internal string TitleKey;

		internal int Page;
	}

	private const string Ink = "#3b3327";

	private const string RuleColor = "#8a7a63";

	private const float BodyFontSize = 8.5f;

	private const float BodyTop = 100f;

	private const float BodyHeight = 292f;

	/// <summary>
	/// 在档案正文末尾追加玩法章节，并把索引页插到章节开头。
	/// 返回目录页在“主目录页插入前”的逻辑页号，失败返回 -1。
	/// </summary>
	internal static int AddPages(PaperBookData data)
	{
		int start = data.pages.Count;
		try
		{
			List<SectionLink> links = new List<SectionLink>();
			AddLinkedSection(data, links, "ui.guide.favor.title", "Guide Favor", new string[7]
			{
				"ui.guide.favor.intro",
				"ui.guide.favor.t30",
				"ui.guide.favor.t40",
				"ui.guide.favor.t50",
				"ui.guide.favor.t60",
				"ui.guide.favor.t80",
				"ui.guide.favor.note"
			});
			AddLinkedSection(data, links, "ui.guide.traits.title", "Guide Traits", new string[5]
			{
				"ui.guide.traits.p1",
				"ui.guide.traits.p2",
				"ui.guide.traits.trading",
				"ui.guide.traits.outing",
				"ui.guide.traits.p3"
			});
			AddLinkedSection(data, links, "ui.guide.visits.title", "Guide Visits", new string[2]
			{
				"ui.guide.visits.p1",
				"ui.guide.visits.p2"
			});
			AddLinkedSection(data, links, "ui.guide.commissions.title", "Guide Commissions", new string[3]
			{
				"ui.guide.commissions.p1",
				"ui.guide.commissions.p2",
				"ui.guide.commissions.p3"
			});
			int salonPage = data.pages.Count;
			AddSectionPage(data, "ui.guide.salon.title", "Guide Salon Setup", new string[6]
			{
				"ui.guide.salon.setup",
				"ui.guide.salon.table",
				"ui.guide.salon.hint1",
				"ui.guide.salon.hint2",
				"ui.guide.salon.hint3",
				"ui.guide.salon.prefs"
			});
			AddSectionPage(data, "ui.guide.salon.continued_title", "Guide Salon Rewards", new string[5]
			{
				"ui.guide.salon.lore",
				"ui.guide.salon.topics",
				"ui.guide.salon.rewards",
				"ui.guide.salon.traits",
				"ui.guide.salon.gifts"
			});
			links.Add(new SectionLink
			{
				TitleKey = "ui.guide.salon.title",
				Page = salonPage
			});
			PaperPageData indexPage = BuildIndexPage(links);
			// 先把索引插到章节开头；后面档案主目录还会插到全书开头，所以分节按钮的页码要多算这两次插入。
			data.pages.Insert(start, indexPage);
			return start;
		}
		catch (Exception ex)
		{
			Log.Error("生成玩法概述页失败", ex);
			if (data.pages.Count > start)
			{
				data.pages.RemoveRange(start, data.pages.Count - start);
			}
			return -1;
		}
	}

	private static void AddLinkedSection(PaperBookData data, List<SectionLink> links, string titleKey, string name, string[] paragraphKeys)
	{
		int page = data.pages.Count;
		AddSectionPage(data, titleKey, name, paragraphKeys);
		links.Add(new SectionLink
		{
			TitleKey = titleKey,
			Page = page
		});
	}

	private static void AddSectionPage(PaperBookData data, string titleKey, string name, string[] paragraphKeys)
	{
		PaperPageData page = new PaperPageData
		{
			name = name
		};
		ArchiveBook.AddHeader(page);
		page.elements.Add(Text(20f, 70f, 274f, 18f, L10n.T(titleKey), "body", "center", Ink, 10f));
		page.elements.Add(Line(24f, 90f, 290f, 90f));
		string flowId = "guide_flow_" + name.Replace(' ', '_').ToLowerInvariant();
		page.elements.Add(new PaperElementData
		{
			type = "flow",
			id = flowId,
			x = 20f,
			y = BodyTop,
			w = 274f,
			h = BodyHeight,
			spacing = 6f,
			align = "left"
		});
		foreach (string paragraphKey in paragraphKeys)
		{
			page.elements.Add(new PaperElementData
			{
				type = "text",
				flow = flowId,
				w = 0f,
				h = 0f,
				text = L10n.T(paragraphKey),
				style = "body",
				fontSize = BodyFontSize,
				color = Ink,
				align = "left",
				valign = "top",
				wrap = true,
				autoHeight = true
			});
		}
		data.pages.Add(page);
	}

	private static PaperPageData BuildIndexPage(List<SectionLink> links)
	{
		PaperPageData page = new PaperPageData
		{
			name = "Guide Index"
		};
		ArchiveBook.AddHeader(page);
		page.elements.Add(Text(20f, 70f, 274f, 18f, L10n.T("ui.guide.index.title"), "body", "center", Ink, 10f));
		page.elements.Add(Line(24f, 90f, 290f, 90f));
		page.elements.Add(Text(20f, 100f, 274f, 36f, L10n.T("ui.guide.index.intro"), "body", "left", Ink, 7.5f));
		float y = 152f;
		foreach (SectionLink link in links)
		{
			// 目录页自身和档案主目录页都会插在正文前面，所以这里要各补一次插入造成的位移。
			int target = ArchiveSpreadLayout.ToSpreadPage(link.Page + 2);
			string label = ArchiveBook.DirectoryPageLabel(L10n.T(link.TitleKey), target);
			page.elements.Add(Button(ArchiveBook.GotoPrefix + target, 27f, y, 260f, 24f, label, 8f));
			y += 32f;
		}
		return page;
	}

	private static PaperElementData Text(float x, float y, float w, float h, string text, string style, string align, string color, float fontSize)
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
			color = RuleColor
		};
	}

	private static PaperElementData Button(string action, float x, float y, float w, float h, string text, float fontSize)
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
}
