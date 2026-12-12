using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>落魄贵族：好感 >60 时，他买任何东西都多付 5%，作为物品 feature 显示在出售 UI。</summary>
[HarmonyPatch(typeof(GameItem), "OnAddedToWeightedArea")]
internal static class PatchFallenNobleTip
{
	internal static void Postfix(GameItem __instance, bool ignoreOnItemAddedToWeighted)
	{
		try
		{
			if (__instance == null || !GeneralHelper.IsItemOwned(__instance))
			{
				return;
			}
			StoreClientInstance current = PlayerStore.Instance?.currentClientInstance;
			if (current == null)
			{
				return;
			}
			StoreClient client = current.GetClientBlueprint();
			if (client == null || (client.clientIntent != StoreClient.ClientIntent.BUY && client.clientIntent != StoreClient.ClientIntent.SELLNBUY))
			{
				return;
			}
			Profile profile = ActiveVisits.Get(client);
			if (profile == null)
			{
				profile = Arrival.ProfileFromClient(client);
			}
			if (profile == null || profile.experienceId != "exp.fallen_noble" || profile.favor <= 60)
			{
				return;
			}
			__instance.RemoveFeatureByCategory("rr_noble_tip");
			ItemFeature itemFeature = new ItemFeature(ItemFeature.FeatureType.TemporarySelling);
			itemFeature.identifier = "rr_noble_tip";
			itemFeature.category = "rr_noble_tip";
			itemFeature.valueStage = ItemFeature.ValueStage.Market;
			itemFeature.isFeatureMatch = true;
			itemFeature.SetPreExposedValueMod(5);
			string text = L10n.T("ui.eeffefd5a76a");
			itemFeature.SetPublicDisplay(text);
			itemFeature.SetActualDisplay(text);
			__instance.AddItemFeature(itemFeature);
		}
		catch (Exception ex)
		{
			Log.Warn("落魄贵族小费失败：" + ex.Message);
		}
	}
}
