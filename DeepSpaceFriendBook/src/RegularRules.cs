using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>
/// 顾客规则：
/// 1) 记录“当前是否在 StoreClientManager.HandleNormalClient 的调用窗口里”——只有这个窗口里
///    被 PickClient 选中的才是原版普通散客；剧情/事件/通缉/供应商等客人都走各自 handler，
///    不在这个窗口里，天然不会被熟客化。
/// 2) CustomerRules.json 只保存当前配置禁用的原型（黑名单；names 仅为显示名缓存）；
///    可转化的原型与职业映射由 PrototypeJobs.json 决定。
/// </summary>
internal static class RegularRules
{
	private const string FileName = "CustomerRules.json";

	private const int Version = 2;

	private static readonly HashSet<string> Disabled = new HashSet<string>(StringComparer.Ordinal);

	private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal);

	private static int _normalDepth;

	private static bool _loaded;

	private static DateTime _fileStamp = DateTime.MinValue;

	private static bool _warnedNoFile;

	internal static bool InNormalPath => _normalDepth > 0;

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
		return !string.IsNullOrEmpty(identifier) && PrototypeJobMap.JobsFor(identifier).Count > 0 && !Disabled.Contains(identifier);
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
		if (string.IsNullOrEmpty(identifier) || PrototypeJobMap.JobsFor(identifier).Count == 0)
		{
			return;
		}
		bool changed = allowed ? Disabled.Remove(identifier) : Disabled.Add(identifier);
		if (!changed)
		{
			return;
		}
		SaveFile();
		Replacement.ClearCache();
		Log.Msg((allowed ? "启用" : "禁用") + "顾客转化：" + NameOf(identifier) + "（" + identifier + "）");
	}

	internal static List<KeyValuePair<string, string>> Catalog()
	{
		List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
		foreach (string id in PrototypeJobMap.AllPrototypes())
		{
			string value = NameOf(id);
			list.Add(new KeyValuePair<string, string>(id, value));
		}
		list.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b)
		{
			bool flag = IsAllowed(a.Key);
			bool flag2 = IsAllowed(b.Key);
			if (flag != flag2)
			{
				return flag ? -1 : 1;
			}
			int num = string.Compare(a.Value, b.Value, StringComparison.Ordinal);
			return (num != 0) ? num : string.CompareOrdinal(a.Key, b.Key);
		});
		return list;
	}

	internal static void EnsureReady()
	{
		try
		{
			LoadIfNeeded();
			Refresh();
		}
		catch (Exception ex)
		{
			Log.Warn("初始化顾客规则失败：" + ex.Message);
		}
	}

	internal static void Refresh()
	{
		try
		{
			string path = FilePath;
			if (!File.Exists(path))
			{
				return;
			}
			DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(path);
			if (lastWriteTimeUtc == _fileStamp)
			{
				return;
			}
			string json = File.ReadAllText(path, Encoding.UTF8);
			bool migrated = ApplyJson(json);
			_fileStamp = lastWriteTimeUtc;
			if (migrated)
			{
				SaveFile();
			}
			Log.Msg("顾客规则已热重载：禁用 " + Disabled.Count + " 类（" + path + "）");
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("热重载顾客规则失败：" + ex.Message);
			}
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
			string path = FilePath;
			if (!File.Exists(path))
			{
				if (!_warnedNoFile)
				{
					_warnedNoFile = true;
					Log.Msg("顾客规则文件不存在，将按默认可转化集合运行：" + path);
				}
				return;
			}
			string json = File.ReadAllText(path, Encoding.UTF8);
			bool migrated = ApplyJson(json);
			_fileStamp = File.GetLastWriteTimeUtc(path);
			if (migrated)
			{
				SaveFile();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取顾客规则失败：" + ex.Message);
		}
	}

	/// <summary>读取 v2 黑名单；旧的 v1 allowed/names 文件会迁移为 disabled（names - allowed）。</summary>
	private static bool ApplyJson(string json)
	{
		JObject root = JObject.Parse(json);
		Disabled.Clear();
		Names.Clear();
		ReadStrings(root["disabled"], Disabled);
		ReadNames(root["names"], Names);
		if (root["disabled"] == null && root["allowed"] is JArray)
		{
			HashSet<string> allowed = new HashSet<string>(StringComparer.Ordinal);
			ReadStrings(root["allowed"], allowed);
			foreach (string key in new List<string>(Names.Keys))
			{
				if (!allowed.Contains(key))
				{
					Disabled.Add(key);
				}
			}
			return true;
		}
		return false;
	}

	private static void ReadStrings(JToken token, HashSet<string> into)
	{
		if (!(token is JArray array))
		{
			return;
		}
		foreach (JToken item in array)
		{
			string text = item?.Value<string>();
			if (!string.IsNullOrEmpty(text))
			{
				into.Add(text);
			}
		}
	}

	private static void ReadNames(JToken token, Dictionary<string, string> into)
	{
		if (!(token is JObject obj))
		{
			return;
		}
		foreach (JProperty property in obj.Properties())
		{
			string text = property.Value?.Value<string>();
			if (!string.IsNullOrEmpty(text))
			{
				into[property.Name] = text;
			}
		}
	}

	private static void SaveFile()
	{
		try
		{
			JObject root = new JObject();
			root["version"] = Version;
			root["_note"] = "disabled = 当前配置禁用的原版顾客 identifier；可转化原型与对应职业由 PrototypeJobs.json 决定。";
			JArray disabled = new JArray();
			List<string> ids = new List<string>(Disabled);
			ids.Sort(StringComparer.Ordinal);
			foreach (string id in ids)
			{
				disabled.Add(id);
			}
			root["disabled"] = disabled;
			JObject names = new JObject();
			foreach (KeyValuePair<string, string> pair in Names)
			{
				names[pair.Key] = pair.Value;
			}
			root["names"] = names;
			string text = root.ToString(Formatting.Indented).Replace("\r\n", "\n");
			File.WriteAllText(FilePath, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			_fileStamp = File.GetLastWriteTimeUtc(FilePath);
		}
		catch (Exception ex)
		{
			Log.Error("写入顾客规则失败", ex);
		}
	}
}
