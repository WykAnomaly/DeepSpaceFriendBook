using System;
using System.Collections.Generic;
using System.Text;

namespace DeepSpaceFriendBook;

internal static class Registry
{
	private static readonly Dictionary<string, Profile> Map = new Dictionary<string, Profile>();

	private static int _batchDepth;

	private static bool _batchDirty;

	internal static int Count => Map.Count;

	internal static IEnumerable<Profile> All => Map.Values;

	internal static int RegularCount
	{
		get
		{
			int num = 0;
			foreach (Profile value in Map.Values)
			{
				if (value != null && value.trades > 0)
				{
					num++;
				}
			}
			return num;
		}
	}

	internal static bool NameTaken(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		if (Settings.AllowDuplicateNames)
		{
			return false;
		}
		foreach (Profile value in Map.Values)
		{
			if (value.displayName == name)
			{
				return true;
			}
		}
		return false;
	}

	internal static Profile FindByName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		Profile profile = null;
		foreach (Profile value in Map.Values)
		{
			if (value != null && !(value.displayName != name))
			{
				
				{
					return value;
				}
				if (profile == null)
				{
					profile = value;
				}
			}
		}
		return profile;
	}

	internal static int Day()
	{
		try
		{
			return StoreStation.GetDayCounter();
		}
		catch
		{
			return 0;
		}
	}

	internal static Profile Get(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		if (!Map.TryGetValue(id, out var value))
		{
			return null;
		}
		return value;
	}

	internal static void Put(Profile p)
	{
		if (p != null && !string.IsNullOrEmpty(p.id))
		{
			Map[p.id] = p;
			SaveMain();
		}
	}

	internal static bool Remove(string id)
	{
		if (Map.Remove(id))
		{
			SaveMain();
			return true;
		}
		return false;
	}

	internal static void ClearAll()
	{
		Map.Clear();
		SaveMain();
	}

	internal static void EnsureLoaded()
	{
		if (Map.Count > 0)
		{
			return;
		}
		try
		{
			LoadMain();
			if (Map.Count > 0)
			{
				Log.Msg("档案簿打开前补读：" + Map.Count + " 份");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("补读档案失败：" + ex.Message);
		}
	}

	internal static void BeginBatch()
	{
		_batchDepth++;
	}

	internal static void EndBatch()
	{
		if (_batchDepth <= 0)
		{
			return;
		}
		_batchDepth--;
		if (_batchDepth == 0 && _batchDirty)
		{
			_batchDirty = false;
			SaveMainNow();
		}
	}

	internal static void SaveMain()
	{
		if (_batchDepth > 0)
		{
			_batchDirty = true;
			return;
		}
		SaveMainNow();
	}

	private static void SaveMainNow()
	{
		string text = SerializeAll();
		try
		{
			// 只更新当前游戏存档里的 ModData；落盘由原版存档流程负责。
			ModHelper.SetModData("deep_space_friend_book", "profiles_v1", text);
		}
		catch (Exception ex)
		{
			Log.Error("更新存档数据失败", ex);
		}
	}

	internal static string SerializeAll()
	{
		StringBuilder stringBuilder = new StringBuilder(4096);
		stringBuilder.Append("{\"v\":1,\"profiles\":[");
		bool flag = true;
		foreach (Profile value2 in Map.Values)
		{
			if (!flag)
			{
				stringBuilder.Append(',');
			}
			flag = false;
			stringBuilder.Append(value2.ToJson());
		}
		stringBuilder.Append("]");
		stringBuilder.Append('}');
		return stringBuilder.ToString();
	}

	internal static void LoadMain()
	{
		Map.Clear();
		try
		{
			string json = null;
			try
			{
				json = ModHelper.GetModData("deep_space_friend_book", "profiles_v1", (string)null);
			}
			catch
			{
			}
			Dictionary<string, Profile> dictionary = ParseProfiles(json);
			if (dictionary.Count > 0)
			{
				Apply(dictionary);
				Log.Msg("读入档案 " + dictionary.Count + " 份");
				return;
			}
			Log.Msg("无档案数据（新档）");
		}
		catch (Exception ex)
		{
			Log.Error("读取主档案数据失败", ex);
		}
	}

	private static void Apply(Dictionary<string, Profile> profiles)
	{
		Map.Clear();
		if (profiles != null)
		{
			foreach (KeyValuePair<string, Profile> profile in profiles)
			{
				Map[profile.Key] = profile.Value;
			}
		}
	}

	internal static void Deserialize(string json)
	{
		Apply(ParseProfiles(json));
	}

	private static Dictionary<string, Profile> ParseProfiles(string json)
	{
		Dictionary<string, Profile> dictionary = new Dictionary<string, Profile>();
		if (string.IsNullOrEmpty(json))
		{
			return dictionary;
		}
		int num = json.IndexOf("\"profiles\":[", StringComparison.Ordinal);
		if (num < 0)
		{
			return dictionary;
		}
		num = json.IndexOf('[', num);
		if (num < 0)
		{
			return dictionary;
		}
		int num2 = 0;
		int num3 = -1;
		for (int i = num + 1; i < json.Length; i++)
		{
			switch (json[i])
			{
			case '{':
				if (num2 == 0)
				{
					num3 = i;
				}
				num2++;
				break;
			case '}':
				num2--;
				if (num2 == 0 && num3 >= 0)
				{
					Profile profile = Profile.FromJson(json.Substring(num3, i - num3 + 1));
					if (profile != null && !string.IsNullOrEmpty(profile.id))
					{
						dictionary[profile.id] = profile;
					}
					num3 = -1;
				}
				break;
			}
		}
		return dictionary;
	}

	internal static void LoadForCurrentDay()
	{
		try
		{
			LoadMain();
		}
		catch (Exception ex)
		{
			Log.Error("读档失败", ex);
		}
	}

	internal static void PrunePending()
	{
		try
		{
			List<string> list = new List<string>();
			foreach (Profile value in Map.Values)
			{
				if (value != null && (value.trades == 0 || value.pendingRemoval))
				{
					list.Add(value.id);
				}
			}
			if (list.Count == 0)
			{
				return;
			}
			foreach (string item in list)
			{
				Profile profile = Get(item);
				if (profile != null && profile.pendingRemoval)
				{
					Phone.Retire(profile);
				}
				Map.Remove(item);
			}
			SaveMain();
			Log.Msg("清理未成交的潜力档案 " + list.Count + " 份（上次没走到离店回调）");
		}
		catch (Exception ex)
		{
			Log.Warn("清理潜力档案失败：" + ex.Message);
		}
	}
}
