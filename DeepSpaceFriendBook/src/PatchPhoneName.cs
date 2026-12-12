using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 电话簿/通话界面只认 locID 查表，玩家自定义的熟客名塞不进去；
/// 只对我们自己打标的联系人改成显示 displayName，原版联系人原样放行。
/// </summary>
[HarmonyPatch(typeof(StorePhoneClient), "GetLocalizedDisplayName")]
internal static class PatchPhoneName
{
	internal static bool Prefix(StorePhoneClient __instance, ref string __result)
	{
		try
		{
			if (__instance?.alias == null)
			{
				return true;
			}
			foreach (string item in __instance.alias)
			{
				if (!string.IsNullOrEmpty(item) && item.StartsWith("rr_phone_", System.StringComparison.Ordinal))
				{
					__result = __instance.displayName;
					return false;
				}
			}
		}
		catch
		{
		}
		return true;
	}
}
