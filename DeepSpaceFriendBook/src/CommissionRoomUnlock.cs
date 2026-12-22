using System;

namespace DeepSpaceFriendBook;

/// <summary>会客室通过王尔德的人脉升级解锁。</summary>
internal static class CommissionRoomUnlock
{
	internal const string UpgradeId = Const.ModId + ".COMMISSION_ROOM";

	internal static bool Unlocked => ModHelper.IsNetworkUpgradeUnlocked(UpgradeId);

	internal static void Register()
	{
		try
		{
			ModHelper.AddNetworkUpgrade(
				Const.ModId,
				UpgradeId,
				500,
				"Store",
				() => Localization.Get("network.commission_room.title"),
				() => Localization.Get("network.commission_room.desc"),
				null);
			Log.Msg("王尔德的恩惠：会客室解锁项已注册。");
		}
		catch (Exception ex)
		{
			Log.Error("注册会客室解锁项失败", ex);
		}
	}
}
