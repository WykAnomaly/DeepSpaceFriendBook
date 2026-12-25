using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;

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

	private static readonly Dictionary<string, Entry> RuntimeEntries = new Dictionary<string, Entry>(StringComparer.Ordinal);

	private static bool _loaded;

	private static long _stamp;

	// Unity 本地化在 ModLoader.Awake 阶段尚未就绪；此时访问 LocHelper 的
	// LocalizationSettings 会留下无效的 Addressables 句柄，导致后续模组和
	// 游戏本身的文本读取失败。就绪前只读启动语言，就绪后再改用当前语言。
	private static bool _liveLanguage;

	private static bool _startupLanguageRead;

	private static string _startupLanguage;

	internal static string Get(string id)
	{
		Ensure();
		if (string.IsNullOrEmpty(id))
		{
			return id;
		}
		if (!RuntimeEntries.TryGetValue(id, out var entry) && !Entries.TryGetValue(id, out entry))
		{
			return id;
		}
		if (entry.Values.Count == 0)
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
		return !string.IsNullOrEmpty(id) && (RuntimeEntries.ContainsKey(id) || Entries.ContainsKey(id));
	}

	/// <summary>子模组在运行时注册文本；不会被主模组读档时的本地化重载清掉。</summary>
	internal static void Register(string id, string zh, string en)
	{
		if (string.IsNullOrEmpty(id))
		{
			return;
		}
		Entry entry = new Entry { Id = id };
		entry.Values.Add(new KeyValuePair<string, string>("zh", zh ?? ""));
		entry.Values.Add(new KeyValuePair<string, string>("en", en ?? zh ?? ""));
		RuntimeEntries[id] = entry;
	}

	internal static string LanguageKey()
	{
		string code = "";
		if (_liveLanguage)
		{
			try
			{
				code = LocHelper.GetCurrentLocaleCode() ?? "";
			}
			catch
			{
			}
		}
		if (string.IsNullOrEmpty(code))
		{
			if (!_startupLanguageRead)
			{
				_startupLanguageRead = true;
				try
				{
					_startupLanguage = LocHelper.ResolveStartupLocale() ?? "";
				}
				catch
				{
					_startupLanguage = "";
				}
			}
			code = _startupLanguage ?? "";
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

	internal static void EnableLiveLanguage()
	{
		_liveLanguage = true;
	}

	private static void Ensure()
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		string folder = FolderPath();
		_stamp = Stamp(folder);
		LoadFolder(folder);
	}

	/// <summary>读档时检查一次磁盘上的本地化文件；运行期间不再定时扫描。</summary>
	internal static void ReloadAtLoad()
	{
		EnableLiveLanguage();
		string folder = FolderPath();
		long stamp = Stamp(folder);
		if (_loaded && stamp == _stamp)
		{
			return;
		}
		_loaded = true;
		_stamp = stamp;
		Entries.Clear();
		LoadFolder(folder);
	}

	private static void LoadFolder(string folder)
	{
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
