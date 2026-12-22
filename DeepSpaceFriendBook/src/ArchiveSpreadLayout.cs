using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 档案簿左右对开布局。逻辑上仍按单页排版，最后把相邻两页拼成一张宽页。
/// </summary>
internal static class ArchiveSpreadLayout
{
	internal const float PageWidth = 314f;

	internal const float PageHeight = 402f;

	internal const float SpreadWidth = PageWidth * 2f;

	internal const float SpreadHeight = PageHeight;

	internal const float DisplayScale = 2f;

	internal static int ToSpreadPage(int logicalPage)
	{
		return logicalPage / 2;
	}

	internal static void Pack(PaperBookData data)
	{
		if (data == null || data.pages == null)
		{
			return;
		}
		List<PaperPageData> list = new List<PaperPageData>();
		for (int i = 0; i < data.pages.Count; i += 2)
		{
			PaperPageData paperPageData = data.pages[i];
			if (paperPageData == null)
			{
				continue;
			}
			bool flag = i + 1 < data.pages.Count;
			PaperPageData paperPageData2 = (flag ? data.pages[i + 1] : null);
			if (paperPageData2 == null)
			{
				list.Add(paperPageData);
				continue;
			}
			PaperPageData paperPageData3 = new PaperPageData
			{
				name = (paperPageData.name ?? "") + " + " + (paperPageData2.name ?? "")
			};
			AddShifted(paperPageData3, paperPageData, 0f);
			AddShifted(paperPageData3, paperPageData2, PageWidth);
			list.Add(paperPageData3);
		}
		data.pages = list;
	}

	private static void AddShifted(PaperPageData target, PaperPageData source, float offset)
	{
		if (source == null)
		{
			return;
		}
		foreach (PaperElementData element in source.elements)
		{
			if (element == null)
			{
				continue;
			}
			if (offset != 0f)
			{
				element.x += offset;
				if (element.type == "line")
				{
					element.x2 += offset;
				}
			}
			target.elements.Add(element);
		}
	}
}
