using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 粮站供应商的熟客版本。基于原版 foodBankBuyer，保留其余行为，只把购买折扣从 50% 改为 10%。
/// </summary>
internal static class FoodBankSupplierPrototype
{
	internal const string Id = "DSFB_FOOD_BANK_BUYER";

	internal static void Register()
	{
		try
		{
			Dictionary<string, Func<StoreClient>> dict = StoreClientListDict.storeClientDict;
			if (dict == null || dict.ContainsKey(Id))
			{
				return;
			}
			dict[Id] = Create;
		}
		catch (Exception ex)
		{
			Log.Warn("注册粮站供应商原型失败：" + ex.Message);
		}
	}

	private static StoreClient Create()
	{
		StoreClient client = StoreClientList.CreateFoodBankBuyer();
		if (client == null)
		{
			return null;
		}
		AppendExtraDialogue(client);
		client.identifier = Id;
		client.onItemAddedToCounters = delegate(GameItem item)
		{
			if (GeneralHelper.IsItemOwned(item))
			{
				item.AddItemFeature(DiscountSell10());
			}
		};
		return client;
	}

	/// <summary>在原版粮站供应商对白链末尾补上自定义的一句，并接住原末尾的动作。</summary>
	private static void AppendExtraDialogue(StoreClient client)
	{
		Dialogue head = client?.mainDialogue;
		if (head == null)
		{
			return;
		}
		Dialogue tail = head;
		int guard = 0;
		while (tail.nextDialogue != null && guard++ < 128)
		{
			tail = tail.nextDialogue;
		}
		Dialogue extra = Dlg.Line(client.displayName, L10n.T("dialog_food_bank_supplier_5"));
		extra.priority = tail.priority;
		extra.endAction = tail.endAction;
		extra.endActionDelay = tail.endActionDelay;
		tail.endAction = null;
		tail.SetNextDialogue(extra);
	}

	/// <summary>
	/// 客户购买已拥有物品时的 10% 折扣。分类不列入 Gifts.SaleDiscountCategories，
	/// 所以恩惠估价时这部分让利不会记为玩家给予的恩惠。
	/// </summary>
	private static ItemFeature DiscountSell10()
	{
		ItemFeature itemFeature = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
		itemFeature.identifier = "discountSell10";
		itemFeature.category = "discountSell10";
		itemFeature.valueStage = ItemFeature.ValueStage.Market;
		string localizedMechanic = LocHelper.GetLocalizedMechanic("item_feature_discount");
		itemFeature.SetPublicDisplay(localizedMechanic);
		itemFeature.SetActualDisplay(localizedMechanic);
		itemFeature.isFeatureMatch = true;
		itemFeature.SetPreExposedValueMod(-10);
		return itemFeature;
	}
}
