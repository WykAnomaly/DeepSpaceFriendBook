using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 展示窗免费援助品夜间结算：普通日 10% 被拿走，物资短缺日 90%。
/// 每拿走一件，增加 1 点下层区声望，并写入次日简报。
/// </summary>
internal static class FreeAid
{
	internal static void OnNight()
	{
		try
		{
			EmporiumEntry entry = EmporiumEntry.Instance;
			if (entry == null || entry.showcaseElement == null || entry.showcaseElement.childItems == null)
			{
				return;
			}
			bool foodShortage = GetShortageType("FOOD");
			bool waterShortage = GetShortageType("WATER") || GetShortageType("WATER_RATION");
			bool medicalShortage = GetShortageType("MEDICAL");
			bool energyShortage = GetShortageType("ENERGY_CELL");
			int taken = 0;
			List<GameItem> items = new List<GameItem>(entry.showcaseElement.childItems);
			foreach (GameItem item in items)
			{
				if (item == null || !Gifts.IsFree(item))
				{
					continue;
				}
				bool relatedShortage = (foodShortage && HasTypeOrTag(item, "FOOD"))
					|| (waterShortage && (HasTypeOrTag(item, "WATER") || HasTypeOrTag(item, "WATER_RATION")))
					|| (medicalShortage && HasTypeOrTag(item, "MEDICAL"))
					|| (energyShortage && HasTypeOrTag(item, "ENERGY_CELL"));
				int chance = relatedShortage ? 90 : 10;
				if (RNG.Roll(chance))
				{
					item.Destroy();
					taken++;
				}
			}
			if (taken <= 0)
			{
				return;
			}
			StoreReputation.ModLLReputation(taken);
			PlayerStore.Instance.AddNightLog(L10n.F("ui.7e6236e8a8ea", taken, taken), "5c6f46");
			Log.Msg("免费援助品夜间结算：被拿走 " + taken + " 件，下层区声望 +" + taken + "（" + ((foodShortage || waterShortage || medicalShortage || energyShortage) ? "有短缺" : "平常") + "）");
		}
		catch (Exception ex)
		{
			Log.Warn("免费援助品结算失败：" + ex.Message);
		}
	}

	private static bool GetShortageType(string type)
	{
		try
		{
			return StoreEventManager.GetShortageType(type) >= 1;
		}
		catch
		{
			return false;
		}
	}

	private static bool HasTypeOrTag(GameItem item, string type)
	{
		try
		{
			return item.IsGameItemType(type) || item.IsTag(type);
		}
		catch
		{
			return false;
		}
	}

}
