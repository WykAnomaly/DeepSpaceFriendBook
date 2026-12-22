using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>复用原版 Interactable → IClickable → StoreClientMono.OnClick 的点击判定。</summary>
[HarmonyPatch(typeof(StoreClientMono), "OnClick")]
internal static class PatchClientClickNightOuting
{
	internal static bool Prefix()
	{
		try
		{
			if (!Hook.Armed)
			{
				return true;
			}
			if (StoreUIManager.Instance == null || StoreUIManager.Instance.isShootingMode || StoreUIManager.Instance.isMagnifyingMode)
			{
				return true;
			}
			StoreClientInstance current = PlayerStore.Instance?.currentClientInstance;
			if (current == null)
			{
				return true;
			}
			StoreClient client = current.GetClientBlueprint();
			Profile profile = ActiveVisits.Get(client);
			if (profile == null)
			{
				return true;
			}
			ProfileDossier.Open(profile.id);
			if (profile.favor < Const.ContactFavor)
			{
				return false;
			}
			if (DialogueGate.IsCustomerTalking())
			{
				return false;
			}
			NightOuting.OpenTopic(profile);
			return false;
		}
		catch (Exception ex)
		{
			Log.Warn("点击熟客打开档案卡或夜间邀请失败：" + ex.Message);
			return true;
		}
	}
}
