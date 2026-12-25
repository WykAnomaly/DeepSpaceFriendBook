using System;

namespace DeepSpaceFriendBook;

/// <summary>词条附带的轻量行为：只处理无独立原型的词条被动效果，不替换原版对话。</summary>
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

	/// <summary>没有独立原型的词条，在主业到店时挂被动效果。</summary>
	internal static void OnPrimaryVisit(StoreClient c, Profile p)
	{
		try
		{
			string sideJobId = p.sideJobId;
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

}
