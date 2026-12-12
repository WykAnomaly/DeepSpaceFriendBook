using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(SpriteDict), "GetSprite", new Type[] { typeof(string) })]
internal static class PatchGetSpriteGuard
{
	[HarmonyPrefix]
	[HarmonyPriority(600)]
	internal static void Prefix(ref string key)
	{
		string text = Arrival.LockedSpriteOverride(key);
		if (!string.IsNullOrEmpty(text))
		{
			key = text;
		}
	}
}
