using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(DialogUIManager), "StartDialogue", new Type[]
{
	typeof(Dialogue),
	typeof(bool)
})]
internal static class PatchStartDialogueGuard
{
	[HarmonyPostfix]
	[HarmonyPriority(600)]
	internal static void Postfix()
	{
		Arrival.ReassertLockedSprite();
	}
}
