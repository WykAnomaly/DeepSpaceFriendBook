using System;

namespace DeepSpaceFriendBook;

internal static class Drop
{
	internal static bool IntoStore(GameItem item)
	{
		if (item == null)
		{
			return false;
		}
		EmporiumEntry instance = EmporiumEntry.Instance;
		if (instance == null)
		{
			return false;
		}
		if (Try(instance.frontInvinvElement, item, mid: true))
		{
			return true;
		}
		if (Try(instance.invElement, item, mid: false))
		{
			return true;
		}
		AfterhourLocation current = MapUIManager.Instance != null ? MapUIManager.Instance.Current : null;
		if ((current == null || current.UsesAfterhourBag) && Try(instance.afterhourInventory, item, mid: false))
		{
			return true;
		}
		return false;
	}

	internal static void IntoStoreOrDiscard(GameItem item, string what)
	{
		if (IntoStore(item))
		{
			return;
		}
		Log.Warn(what + " 无处可放（柜台/库存/地面都满），已丢弃");
		try
		{
			item?.Destroy();
		}
		catch
		{
		}
	}

	private static bool Try(GameGridInventory grid, GameItem item, bool mid)
	{
		if (grid == null || item == null)
		{
			return false;
		}
		try
		{
			return (mid ? GraphUtils.TryAcceptAllMid(grid, item) : GraphUtils.TryAcceptAll(grid, item)) == 0;
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("放置物品异常：" + ex.Message);
			}
			return false;
		}
	}
}
