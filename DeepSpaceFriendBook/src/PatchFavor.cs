using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(SoldItem), "TrackItem", new Type[]
{
	typeof(GameItem),
	typeof(StoreClient),
	typeof(int)
})]
internal static class PatchFavorSale
{
	internal static void Postfix(GameItem gameItem, StoreClient storeClient, int soldPrice)
	{
		Favor.OnDeal(storeClient, soldPrice, "卖出");
		Gifts.OnSale(gameItem, storeClient, soldPrice);
	}

}

[HarmonyPatch(typeof(PlayerStore), "OnItemBought", new Type[]
{
	typeof(GameItem),
	typeof(int)
})]
internal static class PatchFavorBuy
{
	private static readonly Dictionary<GameItem, int> Baselines = new Dictionary<GameItem, int>();

	internal static void Prefix(GameItem gameItem)
	{
		try
		{
			Baselines[gameItem] = Gifts.EstimateBuyBaseline(gameItem);
		}
		catch
		{
			Baselines[gameItem] = -1;
		}
	}

	internal static void Postfix(GameItem gameItem, int cost)
	{
		try
		{
			StoreClient client = null;
			try
			{
				StoreClientInstance currentClientInstance = PlayerStore.Instance?.currentClientInstance;
				if (currentClientInstance != null)
				{
					client = currentClientInstance.GetClientBlueprint();
				}
			}
			catch
			{
			}
			int baseline;
			Baselines.TryGetValue(gameItem, out baseline);
			Baselines.Remove(gameItem);
			Favor.OnDeal(client, cost, "买入");
			Gifts.OnBuyMarkup(gameItem, client, cost, baseline);
		}
		catch (Exception ex)
		{
			Log.Error("买入好感记账失败", ex);
		}
	}
}
