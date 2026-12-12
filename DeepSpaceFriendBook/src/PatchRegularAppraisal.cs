using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 有鉴定能力的熟客：当玩家把实际品质高于标称的货卖给他时，
/// 由熟客提醒并直接把标签纠正为实际品质。原版的低价假货识破仍走原逻辑。
/// </summary>
[HarmonyPatch(typeof(PlayerStore), "PlacedItemForSelling")]
internal static class PatchRegularAppraisal
{
	private const string UnderpricedLineKey = "regular_appraisal.underpriced";

	internal static void Prefix(PlayerStore __instance, GameItem targetItem)
	{
		try
		{
			if (__instance == null || targetItem == null)
			{
				return;
			}
			StoreClient client = __instance.currentClientInstance?.GetClientBlueprint();
			if (client == null || !client.IsClientBuying())
			{
				return;
			}
			Profile profile = ActiveVisits.Get(client) ?? Arrival.ProfileFromClient(client) ?? Registry.FindByName(client.displayName);
			if (profile == null)
			{
				return;
			}
			if (client.canClientExposeFeature == null)
			{
				return;
			}
			bool corrected = false;
			foreach (GameItem child in StoreClient.GetInspectableChildren(targetItem))
			{
				corrected |= CorrectItem(client, child);
			}
			corrected |= CorrectItem(client, targetItem);
			if (!corrected)
			{
				return;
			}
			try
			{
				NegociationUIManager.Instance?.RefreshUI();
			}
			catch
			{
			}
			Log.Msg("熟客鉴定纠正：" + client.displayName + " / " + targetItem.name);
			try
			{
				DialogUIManager dialog = DialogUIManager.Instance;
				if (dialog != null && dialog.currentDialog == null)
				{
					string[] lines = Lines.GetLines(UnderpricedLineKey);
					Dialogue chain = Dlg.Chain(client.displayName, lines);
					chain.priority = 5;
					dialog.StartDialogue(chain);
				}
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("熟客鉴定纠正失败：" + ex.Message);
			}
		}
	}

	private static bool CorrectItem(StoreClient client, GameItem item)
	{
		if (item == null)
		{
			return false;
		}
		bool corrected = false;
		foreach (ItemFeature feature in item.itemFeatures)
		{
			if (feature == null || feature.isDisabled || feature.IsExposed() || feature.IsFeatureMatch())
			{
				continue;
			}
			if (feature.realCondition == null || feature.fakeCondition == null)
			{
				continue;
			}
			if (feature.IsRealFeatureCheaper() || !IsRealBetter(feature))
			{
				continue;
			}
			if (!client.canClientExposeFeature(feature, client))
			{
				continue;
			}
			Correct(item, feature);
			corrected = true;
		}
		if (corrected)
		{
			try
			{
				item.Validate();
			}
			catch
			{
			}
		}
		return corrected;
	}

	private static bool IsRealBetter(ItemFeature feature)
	{
		ItemCondition real = feature.realCondition;
		ItemCondition fake = feature.fakeCondition;
		if (real == null || fake == null)
		{
			return false;
		}
		if (real.modValue != fake.modValue)
		{
			return real.modValue > fake.modValue;
		}
		return real.compareValue > fake.compareValue;
	}

	private static void Correct(GameItem item, ItemFeature feature)
	{
		string category = feature.category ?? "";
		if (category == "CATEGORY_WATER_PURITY" && item.IsTag("LIQUID_CONTAINER_TAG") && !item.IsTag("CHEMICAL_PRODUCT_TAG") && !item.IsTag("WINE_CONTAINER_TAG"))
		{
			WaterFeatureHelper.SetPresumedPurity(item, WaterHelper.GetWaterPurity(item));
			return;
		}
		if (category == "CATEGORY_CHEMICAL_PURITY")
		{
			ChemicalProductHelper.SetPurityFeature(item, feature.realCondition);
			feature.SetExposed(false);
			return;
		}
		feature.SetConditions(feature.realCondition, feature.realCondition);
		feature.SetExposed(false);
	}
}
