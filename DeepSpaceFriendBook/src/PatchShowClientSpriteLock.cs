using System;
using HarmonyLib;
using UnityEngine;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(SpriteDict), "ShowClientSprite", new Type[] { typeof(string) })]
internal static class PatchShowClientSpriteLock
{
	[HarmonyPostfix]
	[HarmonyPriority(-1000)]
	internal static void Postfix(SpriteDict __instance, string __0, ref Sprite __result)
	{
		Arrival.LockRenderedSprite(__instance, __0, ref __result);
	}
}
