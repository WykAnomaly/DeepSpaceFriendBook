using System;
using System.Collections.Generic;
using System.Text;

namespace DeepSpaceFriendBook;

internal static class Registry
{
	private const string MainDir = "saves";

	private const string DataKey = "profiles_v1";

	private static readonly Dictionary<string, Profile> Map = new Dictionary<string, Profile>();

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

	internal static string Slot()
	{
		try
		{
			return "slot" + (PlayerStore.Instance?.saveSlotId ?? 0);
		}
		catch
		{
			return "slot0";
		}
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
		try
		{
			ModHelper.DeleteModDataFile("deep_space_friend_book", "saves/" + Slot() + "/regulars.json");
		}
		catch
		{
		}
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

	internal static void SaveMain()
	{
		string text = SerializeAll();
		try
		{
			ModHelper.SetModData("deep_space_friend_book", "profiles_v1", text);
		}
		catch (Exception ex)
		{
			Log.Error("写入存档数据失败", ex);
		}
		try
		{
			ModHelper.WriteModDataFileText("deep_space_friend_book", "saves/" + Slot() + "/regulars.json", text);
		}
		catch
		{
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
			string json2 = null;
			try
			{
				string text = "saves/" + Slot() + "/regulars.json";
				if (ModHelper.ModDataFileExists("deep_space_friend_book", text))
				{
					json2 = ModHelper.ReadModDataFileText("deep_space_friend_book", text);
				}
			}
			catch
			{
			}
			Dictionary<string, Profile> dictionary = ParseProfiles(json);
			Dictionary<string, Profile> dictionary2 = ParseProfiles(json2);
			if (dictionary.Count > 0)
			{
				Apply(dictionary);
				string text2 = ((dictionary2.Count > 0) ? ("；磁盘备份 " + dictionary2.Count + " 份（旧进度，未采用）") : "");
				Log.Msg("读入档案 " + dictionary.Count + " 份（存档数据" + text2 + "）");
				return;
			}
			if (dictionary2.Count > 0)
			{
				Apply(dictionary2);
				Log.Msg("存档数据为空但磁盘备份有 " + dictionary2.Count + " 份档案（上一局残值污染），已采用磁盘数据并回写存档");
				try
				{
					ModHelper.SetModData("deep_space_friend_book", "profiles_v1", SerializeAll());
					return;
				}
				catch
				{
					return;
				}
			}
			Log.Msg("无档案数据（新档）");
		}
		catch (Exception ex)
		{
			Log.Error("读主档案文件失败", ex);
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
