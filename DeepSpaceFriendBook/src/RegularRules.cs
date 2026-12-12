using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 熟客白名单。两件事：
/// 1) 记录“当前是否在 StoreClientManager.HandleNormalClient 的调用窗口里”——只有这个窗口里
///    被 PickClient 选中的才是原版普通散客；剧情/事件/通缉/供应商等客人都走各自 handler，
///    不在这个窗口里，天然不会被熟客化。
/// 2) 可编辑的白名单（CustomerRules.json + 档案簿“顾客规则”页），默认由原版普通池生成，
///    玩家可以按 identifier 允许/禁止；新模组加进普通池的顾客会出现在列表里等待允许。
/// </summary>
internal static class RegularRules
{
	private const string FileName = "CustomerRules.json";

	private const int Version = 1;

	private static readonly HashSet<string> Allowed = new HashSet<string>(StringComparer.Ordinal);

	private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal);

	private static readonly string[] Factions = new string[5]
	{
		"FACTION_LOWER_LEVEL", "FACTION_BLACK_MARKET", "FACTION_UPPER_LEVEL", "FACTION_REVOLUTION", "FACTION_SECURITY"
	};

	private static int _normalDepth;

	private static bool _loaded;

	private static bool _seeded;

	private static DateTime _fileStamp = DateTime.MinValue;

	private static bool _warnedNoFile;

	internal static bool InNormalPath => _normalDepth > 0;

	internal static int AllowedCount => Allowed.Count;

	internal static void EnterNormalPath()
	{
		_normalDepth++;
	}

	internal static void ExitNormalPath()
	{
		if (_normalDepth > 0)
		{
			_normalDepth--;
		}
	}

	internal static void ResetPath()
	{
		_normalDepth = 0;
	}

	internal static bool IsAllowed(string identifier)
	{
		return !string.IsNullOrEmpty(identifier) && PrototypeCatalog.IsRegularPrototype(identifier) && Allowed.Contains(identifier);
	}

	internal static string NameOf(string identifier)
	{
		if (!string.IsNullOrEmpty(identifier) && Names.TryGetValue(identifier, out var value) && !string.IsNullOrEmpty(value))
		{
			return value;
		}
		return identifier;
	}

	internal static void SetAllowed(string identifier, bool allowed)
	{
		if (string.IsNullOrEmpty(identifier) || !PrototypeCatalog.IsRegularPrototype(identifier))
		{
			return;
		}
		if (allowed)
		{
			Allowed.Add(identifier);
		}
		else
		{
			Allowed.Remove(identifier);
		}
		SaveFile();
		Replacement.ClearCache();
		Log.Msg((allowed ? "允许" : "禁止") + "顾客类型成为熟客：" + NameOf(identifier) + "（" + identifier + "）");
	}

	internal static List<KeyValuePair<string, string>> Catalog()
	{
		List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
		foreach (KeyValuePair<string, string> item in Names)
		{
			list.Add(item);
		}
		list.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b)
		{
			bool flag = Allowed.Contains(a.Key);
			bool flag2 = Allowed.Contains(b.Key);
			if (flag != flag2)
			{
				return flag ? -1 : 1;
			}
			int num = string.Compare(a.Value, b.Value, StringComparison.Ordinal);
			return (num != 0) ? num : string.CompareOrdinal(a.Key, b.Key);
		});
		return list;
	}

	/// <summary>把“在原版普通路径里遇到、但没被允许”的原型登记下来，供玩家在档案簿里放行。</summary>
	internal static void NoteCandidate(StoreClient c)
	{
		if (c == null)
		{
			return;
		}
		try
		{
			string identifier = c.identifier;
			if (string.IsNullOrEmpty(identifier) || Names.ContainsKey(identifier))
			{
				return;
			}
			string value = string.IsNullOrEmpty(c.displayName) ? identifier : c.displayName;
			Names[identifier] = value;
			SaveFile();
			Log.Msg("发现未授权的普通顾客类型：" + value + "（" + identifier + "）——可在档案簿「顾客规则」里允许");
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("登记顾客类型失败：" + ex.Message);
			}
		}
	}

	internal static void EnsureReady()
	{
		try
		{
			LoadIfNeeded();
			Refresh();
			if (!_seeded)
			{
				Seed();
			}
			ApplyCatalogDefaults();
		}
		catch (Exception ex)
		{
			Log.Warn("初始化顾客白名单失败：" + ex.Message);
		}
	}

	private static void Seed()
	{
		if (PlayerStore.Instance == null)
		{
			return;
		}
		_seeded = true;
		int num = 0;
		try
		{
			HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
			foreach (string text in Factions)
			{
				RandomClientPool randomClientPool;
				try
				{
					randomClientPool = StoreClientList.GetRandomClientPool(text);
				}
				catch
				{
					continue;
				}
				if (randomClientPool == null || !hashSet.Add(randomClientPool.factionId) || randomClientPool.entries == null)
				{
					continue;
				}
				foreach (RandomClientPool.Entry entry in randomClientPool.entries)
				{
					try
					{
						StoreClient storeClient = entry.create();
						if (storeClient != null && !string.IsNullOrEmpty(storeClient.identifier))
						{
							Names[storeClient.identifier] = string.IsNullOrEmpty(storeClient.displayName) ? storeClient.identifier : storeClient.displayName;
							if (PrototypeCatalog.IsRegularPrototype(storeClient.identifier))
							{
								Allowed.Add(storeClient.identifier);
								num++;
							}
						}
					}
					catch
					{
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("扫描原版顾客池失败：" + ex.Message);
		}
		ApplyCatalogDefaults();
		SaveFile();
		Log.Msg("顾客白名单已生成：" + num + " 类原版普通顾客可成为熟客（文件 " + FilePath + "）");
		Log.Msg("白名单外的顾客永远不会被熟客化；要放行新模组的顾客，编辑该文件或在档案簿「顾客规则」页里允许。");
	}

	private static void ApplyCatalogDefaults()
	{
		try
		{
			bool changed = false;
			List<string> remove = new List<string>();
			foreach (string id in Allowed)
			{
				if (!PrototypeCatalog.IsRegularPrototype(id))
				{
					remove.Add(id);
				}
			}
			foreach (string id in remove)
			{
				Allowed.Remove(id);
				changed = true;
			}
			remove.Clear();
			foreach (string id in Names.Keys)
			{
				if (!PrototypeCatalog.IsRegularPrototype(id))
				{
					remove.Add(id);
				}
			}
			foreach (string id in remove)
			{
				Names.Remove(id);
				changed = true;
			}
			foreach (string id in PrototypeCatalog.RegularPrototypes)
			{
				if (Allowed.Add(id))
				{
					changed = true;
				}
				if (!Names.ContainsKey(id))
				{
					Names[id] = id;
					changed = true;
				}
			}
			foreach (string id in Jobs.AllPrototypes())
			{
				if (Allowed.Add(id))
				{
					changed = true;
				}
				if (!Names.ContainsKey(id))
				{
					Names[id] = id;
					changed = true;
				}
			}
			if (changed)
			{
				SaveFile();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("应用熟客原型总表失败：" + ex.Message);
		}
	}

	private static string FilePath
	{
		get
		{
			return Path.Combine(Const.ModFolder, FileName);
		}
	}

	private static void LoadIfNeeded()
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		try
		{
			string filePath = FilePath;
			if (!File.Exists(filePath))
			{
				if (!_warnedNoFile)
				{
					_warnedNoFile = true;
					Log.Msg("顾客白名单文件不存在，将生成：" + filePath);
				}
				return;
			}
			string json = File.ReadAllText(filePath, Encoding.UTF8);
			_seeded = json.IndexOf("\"seeded\":true", StringComparison.Ordinal) >= 0;
			Allowed.Clear();
			Names.Clear();
			ParseAllowed(json);
			ParseNames(json);
			_fileStamp = File.GetLastWriteTimeUtc(filePath);
		}
		catch (Exception ex)
		{
			Log.Warn("读取顾客白名单失败：" + ex.Message);
		}
	}

	internal static void Refresh()
	{
		try
		{
			string filePath = FilePath;
			if (!File.Exists(filePath))
			{
				return;
			}
			DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(filePath);
			if (lastWriteTimeUtc == _fileStamp)
			{
				return;
			}
			string json = File.ReadAllText(filePath, Encoding.UTF8);
			bool seeded = json.IndexOf("\"seeded\":true", StringComparison.Ordinal) >= 0;
			HashSet<string> hashSet = AllowListFrom(json);
			Dictionary<string, string> names = NameMapFrom(json);
			Allowed.Clear();
			foreach (string item in hashSet)
			{
				Allowed.Add(item);
			}
			Names.Clear();
			foreach (KeyValuePair<string, string> item2 in names)
			{
				Names[item2.Key] = item2.Value;
			}
			_seeded = seeded || _seeded;
			_fileStamp = lastWriteTimeUtc;
			ApplyCatalogDefaults();
			Log.Msg("顾客白名单已热重载：" + Allowed.Count + " 类允许（" + filePath + "）");
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("热重载顾客白名单失败：" + ex.Message);
			}
		}
	}

	private static void SaveFile()
	{
		try
		{
			string filePath = FilePath;
			StringBuilder stringBuilder = new StringBuilder(1024);
			stringBuilder.Append("{\n  \"version\": ").Append(Version).Append(",\n  \"seeded\": ").Append(_seeded ? "true" : "false").Append(",\n  \"_note\": \"allowed = 可以变成熟客的原版顾客 identifier；删掉一行就是禁止。改动即时生效，也可在游戏档案簿里切换。\",\n  \"allowed\": [");
			bool flag = true;
			foreach (string item in Allowed)
			{
				if (!flag)
				{
					stringBuilder.Append(", ");
				}
				flag = false;
				stringBuilder.Append('"').Append(Profile.Escape(item)).Append('"');
			}
			stringBuilder.Append("],\n  \"names\": {");
			bool flag2 = true;
			foreach (KeyValuePair<string, string> pair in Names)
			{
				if (!flag2)
				{
					stringBuilder.Append(", ");
				}
				flag2 = false;
				stringBuilder.Append('"').Append(Profile.Escape(pair.Key)).Append("\": \"").Append(Profile.Escape(pair.Value)).Append('"');
			}
			stringBuilder.Append("}\n}\n");
			File.WriteAllText(filePath, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			_fileStamp = File.GetLastWriteTimeUtc(filePath);
		}
		catch (Exception ex)
		{
			Log.Error("写入顾客白名单失败", ex);
		}
	}

	private static void ParseAllowed(string json)
	{
		foreach (string item in AllowListFrom(json))
		{
			Allowed.Add(item);
		}
	}

	private static HashSet<string> AllowListFrom(string json)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		if (string.IsNullOrEmpty(json))
		{
			return hashSet;
		}
		int num = json.IndexOf("\"allowed\"", StringComparison.Ordinal);
		if (num < 0)
		{
			return hashSet;
		}
		int num2 = json.IndexOf('[', num);
		int num3 = ((num2 >= 0) ? json.IndexOf(']', num2) : (-1));
		if (num2 < 0 || num3 < 0)
		{
			return hashSet;
		}
		string text = json.Substring(num2 + 1, num3 - num2 - 1);
		int num4 = 0;
		while (num4 < text.Length)
		{
			int num5 = text.IndexOf('"', num4);
			if (num5 < 0)
			{
				break;
			}
			int i = num5 + 1;
			StringBuilder stringBuilder = new StringBuilder();
			bool flag = false;
			for (; i < text.Length; i++)
			{
				char c = text[i];
				if (c == '\\' && i + 1 < text.Length)
				{
					stringBuilder.Append(text[i + 1]);
					i++;
				}
				else
				{
					if (c == '"')
					{
						flag = true;
						break;
					}
					stringBuilder.Append(c);
				}
			}
			if (flag)
			{
				string text2 = stringBuilder.ToString();
				if (!string.IsNullOrEmpty(text2))
				{
					hashSet.Add(text2);
				}
				num4 = i + 1;
			}
			else
			{
				break;
			}
		}
		return hashSet;
	}

	private static void ParseNames(string json)
	{
		foreach (KeyValuePair<string, string> item in NameMapFrom(json))
		{
			Names[item.Key] = item.Value;
		}
	}

	private static Dictionary<string, string> NameMapFrom(string json)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
		if (string.IsNullOrEmpty(json))
		{
			return dictionary;
		}
		int num = json.IndexOf("\"names\"", StringComparison.Ordinal);
		if (num < 0)
		{
			return dictionary;
		}
		int num2 = json.IndexOf('{', num);
		int num3 = ((num2 >= 0) ? json.IndexOf('}', num2) : (-1));
		if (num2 < 0 || num3 < 0)
		{
			return dictionary;
		}
		string text = json.Substring(num2 + 1, num3 - num2 - 1);
		int num4 = 0;
		while (num4 < text.Length)
		{
			string text2;
			int num5 = ReadString(text, num4, out text2);
			if (num5 < 0)
			{
				break;
			}
			int num6 = text.IndexOf(':', num5);
			if (num6 < 0)
			{
				break;
			}
			string text3;
			int num7 = ReadString(text, num6 + 1, out text3);
			if (num7 < 0)
			{
				break;
			}
			dictionary[text2] = text3;
			num4 = num7;
		}
		return dictionary;
	}

	private static int ReadString(string s, int start, out string value)
	{
		value = null;
		int num = s.IndexOf('"', start);
		if (num < 0)
		{
			return -1;
		}
		StringBuilder stringBuilder = new StringBuilder();
		int i = num + 1;
		bool flag = false;
		for (; i < s.Length; i++)
		{
			char c = s[i];
			if (c == '\\' && i + 1 < s.Length)
			{
				stringBuilder.Append(s[i + 1]);
				i++;
			}
			else
			{
				if (c == '"')
				{
					flag = true;
					break;
				}
				stringBuilder.Append(c);
			}
		}
		if (!flag)
		{
			return -1;
		}
		value = stringBuilder.ToString();
		return i + 1;
	}
}
