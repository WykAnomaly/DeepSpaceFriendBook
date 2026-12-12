using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

internal static class Names
{
	private sealed class Culture
	{
		public string key;

		public string label;

		public int weight;

		public bool western;

		public string givenFrom;

		public string[] surnames;

		public string[] femaleSurnames;

		public string[] male;

		public string[] female;
	}

	private sealed class CustomName
	{
		public string name;

		public bool female;
	}

	private static readonly Culture[] Cultures;

	private static List<CustomName> _custom;

	private static DateTime _customMtime;

	private static bool _customChecked;

	private static string _lastEncoding;

	private static bool _codePagesTried;

	private static readonly Dictionary<char, char> FontFallback;

	internal static readonly string[] Identities;

	private static string CustomPath
	{
		get
		{
			return Path.Combine(Const.ModFolder, "Names.csv");
		}
	}

	static Names()
	{
		_lastEncoding = "?";
		FontFallback = new Dictionary<char, char> { { '咲', '崎' } };
		Identities = new string[5] { "FACTION_LOWER_LEVEL", "FACTION_UPPER_LEVEL", "FACTION_BLACK_MARKET", "FACTION_REVOLUTION", "FACTION_SECURITY" };
		Cultures = LoadCultures();
	}

	internal static List<KeyValuePair<string, string>> CultureOptions()
	{
		List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
		foreach (Culture culture in Cultures)
		{
			list.Add(new KeyValuePair<string, string>(culture.key, culture.label));
		}
		return list;
	}

	private static string NamePoolPath
	{
		get
		{
			return Path.Combine(Const.ModFolder, "NamePools.json");
		}
	}

	private static Culture[] LoadCultures()
	{
		try
		{
			string path = NamePoolPath;
			if (!File.Exists(path))
			{
				Log.Error("找不到姓名池文件：" + path);
				return new Culture[0];
			}
			JObject root = JObject.Parse(File.ReadAllText(path));
			JArray array = root["cultures"] as JArray;
			if (array == null)
			{
				Log.Error("姓名池文件缺少 cultures 数组：" + path);
				return new Culture[0];
			}
			List<Culture> list = new List<Culture>();
			HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
			foreach (JToken token in array)
			{
				string key = token.Value<string>("key") ?? "";
				if (string.IsNullOrEmpty(key) || !keys.Add(key))
				{
					Log.Warn("姓名池跳过无效/重复 key：" + key);
					continue;
				}
				Culture culture = new Culture
				{
					key = key,
					label = token.Value<string>("labelZh") ?? token.Value<string>("labelEn") ?? key,
					weight = Math.Max(0, token.Value<int?>("weight") ?? 0),
					western = token.Value<bool?>("western") ?? false,
					givenFrom = token.Value<string>("givenFrom") ?? "",
					surnames = ReadStrings(token["surnames"]),
					femaleSurnames = ReadStrings(token["femaleSurnames"]),
					male = ReadStrings(token["male"]),
					female = ReadStrings(token["female"])
				};
				if (culture.surnames.Length == 0 && culture.male.Length == 0 && culture.female.Length == 0)
				{
					Log.Warn("姓名池跳过空文化：" + key);
					continue;
				}
				list.Add(culture);
			}
			Dictionary<string, Culture> byKey = new Dictionary<string, Culture>(StringComparer.Ordinal);
			foreach (Culture culture2 in list)
			{
				byKey[culture2.key] = culture2;
			}
			foreach (Culture culture3 in list)
			{
				if (string.IsNullOrEmpty(culture3.givenFrom) || !byKey.TryGetValue(culture3.givenFrom, out var source))
				{
					continue;
				}
				if (culture3.male.Length == 0)
				{
					culture3.male = source.male;
				}
				if (culture3.female.Length == 0)
				{
					culture3.female = source.female;
				}
			}
			Log.Msg("姓名池已加载：" + list.Count + " 个文化（" + path + "）");
			return list.ToArray();
		}
		catch (Exception ex)
		{
			Log.Error("读取姓名池失败：" + ex.Message);
			return new Culture[0];
		}
	}

