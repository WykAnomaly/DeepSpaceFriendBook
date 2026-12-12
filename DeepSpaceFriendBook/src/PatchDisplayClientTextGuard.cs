using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(DialogUIManager), "DisplayClientText")]
internal static class PatchDisplayClientTextGuard
{
	[HarmonyPrefix]
	[HarmonyPriority(610)]
	internal static void Prefix()
	{
		Arrival.ReassertLockedSprite();
	}
}
