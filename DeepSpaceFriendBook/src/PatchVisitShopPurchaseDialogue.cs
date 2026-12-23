using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 外出拜访店铺的商人购买后，原版 NegociationUIManager 会调用
/// PlayAcceptDealDialogueOnce / StoreClient.OnDealAccepted 弹出购买对话。
/// 这些对话会与独立气泡层的固定“谢谢惠顾”回复重复，部分原版 allDone 对话还会
/// 直接让顾客离场。这里只拦截 dsfb_shop_ 商人的自动对话，仍先执行原 onDealAccepted 回调。
/// </summary>
[HarmonyPatch(typeof(StoreClient), "OnDealAccepted", new Type[] { typeof(Dialogue) })]
internal static class PatchVisitShopPurchaseDialogue
{
	[HarmonyPrefix]
	private static bool Prefix(StoreClient __instance)
	{
		if (!VisitShop.Active || __instance == null || string.IsNullOrEmpty(__instance.identifier))
		{
			return true;
		}
		if (!__instance.identifier.StartsWith("dsfb_shop_", StringComparison.Ordinal))
		{
			return true;
		}
		Action callback = __instance.onDealAccepted;
		callback?.Invoke();
		VisitShop.NotifyDealAccepted();
		return false;
	}
}
