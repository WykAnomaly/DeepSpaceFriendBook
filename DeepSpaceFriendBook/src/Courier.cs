using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 通用电话订货送货：订单只保存副业、货物 id 和数量，送货时查统一模板。
/// </summary>
internal static class Courier
{
	private const string Prefix = "rr_order_";

	private static int _seq;

	internal static List<SideJobTemplates.CatalogSection> Catalog()
	{
		return SideJobTemplates.Catalog();
	}

	internal static bool Supports(string sideJobId)
	{
		return SideJobTemplates.HasOrder(sideJobId);
	}

	internal static bool IsOrderId(string id)
	{
		return !string.IsNullOrEmpty(id) && id.StartsWith(Prefix, StringComparison.Ordinal);
	}

	/// <summary>构造当前仍在未来队列中的送货客户；不改变队列。</summary>
	internal static StoreClient CreateQueued(string id)
	{
		if (!IsOrderId(id))
		{
			return null;
		}
		try
		{
			Register(id);
			return StoreClientListDict.CreateStoreClient(id);
		}
		catch (Exception ex)
		{
			Log.Warn("构造送货客户失败：" + id + " " + ex.Message);
			return null;
		}
	}

	internal static bool IsOrderCoolingDown(Profile p, out int remainingDays)
	{
		remainingDays = 0;
		if (p == null || p.lastOrderDay <= 0)
		{
			return false;
		}
		int cooldown = Settings.OrderCooldownDays;
		if (cooldown <= 0)
		{
			return false;
		}
		int elapsed = Registry.Day() - p.lastOrderDay;
		if (elapsed < cooldown)
		{
			remainingDays = cooldown - elapsed;
			return true;
		}
		return false;
	}

	internal static bool Place(Profile p, string sideJobId, string itemId, int quantity)
	{
		if (p == null || string.IsNullOrEmpty(sideJobId) || string.IsNullOrEmpty(itemId) || quantity <= 0)
		{
			return false;
		}
		if (IsOrderCoolingDown(p, out int _))
		{
			return false;
		}
		string id = Prefix + p.id + "|" + sideJobId + "|" + itemId + "|" + quantity + "|" + (++_seq);
		Register(id);
		PlayerStore.Instance.QueueFuturClient(id, 1);
		p.lastOrderDay = Registry.Day();
		Registry.SaveMain();
		Log.Msg("电话订货（次日送达）：" + p.displayName + " / " + sideJobId + " / " + itemId + " ×" + quantity);
		return true;
	}

	private static void Register(string id)
	{
		try
		{
			StoreClientListDict.storeClientDict[id] = () => Build(id);
		}
		catch (Exception ex)
		{
			Log.Warn("注册快递单失败：" + ex.Message);
		}
	}

	internal static void RestoreQueued()
	{
		try
		{
			List<string> list = PlayerStore.Instance?.futurStoreClientIdQueue;
			if (list == null)
			{
				return;
			}
			int num = 0;
			foreach (string item in list)
			{
				if (!string.IsNullOrEmpty(item) && item.StartsWith(Prefix, StringComparison.Ordinal))
				{
					Register(item);
					num++;
				}
			}
			if (num > 0)
			{
				Log.Msg("恢复未送达的订货 " + num + " 单");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("恢复订货失败：" + ex.Message);
		}
	}

	private static StoreClient Build(string id)
	{
		if (string.IsNullOrEmpty(id) || !id.StartsWith(Prefix, StringComparison.Ordinal))
		{
			return null;
		}
		string[] array = id.Substring(Prefix.Length).Split('|');
		if (array.Length < 4)
		{
			return null;
		}
		Profile profile = Registry.Get(array[0]);
		string sideJobId = array[1];
		string itemId = array[2];
		int quantity = 0;
		int.TryParse(array[3], out quantity);
		SideJobTemplates.Template template = SideJobTemplates.Get(sideJobId);
		if (profile == null || template == null || quantity <= 0)
		{
			Log.Warn("订货找不到档案或模板：" + id);
			return null;
		}
		StoreClient c = new StoreClient();
		c.identifier = id;
		c.displayName = profile.displayName;
		c.realName = profile.displayName;
		c.spriteName = profile.spriteName;
		c.clientFaction = profile.faction;
		c.clientIntent = StoreClient.ClientIntent.SELL;
		c.isBargainAvailable = false;
		c.isOfferWholesale = template.WholesaleDiscount != 0;
		c.wholesaleDiscount = template.WholesaleDiscount;
		c.isRegularSellDisable = false;
		Dialogue courierLast;
		c.mainDialogue = Dlg.Chain(profile.displayName, new string[1] { Lines.Get("courier.greeting") }, out courierLast);
		courierLast.SetEndAction(delegate
			{
				Deliver(profile, template, itemId, quantity);
			});
		Dialogue courierDoneLast;
		c.allDoneDialogue = Dlg.Chain(profile.displayName, new string[1] { Lines.Get("courier.done") }, out courierDoneLast);
		courierDoneLast.SetEndAction(delegate
		{
			try
			{
				DialogUIManager.Instance.CurrentClientLeave();
			}
			catch
			{
			}
		});
		c.onItemSold = delegate(GameItem item, int cost)
		{
			Log.Msg("订货结算：" + profile.displayName + " / " + item.name + " → " + cost);
		};
		c.CompleteClientCreation();
		return c;
	}

	private static void Deliver(Profile p, SideJobTemplates.Template template, string itemId, int quantity)
	{
		try
		{
			SideJobTemplates.PoolItem item = template.Items.Find(i => i.Id == itemId);
			if (item == null)
			{
				Log.Warn("订货货物不在模板里：" + itemId);
				return;
			}
			for (int i = 0; i < quantity; i++)
			{
				GameItem gameItem = SideJobTemplates.Create(item);
				if (gameItem == null)
				{
					continue;
				}
				if (template.MarkupPercent != 0)
				{
					gameItem.unitValue = gameItem.unitValue * (100 + template.MarkupPercent) / 100;
				}
				if (template.StolenHeat > 0)
				{
					StolenHelper.InitStolenItem(gameItem, template.StolenHeat);
				}
				PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
			}
			Log.Msg("订货送达：" + p.displayName + " / " + itemId + " ×" + quantity);
		}
		catch (Exception ex)
		{
			Log.Error("订货送达失败", ex);
		}
	}
}
