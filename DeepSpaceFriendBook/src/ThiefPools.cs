using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 神偷的固定池：只收 LUXURY_ITEM，再按其它标签分成 日用品/食物/水/药品/工具/特殊。
/// 池子在第一次使用时从物品目录构建并缓存。
/// </summary>
internal static class ThiefPools
{
	internal static readonly string[] Names = new string[6] { "daily", "food", "water", "medical", "tool", "special" };

	private static Dictionary<string, List<string>> _pools;

	internal static string Label(string pool)
	{
		return pool switch
		{
			"daily" => L10n.T("ui.975a102891da"), 
			"food" => L10n.T("ui.48445a6dc011"), 
			"water" => L10n.T("ui.d651cd627d22"), 
			"medical" => L10n.T("ui.268af8fea222"), 
			"tool" => L10n.T("ui.042191450628"), 
			_ => L10n.T("ui.a1f90fa3eb64"), 
		};
	}

	internal static List<string> Get(string pool)
	{
		Ensure();
		if (_pools.TryGetValue(pool, out var value))
		{
			return value;
		}
		return new List<string>();
	}

	internal static string[] Draw(string pool, int count)
	{
		List<string> list = Get(pool);
		if (list.Count == 0)
		{
			return new string[0];
		}
		List<string> list2 = new List<string>(list);
		string[] array = new string[count];
		for (int i = 0; i < count; i++)
		{
			if (list2.Count == 0)
			{
				list2.AddRange(list);
			}
			int index = RNG.GetRandomInt(0, list2.Count - 1);
			array[i] = list2[index];
			list2.RemoveAt(index);
		}
		return array;
	}

	private static void Ensure()
	{
		if (_pools != null)
		{
			return;
		}
		_pools = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		foreach (string name in Names)
		{
			_pools[name] = new List<string>();
		}
		try
		{
			foreach (string identifier in DirectoryMaster.GetIdentifierList<GameItem>())
			{
				try
				{
					GameItem gameItem = DirectoryMaster.Item(identifier, isOwned: false);
					if (gameItem == null || !gameItem.IsTag("LUXURY_ITEM"))
					{
						continue;
					}
					if (identifier == "luxury_supply_crate")
					{
						continue;
					}
					if (gameItem.IsGameItemType("MODULE") || gameItem.IsGameItemType("NODE") || gameItem.IsTag("MODULE") || identifier.StartsWith("system_module") || identifier.StartsWith("farm_module") || identifier.StartsWith("node_"))
					{
						continue;
					}
					string key;
					if (gameItem.IsTag("FOOD"))
					{
						key = "food";
					}
					else if (gameItem.IsTag("WATER"))
					{
						key = "water";
					}
					else if (gameItem.IsTag("MEDICAL"))
					{
						key = "medical";
					}
					else if (gameItem.IsTag("HOUSEHOLD_GOOD"))
					{
						key = "daily";
					}
					else if (gameItem.IsTag("TOOL"))
					{
						key = "tool";
					}
					else
					{
						key = "special";
					}
					_pools[key].Add(identifier);
				}
				catch
				{
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("构建神偷池失败：" + ex.Message);
		}
		foreach (KeyValuePair<string, List<string>> pool in _pools)
		{
			Log.Msg("神偷池 " + pool.Key + "：" + pool.Value.Count + " 件");
		}
	}
}
