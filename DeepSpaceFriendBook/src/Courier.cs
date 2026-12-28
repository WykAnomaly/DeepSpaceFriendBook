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

	internal sealed class OrderEntry
	{
		internal string ItemId;
		internal int Quantity;
	}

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
		return PlaceOrder(p, sideJobId, new List<OrderEntry> { new OrderEntry { ItemId = itemId, Quantity = quantity } });
	}

	internal static bool PlaceOrder(Profile p, string sideJobId, List<OrderEntry> entries)
	{
		if (p == null || string.IsNullOrEmpty(sideJobId) || entries == null || entries.Count == 0)
		{
			return false;
		}
		if (IsOrderCoolingDown(p, out int _))
		{
			return false;
		}
		List<string> parts = new List<string>();
		int total = 0;
		foreach (OrderEntry entry in entries)
		{
			if (entry == null || string.IsNullOrEmpty(entry.ItemId) || entry.Quantity <= 0)
			{
				return false;
			}
			parts.Add(entry.ItemId + ":" + entry.Quantity);
			total += entry.Quantity;
		}
		string id = Prefix + p.id + "|" + sideJobId + "|m|" + (++_seq) + "|" + string.Join(",", parts.ToArray());
		Register(id);
		PlayerStore.Instance.QueueFuturClient(id, 1);
		p.lastOrderDay = Registry.Day();
		Registry.SaveMain();
		Log.Msg("电话订货（次日送达）：" + p.displayName + " / " + sideJobId + " / " + entries.Count + " 种 / 共 " + total + " 件");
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
		List<OrderEntry> entries = new List<OrderEntry>();
		if (array.Length >= 5 && array[2] == "m")
		{
			foreach (string pair in array[4].Split(','))
			{
				string[] fields = pair.Split(':');
				int qty = 0;
				if (fields.Length == 2 && !string.IsNullOrEmpty(fields[0]) && int.TryParse(fields[1], out qty) && qty > 0)
				{
					entries.Add(new OrderEntry { ItemId = fields[0], Quantity = qty });
				}
			}
		}
		else
		{
			int qty = 0;
			if (int.TryParse(array[3], out qty) && qty > 0)
			{
				entries.Add(new OrderEntry { ItemId = array[2], Quantity = qty });
			}
		}
		SideJobTemplates.Template template = SideJobTemplates.Get(sideJobId);
		if (profile == null || template == null || entries.Count == 0)
		{
			Log.Warn("订货找不到档案、模板或货物：" + id);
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
				Deliver(profile, template, entries);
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

	private static void Deliver(Profile p, SideJobTemplates.Template template, List<OrderEntry> entries)
	{
		try
		{
			int delivered = 0;
			foreach (OrderEntry entry in entries)
			{
				if (entry == null)
				{
					continue;
				}
				SideJobTemplates.PoolItem item = template.Items.Find(i => i.Id == entry.ItemId);
				if (item == null)
				{
					Log.Warn("订货货物不在模板里：" + entry.ItemId);
					continue;
				}
				for (int i = 0; i < entry.Quantity; i++)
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
					delivered++;
				}
				Log.Msg("订货送达：" + p.displayName + " / " + entry.ItemId + " ×" + entry.Quantity);
			}
			Log.Msg("订货送达完成：" + p.displayName + " / 共 " + delivered + " 件");
		}
		catch (Exception ex)
		{
			Log.Error("订货送达失败", ex);
		}
	}
}
