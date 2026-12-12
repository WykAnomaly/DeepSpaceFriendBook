using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 统一本地化：读取 Mods/DeepSpaceFriendBook/Localization/*.json。
/// 每个条目固定为 { "id": "...", "zh": "...", "en": "..." }，
/// id 后的第一个语言字段是没有当前语言时的默认值。
/// </summary>
internal static class Localization
{
	private const string FolderName = "Localization";

	private sealed class Entry
	{
		internal string Id;
		internal List<KeyValuePair<string, string>> Values = new List<KeyValuePair<string, string>>();
	}

	private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

	private static bool _loaded;

	private static long _stamp;

	private static float _nextCheck;

	internal static string Get(string id)
	{
		Ensure();
		if (string.IsNullOrEmpty(id) || !Entries.TryGetValue(id, out var entry) || entry.Values.Count == 0)
		{
			return id;
		}
		string lang = LanguageKey();
		foreach (KeyValuePair<string, string> pair in entry.Values)
		{
			if (string.Equals(pair.Key, lang, StringComparison.OrdinalIgnoreCase))
			{
				return pair.Value;
			}
		}
		foreach (KeyValuePair<string, string> pair in entry.Values)
		{
			if (lang.StartsWith(pair.Key, StringComparison.OrdinalIgnoreCase))
			{
				return pair.Value;
			}
		}
		return entry.Values[0].Value;
	}

	internal static string Format(string id, params object[] args)
	{
		string text = Get(id);
		if (args == null || args.Length == 0)
		{
			return text;
		}
		try
		{
			return string.Format(CultureInfo.InvariantCulture, text, args);
		}
		catch
		{
			return text;
		}
	}

	internal static string[] Group(string idPrefix)
	{
		Ensure();
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, Entry> pair in Entries)
		{
			if (pair.Key.StartsWith(idPrefix + "#", StringComparison.Ordinal))
			{
				list.Add(pair.Key);
			}
		}
		list.Sort(delegate(string a, string b)
		{
			int ia = Suffix(a);
			int ib = Suffix(b);
			return (ia != ib) ? ia.CompareTo(ib) : string.CompareOrdinal(a, b);
		});
		string[] result = new string[list.Count];
		for (int i = 0; i < list.Count; i++)
		{
			result[i] = Get(list[i]);
		}
		return result;
	}

	private static int Suffix(string id)
	{
		int index = id.LastIndexOf('#');
		int value;
		return (index >= 0 && int.TryParse(id.Substring(index + 1), out value)) ? value : 0;
	}

	internal static string[] PickLines(string idPrefix)
	{
		string[] variants = Group(idPrefix);
		if (variants.Length == 0)
		{
			return null;
		}
		return new string[1] { variants[RNG.GetRandomInt(0, variants.Length - 1)] };
	}

	internal static bool Has(string id)
	{
		Ensure();
		return !string.IsNullOrEmpty(id) && Entries.ContainsKey(id);
	}

	internal static string LanguageKey()
	{
		string code = "";
		try
		{
			code = LocHelper.GetCurrentLocaleCode() ?? "";
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(code))
		{
			return "zh";
		}
		code = code.ToLowerInvariant();
		int dash = code.IndexOf('-');
		if (dash > 0)
		{
			code = code.Substring(0, dash);
		}
		return code;
	}

	private static void Ensure()
	{
		string folder = FolderPath();
		if (_loaded)
		{
			if (Time.realtimeSinceStartup < _nextCheck)
			{
				return;
			}
			_nextCheck = Time.realtimeSinceStartup + 1f;
			if (Stamp(folder) == _stamp)
			{
				return;
			}
		}
		_loaded = true;
		_stamp = Stamp(folder);
		_nextCheck = Time.realtimeSinceStartup + 1f;
		Entries.Clear();
		try
		{
			if (!System.IO.Directory.Exists(folder))
			{
				Log.Warn("找不到本地化目录：" + folder);
				return;
			}
			foreach (string file in System.IO.Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly))
			{
				LoadFile(file);
			}
			Log.Msg("本地化已加载：" + Entries.Count + " 条（" + folder + "）");
		}
		catch (Exception ex)
		{
			Log.Error("读取本地化失败", ex);
		}
	}

	private static long Stamp(string folder)
	{
		try
		{
			if (!System.IO.Directory.Exists(folder))
			{
				return 0L;
			}
			long num = 0L;
			foreach (string file in System.IO.Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly))
			{
				num ^= File.GetLastWriteTimeUtc(file).Ticks;
				num += new FileInfo(file).Length;
			}
			return num;
		}
		catch
		{
			return 0L;
		}
	}

	private static void LoadFile(string path)
	{
		JObject root = JObject.Parse(File.ReadAllText(path));
		JArray entries = root["entries"] as JArray;
		if (entries == null)
		{
			Log.Warn("本地化文件缺少 entries：" + path);
			return;
		}
		foreach (JToken token in entries)
		{
			if (!(token is JObject obj))
			{
				continue;
			}
			string id = obj.Value<string>("id") ?? "";
			if (string.IsNullOrEmpty(id))
			{
				continue;
			}
			Entry entry = new Entry { Id = id };
			foreach (JProperty property in obj.Properties())
			{
				if (property.Name == "id")
				{
					continue;
				}
				if (property.Value is JArray array)
				{
					List<string> lines = new List<string>();
					foreach (JToken item in array)
					{
						lines.Add(item.Value<string>() ?? "");
					}
					entry.Values.Add(new KeyValuePair<string, string>(property.Name, string.Join("\n", lines)));
				}
				else
				{
					entry.Values.Add(new KeyValuePair<string, string>(property.Name, property.Value.Value<string>() ?? ""));
				}
			}
			if (entry.Values.Count == 0)
			{
				continue;
			}
			Entries[id] = entry;
		}
	}

	private static string FolderPath()
	{
		return System.IO.Path.Combine(Const.ModFolder, FolderName);
	}}

internal static class L10n
{
	internal static string T(string id)
	{
		return Localization.Get(id);
	}

	internal static string F(string id, params object[] args)
	{
		return Localization.Format(id, args);
	}
}
