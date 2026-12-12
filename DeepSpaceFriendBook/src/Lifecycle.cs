using System;

namespace DeepSpaceFriendBook;

internal static class Lifecycle
{
	internal static void OnShutterOpened()
	{
		try
		{
			if (!Hook.Armed)
			{
				return;
			}
			RegularRules.EnsureReady();
			Settings.RegisterCustomerRules();
			Traits.RefreshAll();
		}
		catch (Exception ex)
		{
			Log.Error("开门流程失败", ex);
		}
	}
}
