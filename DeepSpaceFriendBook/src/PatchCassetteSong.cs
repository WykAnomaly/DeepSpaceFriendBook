using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(MachineCassettePlayer), "PlayTrackAtIndex", new Type[]
{
	typeof(GameItem),
	typeof(List<string>),
	typeof(int)
})]
internal static class PatchCassetteSong
{
	internal static void Postfix(List<string> trackList, int index)
	{
		try
		{
			if (trackList != null && index >= 0 && index < trackList.Count)
			{
				InviteSongs.OnTrackPlayed(trackList[index]);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("磁带点歌事件失败：" + ex.Message);
		}
	}
}