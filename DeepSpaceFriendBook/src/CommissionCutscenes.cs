using System;

namespace DeepSpaceFriendBook;

/// <summary>委托专属演出入口。先保留接入点；pied_piper 由后续的铅管/屠宰机真实物品演出实现。</summary>
internal static class CommissionCutscenes
{
	internal static void TryPlay(string action, CommissionDef def, Profile principal, Profile trustee)
	{
		try
		{
			Log.Msg("委托演出触发：" + action + "（" + def?.Id + "）");
			if (string.Equals(action, "pied_piper", StringComparison.OrdinalIgnoreCase))
			{
				PiedPiperCutscene.Play(trustee);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("委托演出失败：" + ex.Message);
		}
	}
}
