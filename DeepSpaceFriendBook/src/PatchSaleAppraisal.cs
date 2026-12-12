using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(PlayerStore), "SellItem", new System.Type[]
{
	typeof(GameItem)
})]
internal static class PatchSaleAppraisal
{
	internal static void Prefix(GameItem __0)
	{
		Gifts.CaptureAppraised(__0);
	}
}
