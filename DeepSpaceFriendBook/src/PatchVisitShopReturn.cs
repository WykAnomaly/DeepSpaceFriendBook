using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// DrJackson 商店面板的返回按钮会调用 MapUIManager.Return()。
/// 串门里的店铺不是独立外出地点，截获这次返回，改为回到拜访名单。
/// </summary>
[HarmonyPatch(typeof(MapUIManager), "Return")]
internal static class PatchVisitShopReturn
{
	private static bool Prefix()
	{
		if (!VisitShop.Active)
		{
			return true;
		}
		VisitSystem.ReturnToBook();
		return false;
	}
}
