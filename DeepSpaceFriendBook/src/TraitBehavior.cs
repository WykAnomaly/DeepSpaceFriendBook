using System;

namespace DeepSpaceFriendBook;

/// <summary>词条附带的轻量行为：只加收购标签 / 被动效果，不替换原版对话。</summary>
internal static class TraitBehavior
{
	internal static void Apply(StoreClient c, Profile p, string templateId)
	{
		try
		{
			if (p.sideJobId == "side.info_broker")
			{
				c.serviceCost = 10;
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("词条行为失败：" + ex.Message);
			}
		}
	}

	/// <summary>没有独立模板的词条，在主业到店时挂被动效果。</summary>
	internal static void OnPrimaryVisit(StoreClient c, Profile p)
	{
		try
		{
			string sideJobId = p.sideJobId;
			string experienceId = p.experienceId;
			if (sideJobId == "side.celebrity" && p.sideRevealed)
			{
				Traits.NoteCelebrityVisit();
				Notify(L10n.F("trait.celebrity.notify", p.displayName));
			}
			else if (sideJobId == "side.whistleblower" && p.sideRevealed)
			{
				int num = -1;
				try
				{
					num = PlayerStore.Instance.storeClientManager.dayUntilInspection;
				}
				catch
				{
				}
				if (num >= 0)
				{
					Notify((num <= 1) ? L10n.F("trait.whistleblower.near", p.displayName) : L10n.F("trait.whistleblower.days", p.displayName, num));
				}
			}
			if (experienceId == "exp.meat_eater" && p.expRevealed)
			{
				string[] array = new string[13] { "raw_meat", "small_raw_meat", "processed_meat", "meat_scrap", "fat_meat", "ribwich", "vce_artificial_meat", "fish_fillet", "small_fish_fillet", "tiny_fish_fillet", "large_fish_fillet", "eel_fillet", "small_eel_fillet" };
				foreach (string text in array)
				{
					if (!c.clientBuyingIdList.Contains(text))
					{
						c.clientBuyingIdList.Add(text);
					}
				}
			}
			if (experienceId == "exp.playboy" && p.expRevealed)
			{
				AddTag(c, "LUXURY_ITEM");
				AddTag(c, "TREAT");
				AddTag(c, "LOTTERY_IS_WINNING_TAG");
				if (c.useClientBudget)
				{
					int budget = c.GetBudget();
					c.OverrideBudget(budget + budget * 30 / 100);
				}
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("词条被动效果失败：" + ex.Message);
			}
		}
	}

	private static void Notify(string text)
	{
		try
		{
			StoreUIManager.Instance.Notify(text);
		}
		catch
		{
		}
	}

	private static void AddTag(StoreClient c, string tag)
	{
		if (c != null && c.clientBuyingTagList != null && !c.clientBuyingTagList.Contains(tag))
		{
			c.clientBuyingTagList.Add(tag);
		}
	}
}
