using System;
using System.Reflection;

namespace DeepSpaceFriendBook;

/// <summary>肉食主义者：只收购同时带 FOOD 和 MEAT_FOOD_TAG 的物品。</summary>
internal static class MeatFoodRules
{
	private static readonly FieldInfo AcceptPreferenceField = typeof(StoreClient).GetField("willAcceptItemPreference", BindingFlags.Instance | BindingFlags.NonPublic);

	internal static bool IsMeatFood(GameItem item)
	{
		return item != null && item.IsTag("FOOD") && item.IsTag("MEAT_FOOD_TAG");
	}

	/// <summary>在保留客户端原有收购偏好的前提下，追加肉类收购条件。</summary>
	internal static void AllowPurchase(StoreClient client)
	{
		if (client == null)
		{
			return;
		}
		Func<GameItem, bool> previous = null;
		if (AcceptPreferenceField != null)
		{
			previous = AcceptPreferenceField.GetValue(client) as Func<GameItem, bool>;
		}
		client.willAcceptItem = delegate(GameItem item)
		{
			return IsMeatFood(item) || (previous != null && previous(item));
		};
	}
}
