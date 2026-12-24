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

		public string[] givenMiddleMale;

		public string[] givenLastMale;

		public string[] givenMiddleFemale;

		public string[] givenLastFemale;
	}

	private sealed class NameCandidate
	{
		internal string name;

		internal string cultureKey;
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

	private static readonly string[] EmptyMiddle = new string[1] { "" };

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
					female = ReadStrings(token["female"]),
					givenMiddleMale = ReadStringsKeepEmpty(token["givenMiddleMale"]),
					givenLastMale = ReadStringsOptional(token["givenLastMale"]),
					givenMiddleFemale = ReadStringsKeepEmpty(token["givenMiddleFemale"]),
					givenLastFemale = ReadStringsOptional(token["givenLastFemale"])
				};
				if (culture.surnames.Length == 0 && culture.male.Length == 0 && culture.female.Length == 0 && !HasSegmentedGiven(culture, false) && !HasSegmentedGiven(culture, true))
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
				InheritGiven(culture3, source, female: false);
				InheritGiven(culture3, source, female: true);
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
		return ReadStringsInternal(token, allowEmpty: false) ?? new string[0];
	}

	private static string[] ReadStringsOptional(JToken token)
	{
		return ReadStringsInternal(token, allowEmpty: false);
	}

	private static string[] ReadStringsKeepEmpty(JToken token)
	{
		return ReadStringsInternal(token, allowEmpty: true);
	}

	private static string[] ReadStringsInternal(JToken token, bool allowEmpty)
	{
		if (!(token is JArray array))
		{
			return null;
		}
		List<string> list = new List<string>();
		foreach (JToken item in array)
		{
			string text = item?.Value<string>();
			if (allowEmpty)
			{
				if (text != null)
				{
					list.Add(text);
				}
			}
			else if (!string.IsNullOrEmpty(text))
			{
				list.Add(text);
			}
		}
		return list.ToArray();
	}

	private static void InheritGiven(Culture destination, Culture source, bool female)
	{
		if (!female && destination.male.Length > 0)
		{
			return;
		}
		if (female && destination.female.Length > 0)
		{
			return;
		}
		if (HasSegmentedGiven(destination, female))
		{
			return;
		}
		string[] sourceLast = female ? source.givenLastFemale : source.givenLastMale;
		if (sourceLast != null && sourceLast.Length > 0)
		{
			if (female)
			{
				destination.givenMiddleFemale = source.givenMiddleFemale;
				destination.givenLastFemale = source.givenLastFemale;
			}
			else
			{
				destination.givenMiddleMale = source.givenMiddleMale;
				destination.givenLastMale = source.givenLastMale;
			}
			return;
		}
		if (female)
		{
			destination.female = source.female;
		}
		else
		{
			destination.male = source.male;
		}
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
		return RollCulture(PickCulture(faction), female);
	}

	private static string RollCulture(Culture culture, bool female)
	{
		if (culture == null)
		{
			return null;
		}
		string[] surnamePool = GetSurnamePool(culture, female);
		if (surnamePool == null || surnamePool.Length == 0)
		{
			return null;
		}
		string surname = surnamePool[RNG.GetRandomInt(0, surnamePool.Length - 1)];
		string given = HasSegmentedGiven(culture, female) ? PickSegmentedGiven(culture, female) : PickFullGiven(culture, female);
		if (string.IsNullOrEmpty(surname) || string.IsNullOrEmpty(given))
		{
			return null;
		}
		if (!culture.western)
		{
			return surname + given;
		}
		return given + "·" + surname;
	}

	private static string[] GetSurnamePool(Culture culture, bool female)
	{
		string[] pool = culture.surnames;
		if (female && culture.femaleSurnames != null && culture.femaleSurnames.Length == culture.surnames.Length)
		{
			pool = culture.femaleSurnames;
		}
		return pool;
	}

	private static bool HasSegmentedGiven(Culture culture, bool female)
	{
		string[] last = female ? culture.givenLastFemale : culture.givenLastMale;
		return last != null && last.Length > 0;
	}

	private static string[] GetGivenMiddlePool(Culture culture, bool female)
	{
		string[] pool = female ? culture.givenMiddleFemale : culture.givenMiddleMale;
		return (pool != null && pool.Length > 0) ? pool : EmptyMiddle;
	}

	private static string[] GetGivenLastPool(Culture culture, bool female)
	{
		return female ? culture.givenLastFemale : culture.givenLastMale;
	}

	private static string PickSegmentedGiven(Culture culture, bool female)
	{
		string[] lastPool = GetGivenLastPool(culture, female);
		if (lastPool == null || lastPool.Length == 0)
		{
			return null;
		}
		string[] middlePool = GetGivenMiddlePool(culture, female);
		string middle = middlePool[RNG.GetRandomInt(0, middlePool.Length - 1)];
		string last = lastPool[RNG.GetRandomInt(0, lastPool.Length - 1)];
		return (middle ?? "") + last;
	}

	private static string[] GetFullGivenPool(Culture culture, bool female)
	{
		string[] pool = (female ? culture.female : culture.male);
		if (pool == null || pool.Length == 0)
		{
			pool = (female ? culture.male : culture.female);
		}
		return pool;
	}

	private static string PickFullGiven(Culture culture, bool female)
	{
		string[] pool = GetFullGivenPool(culture, female);
		if (pool == null || pool.Length == 0)
		{
			return null;
		}
		return pool[RNG.GetRandomInt(0, pool.Length - 1)];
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
		return PickName(female, faction, vanillaName, out string _);
	}

	internal static string PickName(bool female, string faction, string vanillaName, out string cultureKey)
	{
		cultureKey = "";
		bool modNamePool = Settings.ModNamePool;
		bool customUsable = CustomUsable(female);
		if (!modNamePool && !customUsable)
		{
			if (Settings.CustomNamePool)
			{
				return PickFreeMod(female, faction, out cultureKey);
			}
			if (!string.IsNullOrEmpty(vanillaName))
			{
				return vanillaName;
			}
			return PickFreeMod(female, faction, out cultureKey);
		}
		if (modNamePool && customUsable)
		{
			bool useCustom = RNG.GetRandomInt(0, 1) == 1;
			string text;
			if (useCustom)
			{
				text = PickFreeCustom(female);
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
				return PickFreeMod(female, faction, out cultureKey);
			}
			text = PickFreeMod(female, faction, out cultureKey);
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			cultureKey = "";
			return PickFreeCustom(female);
		}
		if (!customUsable)
		{
			return PickFreeMod(female, faction, out cultureKey);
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
			if (Settings.ModNamePool && FreeModCandidates(female).Count > 0)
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

	private static string PickFreeMod(bool female, string faction, out string cultureKey)
	{
		cultureKey = "";
		for (int i = 0; i < 12; i++)
		{
			Culture culture = PickCulture(faction);
			if (culture == null)
			{
				break;
			}
			string text = RollCulture(culture, female);
			if (IsFreeName(text))
			{
				cultureKey = culture.key;
				return text;
			}
		}
		List<NameCandidate> candidates = FreeModCandidates(female);
		if (candidates.Count == 0)
		{
			return null;
		}
		NameCandidate candidate = candidates[RNG.GetRandomInt(0, candidates.Count - 1)];
		cultureKey = candidate.cultureKey;
		return candidate.name;
	}

	private static List<NameCandidate> FreeModCandidates(bool female)
	{
		List<NameCandidate> list = new List<NameCandidate>();
		HashSet<string> seen = new HashSet<string>();
		bool filter = Settings.HasEnabledCulture();
		foreach (Culture culture in Cultures)
		{
			if (filter && !Settings.CultureEnabled(culture.key))
			{
				continue;
			}
			CollectCultureCandidates(culture, female, list, seen, requireFree: true);
		}
		return list;
	}

	private static List<NameCandidate> FreeCultureCandidates(Culture culture, bool female)
	{
		List<NameCandidate> list = new List<NameCandidate>();
		HashSet<string> seen = new HashSet<string>();
		CollectCultureCandidates(culture, female, list, seen, requireFree: true);
		return list;
	}

	private static void CollectCultureCandidates(Culture culture, bool female, List<NameCandidate> target, HashSet<string> seen, bool requireFree)
	{
		if (culture == null)
		{
			return;
		}
		string[] surnamePool = GetSurnamePool(culture, female);
		if (surnamePool == null || surnamePool.Length == 0)
		{
			return;
		}
		if (HasSegmentedGiven(culture, female))
		{
			string[] middlePool = GetGivenMiddlePool(culture, female);
			string[] lastPool = GetGivenLastPool(culture, female);
			if (lastPool == null || lastPool.Length == 0)
			{
				return;
			}
			foreach (string surname in surnamePool)
			{
				if (string.IsNullOrEmpty(surname))
				{
					continue;
				}
				foreach (string middle in middlePool)
				{
					foreach (string last in lastPool)
					{
						if (string.IsNullOrEmpty(last))
						{
							continue;
						}
						string given = (middle ?? "") + last;
						AddNameCandidate(culture, surname, given, target, seen, requireFree);
					}
				}
			}
			return;
		}
		string[] fullPool = GetFullGivenPool(culture, female);
		if (fullPool == null || fullPool.Length == 0)
		{
			return;
		}
		foreach (string surname2 in surnamePool)
		{
			if (string.IsNullOrEmpty(surname2))
			{
				continue;
			}
			foreach (string given2 in fullPool)
			{
				if (!string.IsNullOrEmpty(given2))
				{
					AddNameCandidate(culture, surname2, given2, target, seen, requireFree);
				}
			}
		}
	}

	private static void AddNameCandidate(Culture culture, string surname, string given, List<NameCandidate> target, HashSet<string> seen, bool requireFree)
	{
		if (string.IsNullOrEmpty(surname) || string.IsNullOrEmpty(given))
		{
			return;
		}
		string text = culture.western ? (given + "·" + surname) : (surname + given);
		if (!seen.Add(text))
		{
			return;
		}
		if (requireFree && !IsFreeName(text))
		{
			return;
		}
		target.Add(new NameCandidate
		{
			name = text,
			cultureKey = culture.key
		});
	}

	private static Culture FindCulture(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		foreach (Culture culture in Cultures)
		{
			if (culture.key == key)
			{
				return culture;
			}
		}
		return null;
	}

	internal static string PickNameForCulture(string cultureKey, bool female, string avoidName, out bool cultureKnown)
	{
		cultureKnown = false;
		Culture culture = FindCulture(cultureKey);
		if (culture == null)
		{
			return null;
		}
		cultureKnown = true;
		for (int i = 0; i < 12; i++)
		{
			string text = RollCulture(culture, female);
			if (!string.IsNullOrEmpty(text) && text != avoidName && IsFreeName(text))
			{
				return text;
			}
		}
		List<NameCandidate> candidates = FreeCultureCandidates(culture, female);
		candidates.RemoveAll((NameCandidate candidate) => candidate.name == avoidName);
		if (candidates.Count == 0)
		{
			return null;
		}
		return candidates[RNG.GetRandomInt(0, candidates.Count - 1)].name;
	}

	internal static string PickNameFromCurrentPools(bool female, string faction, string avoidName)
	{
		for (int i = 0; i < 12; i++)
		{
			string text = PickName(female, faction, "", out string _);
			if (!string.IsNullOrEmpty(text) && text != avoidName)
			{
				return text;
			}
		}
		return null;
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