	private static string[] ReadStrings(JToken token)
	{
		if (!(token is JArray array))
		{
			return new string[0];
		}
		List<string> list = new List<string>();
		foreach (JToken item in array)
		{
			string text = item?.Value<string>();
			if (!string.IsNullOrEmpty(text))
			{
				list.Add(text);
			}
		}
		return list.ToArray();
	}

	private static Culture PickCulture(string faction)
	{
		if (Cultures.Length == 0)
		{
			return null;
		}
		bool filter = Settings.HasEnabledCulture();
		int num = 0;
		for (int i = 0; i < Cultures.Length; i++)
		{
			if (!filter || Settings.CultureEnabled(Cultures[i].key))
			{
				num += Cultures[i].weight;
			}
		}
		if (num <= 0)
		{
			return FirstEnabledCulture();
		}
		int num2 = RNG.GetRandomInt(0, num - 1);
		for (int j = 0; j < Cultures.Length; j++)
		{
			if (filter && !Settings.CultureEnabled(Cultures[j].key))
			{
				continue;
			}
			num2 -= Cultures[j].weight;
			if (num2 < 0)
			{
				return Cultures[j];
			}
		}
		return FirstEnabledCulture();
	}

	private static Culture FirstEnabledCulture()
	{
		if (Cultures.Length == 0)
		{
			return null;
		}
		for (int i = 0; i < Cultures.Length; i++)
		{
			if (Settings.CultureEnabled(Cultures[i].key))
			{
				return Cultures[i];
			}
		}
		return Cultures[0];
	}

	private static string Roll(bool female, string faction)
	{
		Culture culture = PickCulture(faction);
		if (culture == null)
		{
			return null;
		}
		string[] array = culture.surnames;
		if (female && culture.femaleSurnames != null && culture.femaleSurnames.Length == culture.surnames.Length)
		{
			array = culture.femaleSurnames;
		}
		string text = array[RNG.GetRandomInt(0, array.Length - 1)];
		string[] array2 = (female ? culture.female : culture.male);
		if (array2 == null || array2.Length == 0)
		{
			array2 = (female ? culture.male : culture.female);
		}
		string text2 = array2[RNG.GetRandomInt(0, array2.Length - 1)];
		if (!culture.western)
		{
			return text + text2;
		}
		return text2 + "·" + text;
	}

	internal static bool CustomUsable(bool female)
	{
		try
		{
			if (!Settings.CustomNamePool)
			{
				return false;
			}
			EnsureCustom();
			bool flag = _custom != null && _custom.Exists((CustomName e) => e.female == female);
			if (!flag)
			{
				Log.Once("custom_none_" + female, "自定义姓名库没有" + (female ? "女" : "男") + "性名字（表内共 " + ((_custom != null) ? _custom.Count : 0) + " 条）→ 该性别回落到 MOD 池 / 原版随机名");
			}
			return flag;
		}
		catch
		{
			return false;
		}
	}

	internal static void EnsureTemplate()
	{
		try
		{
			string customPath = CustomPath;
			if (!File.Exists(customPath))
			{
				WriteCustomTemplate(customPath);
				_customChecked = false;
			}
			Log.Msg("自定义姓名库路径：" + customPath + "（在设置里打开「启用自定义姓名库」后，表里的名字即参与取名）");
		}
		catch (Exception ex)
		{
			Log.Warn("姓名库模板检查失败：" + ex.Message);
		}
	}

	private static void EnsureCustom()
	{
		string customPath = CustomPath;
		if (!File.Exists(customPath))
		{
			WriteCustomTemplate(customPath);
			_customChecked = false;
		}
		DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(customPath);
		if (_customChecked && lastWriteTimeUtc == _customMtime)
		{
			return;
		}
		_customChecked = true;
		_customMtime = lastWriteTimeUtc;
		_custom = ParseCustom(customPath);
		Log.Msg("自定义姓名库：" + customPath + " → " + _custom.Count + " 个有效名字（" + _custom.FindAll((CustomName e) => e.female).Count + " 女 / " + _custom.FindAll((CustomName e) => !e.female).Count + " 男，编码 " + _lastEncoding + "）");
		if (_custom.Count != 0)
		{
			return;
		}
		string text = "";
		try
		{
			string[] array = File.ReadAllLines(customPath);
			for (int i = 0; i < array.Length; i++)
			{
				string text2 = array[i].Trim();
				if (text2.Length != 0 && !text2.StartsWith("#") && !text2.StartsWith("//"))
				{
					text = ((text2.Length > 40) ? text2.Substring(0, 40) : text2);
					break;
				}
			}
		}
		catch
		{
		}
		Log.Warn("自定义姓名库解析出 0 条名字：" + customPath + "（编码判定 " + _lastEncoding + "，首个数据行「" + text + "」）。该性别取不到名字时会回落到原版随机名——把文件另存为 UTF-8 或 Excel 的 CSV(逗号分隔) 即可");
	}

