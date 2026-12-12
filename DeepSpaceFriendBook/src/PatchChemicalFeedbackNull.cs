using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(StoreClientManager), "HandleChemicalFeedbackClient")]
internal static class PatchChemicalFeedbackNull
{
	internal static void Prefix(StoreClientManager __instance)
	{
		try
		{
			__instance?.chemicalFeedbackStack?.RemoveAll(c => c == null);
		}
		catch
		{
		}
	}
}