	private static List<CustomName> ParseCustom(string path)
	{
		List<CustomName> list = new List<CustomName>();
		HashSet<string> hashSet = new HashSet<string>();
		string[] array = ReadTextAuto(path).Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			if (TryParseLine(array[i], out var name, out var female) && hashSet.Add(name))
			{
				list.Add(new CustomName
				{
					name = name,
					female = female
				});
			}
		}
		return list;
	}

	private static bool TryParseLine(string raw, out string name, out bool female)
	{
		name = null;
		female = false;
		string text = (raw ?? "").Trim().TrimEnd('\r');
		if (text.Length == 0 || text.StartsWith("#") || text.StartsWith("//"))
		{
			return false;
		}
		text = text.Replace('，', ',').Replace('\t', ',');
		string[] array = text.Split(',');
		if (array.Length < 2)
		{
			return false;
		}
		string text2 = array[0].Trim();
		string text3 = array[1].Trim();
		bool? flag = GenderToken(text2);
		bool? flag2 = GenderToken(text3);
		if (flag.HasValue && text3.Length > 0)
		{
			female = flag.Value;
			name = text3;
			return true;
		}
		if (flag2.HasValue && text2.Length > 0)
		{
			female = flag2.Value;
			name = text2;
			return true;
		}
		return false;
	}

	private static bool? GenderToken(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return null;
		}
		s = s.ToLowerInvariant();
		switch (s)
		{
		case "女":
		case "f":
		case "female":
		case "♀":
		case "2":
			return true;
		case "男":
		case "m":
		case "male":
		case "♂":
		case "1":
			return false;
		default:
			return null;
		}
	}

	private static string ReadTextAuto(string path)
	{
		byte[] array = File.ReadAllBytes(path);
		if (array.Length >= 3 && array[0] == 239 && array[1] == 187 && array[2] == 191)
		{
			_lastEncoding = "UTF-8(BOM)";
			return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(array, 3, array.Length - 3);
		}
		if (array.Length >= 2 && array[0] == byte.MaxValue && array[1] == 254)
		{
			_lastEncoding = "UTF-16LE";
			return Encoding.Unicode.GetString(array, 2, array.Length - 2);
		}
		if (array.Length >= 2 && array[0] == 254 && array[1] == byte.MaxValue)
		{
			_lastEncoding = "UTF-16BE";
			return Encoding.BigEndianUnicode.GetString(array, 2, array.Length - 2);
		}
		string text = null;
		int num = -1;
		foreach (KeyValuePair<string, Encoding> item in EncodingCandidates())
		{
			string @string;
			try
			{
				@string = item.Value.GetString(array);
			}
			catch
			{
				continue;
			}
			int num2 = CountNameLines(@string);
			if (num2 > num)
			{
				num = num2;
				text = @string;
				_lastEncoding = item.Key;
			}
			if (num2 > 0 && item.Key.StartsWith("UTF-8", StringComparison.Ordinal))
			{
				break;
			}
		}
		if (text != null)
		{
			return text;
		}
		_lastEncoding = "UTF-8(兜底)";
		return Encoding.UTF8.GetString(array);
	}

	private static IEnumerable<KeyValuePair<string, Encoding>> EncodingCandidates()
	{
		yield return new KeyValuePair<string, Encoding>("UTF-8", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true));
		yield return new KeyValuePair<string, Encoding>("UTF-8(宽松)", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false));
		Encoding encoding = null;
		try
		{
			encoding = Encoding.GetEncoding(936);
		}
		catch
		{
		}
		if (encoding != null)
		{
			yield return new KeyValuePair<string, Encoding>("GBK", encoding);
		}
		Encoding encoding2 = null;
		try
		{
			encoding2 = Encoding.GetEncoding(54936);
		}
		catch
		{
		}
		if (encoding2 != null)
		{
			yield return new KeyValuePair<string, Encoding>("GB18030", encoding2);
		}
		Encoding encoding3 = null;
		try
		{
			encoding3 = Encoding.GetEncoding(950);
		}
		catch
		{
		}
		if (encoding3 != null)
		{
			yield return new KeyValuePair<string, Encoding>("Big5", encoding3);
		}
		yield return new KeyValuePair<string, Encoding>("系统默认", Encoding.Default);
	}

	private static int CountNameLines(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0;
		}
		int num = 0;
		string[] array = text.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			if (TryParseLine(array[i], out var _, out var _))
			{
				num++;
			}
		}
		return num;
	}


	private static void WriteCustomTemplate(string path)
	{
		try
		{
			string directoryName = Path.GetDirectoryName(path);
			if (!string.IsNullOrEmpty(directoryName) && !System.IO.Directory.Exists(directoryName))
			{
				System.IO.Directory.CreateDirectory(directoryName);
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("# 深空友人帐 自定义姓名库");
			stringBuilder.AppendLine("# 每行格式：性别,姓名（性别填 女 或 男；列序写反也能识别）");
			stringBuilder.AppendLine("# 编码建议 UTF-8；Excel 另存的 GBK 也能读。改完立即生效，无需重启游戏。");
			stringBuilder.AppendLine("# 删除行或整份文件即可随时回到 MOD 自带姓名池。");
			stringBuilder.AppendLine("性别,姓名");
			stringBuilder.AppendLine("女,林晚");
			stringBuilder.AppendLine("女,赵拾音");
			stringBuilder.AppendLine("女,苏茉");
			stringBuilder.AppendLine("男,陈默");
			stringBuilder.AppendLine("男,老周");
			stringBuilder.AppendLine("男,韩铮");
			File.WriteAllText(path, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
			Log.Msg("自定义姓名库模板已生成：" + path);
		}
		catch (Exception ex)
		{
			Log.Warn("生成姓名库模板失败：" + ex.Message);
		}
	}

	internal static void RepairFontGaps()
	{
		try
		{
			int num = 0;
			foreach (Profile item in Registry.All)
			{
				if (item == null || string.IsNullOrEmpty(item.displayName))
				{
					continue;
				}
				bool flag = false;
				StringBuilder stringBuilder = new StringBuilder(item.displayName.Length);
				char[] array = item.displayName.ToCharArray();
				foreach (char c in array)
				{
					if (FontFallback.TryGetValue(c, out var value))
					{
						stringBuilder.Append(value);
						flag = true;
					}
					else
					{
						stringBuilder.Append(c);
					}
				}
				if (flag)
				{
					string displayName = item.displayName;
					item.displayName = stringBuilder.ToString();
					num++;
					Log.Msg("名字缺字修复：" + displayName + " → " + item.displayName + "（「" + displayName + "」里的字不在游戏字库里，显示为空白）");
				}
			}
			if (num > 0)
			{
				Registry.SaveMain();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("名字缺字修复失败：" + ex.Message);
		}
	}

	internal static string PickName(bool female, string faction, string vanillaName)
	{
		bool modNamePool = Settings.ModNamePool;
		bool flag = CustomUsable(female);
		if (!modNamePool && !flag)
		{
			if (Settings.CustomNamePool)
			{
				return PickFreeMod(female, faction);
			}
			if (!string.IsNullOrEmpty(vanillaName))
			{
				return vanillaName;
			}
			return PickFreeMod(female, faction);
		}
		if (modNamePool && flag)
		{
			bool flag2 = RNG.GetRandomInt(0, 1) == 1;
			string text = (flag2 ? PickFreeCustom(female) : PickFreeMod(female, faction));
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			if (!flag2)
			{
				return PickFreeCustom(female);
			}
			return PickFreeMod(female, faction);
		}
		if (!flag)
		{
			return PickFreeMod(female, faction);
		}
		return PickFreeCustom(female);
	}

	internal static bool HasFreeName(bool female, string faction)
	{
		try
		{
			if (Settings.AllowDuplicateNames)
			{
				return true;
			}
			if (!Settings.CustomNamePool && !Settings.ModNamePool)
			{
				return true;
			}
			if (Settings.CustomNamePool && CustomUsable(female) && FreeCustomNames(female).Count > 0)
			{
				return true;
			}
			if (Settings.ModNamePool && FreeModNames(female, faction).Count > 0)
			{
				return true;
			}
			return false;
		}
		catch
		{
			return true;
		}
	}

	private static bool IsFreeName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		if (Settings.AllowDuplicateNames)
		{
			return true;
		}
		if (!Registry.NameTaken(name))
		{
			return true;
		}
		return false;
	}

	private static List<string> FreeCustomNames(bool female)
	{
		List<string> list = new List<string>();
		try
		{
			if (_custom == null)
			{
				return list;
			}
			foreach (CustomName item in _custom)
			{
				if (item.female == female && IsFreeName(item.name))
				{
					list.Add(item.name);
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static string PickFreeCustom(bool female)
	{
		List<string> list = FreeCustomNames(female);
		if (list.Count == 0)
		{
			return null;
		}
		return list[RNG.GetRandomInt(0, list.Count - 1)];
	}

	private static string PickFreeMod(bool female, string faction)
	{
		for (int i = 0; i < 12; i++)
		{
			string text = Roll(female, faction);
			if (IsFreeName(text))
			{
				return text;
			}
		}
		List<string> list = FreeModNames(female, faction);
		if (list.Count == 0)
		{
			return null;
		}
		return list[RNG.GetRandomInt(0, list.Count - 1)];
	}

	private static List<string> FreeModNames(bool female, string faction)
	{
		List<string> list = new List<string>();
		try
		{
			HashSet<string> hashSet = new HashSet<string>();
			Culture[] cultures = Cultures;
			bool filter = Settings.HasEnabledCulture();
			foreach (Culture culture in cultures)
			{
				if (filter && !Settings.CultureEnabled(culture.key))
				{
					continue;
				}
				string[] array = culture.surnames;
				if (female && culture.femaleSurnames != null && culture.femaleSurnames.Length == culture.surnames.Length)
				{
					array = culture.femaleSurnames;
				}
				string[] array2 = (female ? culture.female : culture.male);
				if (array2 == null || array2.Length == 0)
				{
					array2 = (female ? culture.male : culture.female);
				}
				if (array == null || array.Length == 0 || array2 == null || array2.Length == 0)
				{
					continue;
				}
				string[] array3 = array;
				foreach (string text in array3)
				{
					string[] array4 = array2;
					foreach (string text2 in array4)
					{
						if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(text2))
						{
							string text3 = (culture.western ? (text2 + "·" + text) : (text + text2));
							if (hashSet.Add(text3) && IsFreeName(text3))
							{
								list.Add(text3);
							}
						}
					}
				}
			}
		}
		catch
		{
		}
		return list;
	}

	internal static string FactionDisplayName(string faction)
	{
		return faction switch
		{
			"FACTION_LOWER_LEVEL" => L10n.T("ui.13b17dbb1b60"), 
			"FACTION_UPPER_LEVEL" => L10n.T("ui.366a55590348"), 
			"FACTION_BLACK_MARKET" => L10n.T("ui.8f74f8ba0cae"), 
			"FACTION_REVOLUTION" => L10n.T("ui.e13ad235538f"), 
			"FACTION_SECURITY" => L10n.T("ui.ab7906c428c4"), 
			_ => faction, 
		};
	}

	internal static string FactionAreaName(string faction)
	{
		return faction switch
		{
			"FACTION_LOWER_LEVEL" => L10n.T("ui.7afc07ecce39"), 
			"FACTION_UPPER_LEVEL" => L10n.T("ui.b38832c8147f"), 
			"FACTION_BLACK_MARKET" => L10n.T("ui.9675e54aa1cf"), 
			"FACTION_REVOLUTION" => L10n.T("ui.5f6886a90154"), 
			"FACTION_SECURITY" => L10n.T("ui.ab7906c428c4"), 
			_ => faction, 
		};
	}


}
