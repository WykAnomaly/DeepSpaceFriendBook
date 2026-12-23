using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal sealed class CommissionDef
{
	internal string Id;

	internal string NameKey;

	internal string DescKey;

	internal string[] Forms;

	internal JToken Principal;

	internal JToken Trustee;

	internal JObject Dialogue;

	internal string[] PrincipalJobs;

	internal string[] TargetJobs;

	internal JToken OutcomeAll;

	internal JToken OutcomeOne;

	internal bool HasStructuredOutcome;

	internal string Special;

	internal string Name => CommissionText.Local(NameKey);

	internal string Desc => CommissionText.Local(DescKey);

	internal bool HasForm(string form)
	{
		if (Forms == null)
		{
			return false;
		}
		for (int i = 0; i < Forms.Length; i++)
		{
			if (string.Equals(Forms[i], form, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}
}

internal static class CommissionText
{
	internal static string Local(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return "";
		}
		try
		{
			// key#0 / key#1 ... 是一组随机文本；PickLines 只返回其中一条。
			string[] variants = Localization.PickLines(key);
			if (variants != null && variants.Length > 0)
			{
				return variants[0];
			}
			return L10n.T(key);
		}
		catch
		{
			return key;
		}
	}

	internal static string Format(string text, Profile principal, Profile trustee)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = text.Replace("{principal_name}", principal?.displayName ?? "");
		text = text.Replace("{principal_pronoun_cap}", Pron.HeCap(principal));
		text = text.Replace("{principal_pronoun}", Pron.He(principal));
		text = text.Replace("{trustee_name}", trustee?.displayName ?? "");
		text = text.Replace("{trustee_pronoun_cap}", Pron.HeCap(trustee));
		text = text.Replace("{trustee_pronoun}", Pron.He(trustee));
		return text;
	}

	internal static string Stage(CommissionDef def, string stage, Profile principal, Profile trustee)
	{
		string key = "commission." + def.Id + "." + stage;
		string text = Local(key);
		return Format(text, principal, trustee);
	}

	internal static string TargetRequirements(JToken conditions)
	{
		List<string> lines = new List<string>();
		AppendConditions(conditions, lines, "");
		return string.Join("\n", lines);
	}

	internal static string TargetFavorRequirement(JToken conditions)
	{
		List<string> values = new List<string>();
		AppendFavorConditions(conditions, values);
		if (values.Count == 0)
		{
			return "";
		}
		return L10n.F("ui.commission.favor_requirement", string.Join("，", values));
	}

	private static void AppendFavorConditions(JToken token, List<string> values)
	{
		if (token is JArray array)
		{
			foreach (JToken child in array)
			{
				AppendFavorConditions(child, values);
			}
			return;
		}
		if (!(token is JObject obj))
		{
			return;
		}
		foreach (JProperty property in obj.Properties())
		{
			string name = property.Name;
			if (string.Equals(name, "favor", StringComparison.OrdinalIgnoreCase) && property.Value is JObject favorObj)
			{
				foreach (JProperty op in favorObj.Properties())
				{
					values.Add(FavorOperator(op.Name) + " " + ConditionValueText(op.Value));
				}
			}
			else if (string.Equals(name, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "any", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "none", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "not", StringComparison.OrdinalIgnoreCase))
			{
				AppendFavorConditions(property.Value, values);
			}
		}
	}

	private static void AppendConditions(JToken token, List<string> lines, string indent)
	{
		if (token == null || token.Type == JTokenType.Null)
		{
			return;
		}
		if (token is JArray array)
		{
			foreach (JToken child in array)
			{
				AppendConditions(child, lines, indent);
			}
			return;
		}
		if (!(token is JObject obj))
		{
			return;
		}
		foreach (JProperty property in obj.Properties())
		{
			string name = property.Name;
			if (string.Equals(name, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "any", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "none", StringComparison.OrdinalIgnoreCase))
			{
				lines.Add(indent + L10n.T("ui.commission.cond." + name.ToLowerInvariant()));
				AppendConditions(property.Value, lines, indent + "  ");
			}
			else if (string.Equals(name, "not", StringComparison.OrdinalIgnoreCase))
			{
				lines.Add(indent + L10n.T("ui.commission.cond.not"));
				AppendConditions(property.Value, lines, indent + "  ");
			}
			else if (string.Equals(name, "favor", StringComparison.OrdinalIgnoreCase) && property.Value is JObject favorObj)
			{
				foreach (JProperty op in favorObj.Properties())
				{
					lines.Add(indent + L10n.F("ui.commission.cond.favor", FavorOperator(op.Name), ConditionValueText(op.Value)));
				}
			}
			else if (string.Equals(name, "faction", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "job", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "sideJob", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "experience", StringComparison.OrdinalIgnoreCase))
			{
				string values = DescribeConditionValues(name, property.Value);
				lines.Add(indent + L10n.F("ui.commission.cond." + name, values));
			}
		}
	}

	private static string DescribeConditionValues(string field, JToken value)
	{
		List<string> values = new List<string>();
		if (value is JArray array)
		{
			foreach (JToken child in array)
			{
				values.Add(DescribeConditionValue(field, child?.Value<string>() ?? ""));
			}
		}
		else
		{
			values.Add(DescribeConditionValue(field, value?.Value<string>() ?? ""));
		}
		return string.Join(" / ", values);
	}

	private static string DescribeConditionValue(string field, string id)
	{
		try
		{
			if (string.Equals(field, "faction", StringComparison.OrdinalIgnoreCase))
			{
				return Names.FactionDisplayName(id);
			}
			if (string.Equals(field, "job", StringComparison.OrdinalIgnoreCase))
			{
				return Jobs.Name(id);
			}
			if (string.Equals(field, "sideJob", StringComparison.OrdinalIgnoreCase) || string.Equals(field, "experience", StringComparison.OrdinalIgnoreCase))
			{
				string name = Traits.NameOf(id);
				return string.IsNullOrEmpty(name) ? id : name;
			}
		}
		catch
		{
		}
		return id;
	}

	private static string FavorOperator(string op)
	{
		switch (op)
		{
		case ">=":
			return "≥";
		case "<=":
			return "≤";
		case "==":
			return "=";
		case "!=":
			return "≠";
		default:
			return op;
		}
	}

	private static string ConditionValueText(JToken value)
	{
		if (value == null || value.Type == JTokenType.Null)
		{
			return "";
		}
		if (value.Type == JTokenType.Integer || value.Type == JTokenType.Float)
		{
			try
			{
				return value.Value<float>().ToString(CultureInfo.InvariantCulture);
			}
			catch
			{
			}
		}
		return value.ToString();
	}
}

/// <summary>
/// 人脉委托：数据、条件判定、存档状态、发起/转交与职业结算。
/// 具体对话先留占位，后续由本地化文件填写。
/// </summary>
internal static class CommissionSystem
{
	private const string StateKey = "commission_v1";
	private const int CooldownDays = 5;

	private static readonly Dictionary<string, CommissionDef> Defs = new Dictionary<string, CommissionDef>(StringComparer.Ordinal);
	private static readonly HashSet<string> CompletedIds = new HashSet<string>(StringComparer.Ordinal);
	private static bool _defsLoaded;
	private static bool _stateLoaded;

	private static string _activeId = "";
	private static string _principalId = "";
	private static string _trusteeId = "";
	private static string _form = "";
	private static string _stage = "";
	private static bool _slipGiven;
	private static int _startDay = -1;
	private static int _lastStartDay = -1;
	private static readonly HashSet<StoreClient> CounterHandledClients = new HashSet<StoreClient>();

	internal static bool HasActive => !string.IsNullOrEmpty(_activeId);

	internal static bool HasSlip => _slipGiven;

	internal static CommissionDef ActiveDef
	{
		get
		{
			if (!_defsLoaded)
			{
				LoadDefs();
			}
			if (Defs.TryGetValue(_activeId ?? "", out CommissionDef def))
			{
				return def;
			}
			return null;
		}
	}

	internal static Profile ActivePrincipal => Registry.Get(_principalId);

	internal static Profile ActiveTrustee => Registry.Get(_trusteeId);

	internal static string ActiveForm => _form;

	internal static string ActiveStage => _stage;

	internal static int LastStartDay => _lastStartDay;

	internal static IEnumerable<CommissionDef> AllDefs
	{
		get
		{
			if (!_defsLoaded)
			{
				LoadDefs();
			}
			return Defs.Values;
		}
	}

	internal static void Install()
	{
		LoadDefs();
		AfterhourLocation.Register(new CommissionRoomLocation());
	}

	internal static void LoadDefs()
	{
		if (_defsLoaded)
		{
			return;
		}
		_defsLoaded = true;
		try
		{
			string path = Path.Combine(Const.ModFolder, "Data", "Commissions.json");
			if (!File.Exists(path))
			{
				Log.Warn("找不到委托数据：" + path);
				return;
			}
			JObject root = JObject.Parse(File.ReadAllText(path));
			JArray commissions = root["commissions"] as JArray;
			if (commissions == null)
			{
				Log.Warn("委托数据缺少 commissions：" + path);
				return;
			}
			foreach (JToken token in commissions)
			{
				if (!(token is JObject obj))
				{
					continue;
				}
				string id = obj.Value<string>("id");
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}
				CommissionDef def = new CommissionDef
				{
					Id = id,
					NameKey = obj.Value<string>("nameKey"),
					DescKey = obj.Value<string>("descKey"),
					Principal = obj["principal"],
					Trustee = obj["trustee"],
					Dialogue = obj["dialogue"] as JObject,
					Special = obj.Value<string>("special") ?? ""
				};
				List<string> forms = new List<string>();
				if (obj["forms"] is JArray formArray)
				{
					foreach (JToken form in formArray)
					{
						string s = form.Value<string>();
						if (!string.IsNullOrEmpty(s))
						{
							forms.Add(s);
						}
					}
				}
				def.Forms = forms.ToArray();
				JObject outcome = obj["outcome"] as JObject;
				def.PrincipalJobs = ReadStrings(outcome?["principalJobs"] as JArray);
				def.TargetJobs = ReadStrings(outcome?["targetJobs"] as JArray);
				def.OutcomeAll = outcome?["all"] ?? outcome?["always"];
				def.OutcomeOne = outcome?["one"] ?? outcome?["random"] ?? outcome?["any"];
				def.HasStructuredOutcome = def.OutcomeAll != null || def.OutcomeOne != null;
				Defs[id] = def;
			}
			Log.Msg("委托数据已加载：" + Defs.Count + " 条（" + path + "）");
		}
		catch (Exception ex)
		{
			Log.Error("读取委托数据失败", ex);
		}
	}

	private static string[] ReadStrings(JArray array)
	{
		List<string> list = new List<string>();
		if (array != null)
		{
			foreach (JToken token in array)
			{
				string s = token.Value<string>();
				if (!string.IsNullOrEmpty(s) && !list.Contains(s))
				{
					list.Add(s);
				}
			}
		}
		return list.ToArray();
	}

	internal static bool Matches(JToken token, Profile p)
	{
		if (token == null || token.Type == JTokenType.Null)
		{
			return true;
		}
		if (!(token is JObject obj))
		{
			return false;
		}
		foreach (JProperty property in obj.Properties())
		{
			string name = property.Name;
			if (string.Equals(name, "all", StringComparison.OrdinalIgnoreCase))
			{
				if (property.Value is JArray allArray)
				{
					foreach (JToken child in allArray)
					{
						if (!Matches(child, p))
						{
							return false;
						}
					}
				}
			}
			else if (string.Equals(name, "any", StringComparison.OrdinalIgnoreCase))
			{
				bool matched = false;
				if (property.Value is JArray anyArray)
				{
					foreach (JToken child in anyArray)
					{
						if (Matches(child, p))
						{
							matched = true;
							break;
						}
					}
				}
				if (!matched)
				{
					return false;
				}
			}
			else if (string.Equals(name, "none", StringComparison.OrdinalIgnoreCase))
			{
				if (property.Value is JArray noneArray)
				{
					foreach (JToken child in noneArray)
					{
						if (Matches(child, p))
						{
							return false;
						}
					}
				}
			}
			else if (string.Equals(name, "not", StringComparison.OrdinalIgnoreCase))
			{
				if (Matches(property.Value, p))
				{
					return false;
				}
			}
			else if (string.Equals(name, "faction", StringComparison.OrdinalIgnoreCase))
			{
				if (!StringMatches(p?.faction, property.Value))
				{
					return false;
				}
			}
			else if (string.Equals(name, "job", StringComparison.OrdinalIgnoreCase))
			{
				if (!StringMatches(p?.jobId, property.Value))
				{
					return false;
				}
			}
			else if (string.Equals(name, "sideJob", StringComparison.OrdinalIgnoreCase))
			{
				if (!StringMatches(p?.sideJobId, property.Value))
				{
					return false;
				}
			}
			else if (string.Equals(name, "experience", StringComparison.OrdinalIgnoreCase))
			{
				if (!StringMatches(p?.experienceId, property.Value))
				{
					return false;
				}
			}
			else if (string.Equals(name, "favor", StringComparison.OrdinalIgnoreCase))
			{
				if (!FavorMatches(p?.favor ?? 0, property.Value))
				{
					return false;
				}
			}
			else
			{
				return false;
			}
		}
		return true;
	}

	private static bool StringMatches(string actual, JToken expected)
	{
		if (expected == null || expected.Type == JTokenType.Null)
		{
			return true;
		}
		if (expected is JArray array)
		{
			foreach (JToken child in array)
			{
				if (string.Equals(actual, child.Value<string>(), StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}
		return string.Equals(actual, expected.Value<string>(), StringComparison.Ordinal);
	}

	private static bool FavorMatches(float favor, JToken expected)
	{
		if (expected == null)
		{
			return true;
		}
		if (expected is JObject obj)
		{
			foreach (JProperty property in obj.Properties())
			{
				if (!TryReadFloat(property.Value, out float value))
				{
					continue;
				}
				switch (property.Name)
				{
				case ">=":
					if (favor < value) return false;
					break;
				case ">":
					if (favor <= value) return false;
					break;
				case "<=":
					if (favor > value) return false;
					break;
				case "<":
					if (favor >= value) return false;
					break;
				case "==":
					if (favor != value) return false;
					break;
				case "!=":
					if (favor == value) return false;
					break;
				default:
					return false;
				}
			}
			return true;
		}
		return TryReadFloat(expected, out float exact) && favor == exact;
	}

	private static bool TryReadFloat(JToken token, out float value)
	{
		value = 0f;
		if (token == null || token.Type == JTokenType.Null)
		{
			return false;
		}
		if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
		{
			try
			{
				value = token.Value<float>();
				return true;
			}
			catch
			{
				return false;
			}
		}
		return float.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
	}

	internal static void LoadState()
	{
		_stateLoaded = true;
		_activeId = "";
		_principalId = "";
		_trusteeId = "";
		_form = "";
		_stage = "";
		_slipGiven = false;
		_startDay = -1;
		_lastStartDay = -1;
		CompletedIds.Clear();
		try
		{
			string data = ModHelper.GetModData(Const.ModId, StateKey);
			if (string.IsNullOrEmpty(data))
			{
				return;
			}
			JObject obj = JObject.Parse(data);
			_activeId = obj.Value<string>("activeId") ?? "";
			_principalId = obj.Value<string>("principalId") ?? "";
			_trusteeId = obj.Value<string>("trusteeId") ?? "";
			_form = obj.Value<string>("form") ?? "";
			_stage = obj.Value<string>("stage") ?? "";
			_slipGiven = obj.Value<bool?>("slipGiven") ?? false;
			_startDay = obj.Value<int?>("startDay") ?? -1;
			_lastStartDay = obj.Value<int?>("lastStartDay") ?? -1;
			JArray completed = obj["completedIds"] as JArray;
			if (completed != null)
			{
				foreach (JToken token in completed)
				{
					string id = token?.Value<string>();
					if (!string.IsNullOrEmpty(id))
					{
						CompletedIds.Add(id);
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取委托状态失败：" + ex.Message);
		}
	}

	private static void SaveState()
	{
		try
		{
			JObject obj = new JObject
			{
				["activeId"] = _activeId ?? "",
				["principalId"] = _principalId ?? "",
				["trusteeId"] = _trusteeId ?? "",
				["form"] = _form ?? "",
				["stage"] = _stage ?? "",
				["slipGiven"] = _slipGiven,
				["startDay"] = _startDay,
				["lastStartDay"] = _lastStartDay,
				["completedIds"] = new JArray(CompletedIds)
			};
			ModHelper.SetModData(Const.ModId, StateKey, obj.ToString(Newtonsoft.Json.Formatting.None));
		}
		catch (Exception ex)
		{
			Log.Warn("保存委托状态失败：" + ex.Message);
		}
	}

	internal static void ResetSession()
	{
		_activeId = "";
		_principalId = "";
		_trusteeId = "";
		_form = "";
		_stage = "";
		_slipGiven = false;
		_startDay = -1;
		_lastStartDay = -1;
		CompletedIds.Clear();
		SaveState();
	}

	internal static void OnGameLoaded()
	{
		LoadDefs();
		LoadState();
		Validate();
		CommissionSlip.RefreshFields();
	}

	internal static void Validate()
	{
		try
		{
			if (string.IsNullOrEmpty(_activeId))
			{
				return;
			}
			LoadDefs();
			if (!Defs.ContainsKey(_activeId) || Registry.Get(_principalId) == null || (!string.IsNullOrEmpty(_trusteeId) && Registry.Get(_trusteeId) == null))
			{
				Abandon(silent: true);
				return;
			}
			if (_slipGiven && CommissionSlip.ItemReady && !CommissionSlip.HasItem())
			{
				Log.Msg("委托单丢失，放弃委托：" + _activeId);
				Abandon(silent: true);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("校验委托状态失败：" + ex.Message);
		}
	}

	internal static bool TryQueuePrincipal(StoreClientManager manager, int day)
	{
		try
		{
			LoadDefs();
			Validate();
			if (manager == null)
			{
				return false;
			}
			if (HasActive)
			{
				// 发起人还没交付委托单时，次日继续优先安排到店。
				if (!_slipGiven && _stage == "offered" && !string.IsNullOrEmpty(_principalId))
				{
					Profile pending = ActivePrincipal;
					if (pending != null && Arrival.QueueCommissionVisit(manager, pending))
					{
						return true;
					}
				}
				return false;
			}
			if (_lastStartDay >= 0 && day - _lastStartDay < CooldownDays)
			{
				return false;
			}
			// 先抽委托，再抽发起人：
			// 1. 优先“可发布 + 当前可完成 + 未完成过”的委托；
			// 2. 若为空，退化为“可发布”的委托（忽略可完成与完成历史）；
			// 3. 仍为空则不抽取。
			List<CommissionDef> fresh = new List<CommissionDef>();
			List<CommissionDef> publishable = new List<CommissionDef>();
			foreach (CommissionDef def in Defs.Values)
			{
				if (def == null)
				{
					continue;
				}
				if (EligiblePrincipals(def, requireTarget: false).Count == 0)
				{
					continue;
				}
				publishable.Add(def);
				if (CompletedIds.Contains(def.Id))
				{
					continue;
				}
				if (EligiblePrincipals(def, requireTarget: true).Count == 0)
				{
					continue;
				}
				fresh.Add(def);
			}
			List<CommissionDef> candidates = fresh.Count > 0 ? fresh : publishable;
			Log.Msg("委托抽取候选：优先 " + fresh.Count + " 条 / 仅可发布 " + publishable.Count + " 条 / 已完成历史 " + CompletedIds.Count + " 条");
			if (candidates.Count == 0)
			{
				Log.Msg("委托抽取：没有可发布的委托");
				return false;
			}
			while (candidates.Count > 0)
			{
				int index = candidates.Count == 1 ? 0 : RNG.GetRandomInt(0, candidates.Count - 1);
				CommissionDef chosen = candidates[index];
				candidates.RemoveAt(index);
				bool useFresh = fresh.Count > 0;
				List<Profile> principalPool = EligiblePrincipals(chosen, requireTarget: useFresh);
				while (principalPool.Count > 0)
				{
					int principalIndex = principalPool.Count == 1 ? 0 : RNG.GetRandomInt(0, principalPool.Count - 1);
					Profile principal = principalPool[principalIndex];
					principalPool.RemoveAt(principalIndex);
					_activeId = chosen.Id;
					_principalId = principal.id;
					_trusteeId = "";
					_form = "";
					_stage = "offered";
					_slipGiven = false;
					_startDay = day;
					_lastStartDay = day;
					if (!Arrival.QueueCommissionVisit(manager, principal))
					{
						_activeId = "";
						_principalId = "";
						_startDay = -1;
						_lastStartDay = -1;
						continue;
					}
					SaveState();
					Log.Msg("委托抽取：" + chosen.Id + "（" + (useFresh ? "新鲜可完成" : "仅可发布") + "）→ 发起人 " + principal.displayName);
					return true;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("安排委托发起人失败：" + ex.Message);
		}
		return false;
	}

	/// <summary>快速测试入口：忽略冷却和到店流程，直接抽取一条委托并发放委托单。</summary>
	internal static bool QuickStart(out string message)
	{
		message = "";
		try
		{
			LoadDefs();
			Validate();
			if (HasActive)
			{
				Abandon(silent: true);
			}
			List<CommissionDef> fresh = new List<CommissionDef>();
			List<CommissionDef> publishable = new List<CommissionDef>();
			foreach (CommissionDef def in Defs.Values)
			{
				if (def == null || EligiblePrincipals(def, requireTarget: false).Count == 0)
				{
					continue;
				}
				publishable.Add(def);
				if (CompletedIds.Contains(def.Id) || EligiblePrincipals(def, requireTarget: true).Count == 0)
				{
					continue;
				}
				fresh.Add(def);
			}
			bool useFresh = fresh.Count > 0;
			List<CommissionDef> candidates = useFresh ? new List<CommissionDef>(fresh) : new List<CommissionDef>(publishable);
			CommissionDef chosen = null;
			List<Profile> principalPool = null;
			while (candidates.Count > 0)
			{
				int index = candidates.Count == 1 ? 0 : RNG.GetRandomInt(0, candidates.Count - 1);
				CommissionDef candidate = candidates[index];
				candidates.RemoveAt(index);
				List<Profile> pool = EligiblePrincipals(candidate, requireTarget: useFresh);
				if (pool.Count > 0)
				{
					chosen = candidate;
					principalPool = pool;
					break;
				}
			}
			if (chosen == null || principalPool == null || principalPool.Count == 0)
			{
				message = "没有可测试的委托";
				return false;
			}
			Profile principal = principalPool[principalPool.Count == 1 ? 0 : RNG.GetRandomInt(0, principalPool.Count - 1)];
			int day = Registry.Day();
			_activeId = chosen.Id;
			_principalId = principal.id;
			_trusteeId = "";
			_form = "";
			_stage = "slip";
			_slipGiven = true;
			_startDay = day;
			_lastStartDay = day;
			SaveState();
			CommissionSlip.Give();
			CommissionSlip.RefreshFields();
			Notebook.RefreshBook();
			message = "快速委托：" + chosen.Id + " / 发起人 " + principal.displayName + "（" + (useFresh ? "优先池" : "可发布池") + "）";
			Log.Msg(message);
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("快速开始委托失败：" + ex.Message);
			return false;
		}
	}

	internal static Profile QuickTarget()
	{
		try
		{
			if (!HasActive || !_slipGiven)
			{
				return null;
			}
			CommissionDef def = ActiveDef;
			if (def == null)
			{
				return null;
			}
			List<Profile> pool = new List<Profile>();
			foreach (Profile p in Registry.All)
			{
				if (p == null || p.pendingRemoval || p.trades < 1 || p.id == _principalId)
				{
					continue;
				}
				if (Matches(def.Trustee, p))
				{
					pool.Add(p);
				}
			}
			if (pool.Count == 0)
			{
				return null;
			}
			return pool[pool.Count == 1 ? 0 : RNG.GetRandomInt(0, pool.Count - 1)];
		}
		catch (Exception ex)
		{
			Log.Warn("选择快速委托目标失败：" + ex.Message);
			return null;
		}
	}

	private static List<Profile> EligiblePrincipals(CommissionDef def, bool requireTarget)
	{
		List<Profile> list = new List<Profile>();
		if (def == null)
		{
			return list;
		}
		foreach (Profile p in Registry.All)
		{
			if (p == null || p.pendingRemoval || p.trades < 1)
			{
				continue;
			}
			if (!Matches(def.Principal, p))
			{
				continue;
			}
			if (requireTarget && !HasCompatibleTarget(def, p))
			{
				continue;
			}
			list.Add(p);
		}
		return list;
	}

	private static bool HasCompatibleTarget(CommissionDef def, Profile principal)
	{
		if (def == null || principal == null)
		{
			return false;
		}
		foreach (Profile p in Registry.All)
		{
			if (p == null || p.pendingRemoval || p.trades < 1 || p.id == principal.id)
			{
				continue;
			}
			if (Matches(def.Trustee, p))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>对话变体条件：可分别检查 principal / trustee 的职业、副业、经历等。</summary>
	internal static bool MatchesVariant(JToken when, Profile principal, Profile trustee)
	{
		if (when == null || when.Type == JTokenType.Null)
		{
			return true;
		}
		if (!(when is JObject obj))
		{
			return Matches(when, principal);
		}
		bool handled = false;
		if (obj["principal"] != null)
		{
			handled = true;
			if (!Matches(obj["principal"], principal))
			{
				return false;
			}
		}
		if (obj["trustee"] != null)
		{
			handled = true;
			if (!Matches(obj["trustee"], trustee))
			{
				return false;
			}
		}
		if (handled)
		{
			return true;
		}
		return Matches(obj, principal);
	}

	internal static Dialogue BuildInitiateDialogue(Profile principal)
	{
		CommissionDef def = ActiveDef;
		if (def == null || principal == null)
		{
			return new Dialogue().SetText(principal?.displayName ?? "?", "...");
		}
		Dialogue first = CommissionDialogue.BuildDialogue(def, "initiate", principal, null, out Dialogue last, null);
		first.startAction = (Action)Delegate.Combine(first.startAction, (Action)delegate
		{
			PlaceOfferSlip(principal);
		});
		Dlg.Choice(last, L10n.T("ui.commission.offer.accept"), null, GrantSlip);
		Dlg.Choice(last, L10n.T("ui.commission.offer.decline"), null, DeclineOffer);
		return first;
	}

	private static void PlaceOfferSlip(Profile principal)
	{
		try
		{
			if (!HasActive || _slipGiven || _stage != "offered" || principal == null || principal.id != _principalId)
			{
				return;
			}
			if (CommissionSlip.HasItem())
			{
				return;
			}
			if (!CommissionSlip.PlaceUnownedOnCounter())
			{
				Log.Warn("委托发起：无法把委托单摆上柜台");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("摆放委托单失败：" + ex.Message);
		}
	}

	private static void DeclineOffer()
	{
		try
		{
			if (!HasActive || _slipGiven)
			{
				return;
			}
			Abandon(silent: true);
			Notebook.RefreshBook();
			if (DialogUIManager.Instance != null)
			{
				DialogUIManager.Instance.CurrentClientLeave();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("拒绝委托失败：" + ex.Message);
		}
	}

	internal static void GrantSlip()
	{
		try
		{
			if (!HasActive || _slipGiven)
			{
				return;
			}
			if (!CommissionSlip.ClaimOffer())
			{
				Log.Warn("接取委托失败：未找到委托单，委托已放弃");
				Abandon(silent: true);
				Notebook.RefreshBook();
				if (DialogUIManager.Instance != null)
				{
					DialogUIManager.Instance.CurrentClientLeave();
				}
				return;
			}
			_slipGiven = true;
			_stage = "slip";
			SaveState();
			CommissionSlip.RefreshFields();
			Notebook.RefreshBook();
			Log.Msg("已接取委托单：" + _activeId);
			if (DialogUIManager.Instance != null)
			{
				DialogUIManager.Instance.CurrentClientLeave();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("接取委托单失败：" + ex.Message);
		}
	}

	internal static bool CanShowSlip(Profile target)
	{
		if (SalonSystem.CommissionLocked)
		{
			return false;
		}
		if (!HasActive || !_slipGiven || target == null || target.id == _principalId)
		{
			return false;
		}
		CommissionDef def = ActiveDef;
		return def != null && Matches(def.Trustee, target);
	}

	internal static bool IsTargetCandidate(Profile target)
	{
		return CanShowSlip(target);
	}

	/// <summary>串门拜访住宅/店铺时的在场者：地点主人加上本次同行的客人。</summary>
	private static List<Profile> VisitParticipants(Profile host)
	{
		List<Profile> present = new List<Profile>();
		if (host != null)
		{
			present.Add(host);
		}
		List<Profile> arrived = NightOuting.ArrivedAt("visit");
		if (arrived != null)
		{
			for (int i = 0; i < arrived.Count; i++)
			{
				Profile profile = arrived[i];
				if (profile != null && !Contains(present, profile.id))
				{
					present.Add(profile);
				}
			}
		}
		return present;
	}

	/// <summary>住宅桌面从在场者里找可接委托单的目标，不限主客方向；与会客室识别口径一致。</summary>
	internal static Profile HomeTableTarget(Profile host)
	{
		List<Profile> present = VisitParticipants(host);
		Profile target = ActiveTrustee;
		if (target == null || !Contains(present, target.id) || !CanShowSlip(target))
		{
			target = null;
			for (int i = 0; i < present.Count; i++)
			{
				if (CanShowSlip(present[i]))
				{
					target = present[i];
					break;
				}
			}
		}
		return target;
	}

	/// <summary>
	/// 把委托单检测挂到原版 StoreClient 的加物品回调上。
	/// 到店顾客与熟客店铺复用这套回调；住宅改用 HomeTable 的库存回调。
	/// </summary>
	internal static void AttachCounterHandler(StoreClient client, Profile target)
	{
		if (client == null || target == null || !CounterHandledClients.Add(client))
		{
			return;
		}
		client.onItemAddedToCounters = (Action<GameItem>)Delegate.Combine(client.onItemAddedToCounters, delegate(GameItem item)
		{
			OnCounterItemAdded(target, item);
		});
	}

	private static void OnCounterItemAdded(Profile target, GameItem item)
	{
		try
		{
			if (SalonSystem.CommissionLocked)
			{
				Notify(L10n.T("salon.lock.commission"));
				return;
			}
			if (item == null || item.identifier != Const.CommissionSlipItemId || target == null)
			{
				return;
			}
			if (!CanShowSlip(target))
			{
				return;
			}
			CommissionDef def = ActiveDef;
			if (def == null)
			{
				return;
			}
			bool inVisit = MapUIManager.Instance != null && MapUIManager.Instance.Current != null && MapUIManager.Instance.Current.Id == "visit";
			bool inHome = inVisit && VisitSystem.CurrentKind == VisitKind.Home;
			bool inRoom = MapUIManager.Instance != null && MapUIManager.Instance.Current != null && MapUIManager.Instance.Current.Id == "commission_room";
			List<Profile> arrived = inRoom ? NightOuting.ArrivedAt("commission_room") : null;
			List<Profile> visitPresent = inVisit ? VisitParticipants(VisitSystem.Target) : null;
			bool principalPresent = (arrived != null && Contains(arrived, _principalId))
				|| (visitPresent != null && Contains(visitPresent, _principalId));
			if (inRoom && (arrived == null || !Contains(arrived, target.id)))
			{
				return;
			}
			if (inVisit && (visitPresent == null || !Contains(visitPresent, target.id)))
			{
				return;
			}
			string form = "";
			if (principalPresent && def.HasForm("meet"))
			{
				form = "meet";
			}
			else if (def.HasForm("handover"))
			{
				form = "handover";
			}
			if (string.IsNullOrEmpty(form))
			{
				return;
			}
			DialogUIManager dialog = DialogUIManager.Instance;
			if (dialog == null || DialogueGate.IsCustomerTalking())
			{
				return;
			}
			_trusteeId = target.id;
			_form = form;
			_stage = form == "meet" ? "meet_pending" : "handover";
			SaveState();
			CommissionSlip.RefreshFields();
			Notebook.RefreshBook();
			if (inRoom)
			{
				// 会客室没有原版顾客上下文，面谈与转交都走本模组的独立气泡层。
				CommissionDialogue.Open(def, form, ActivePrincipal, target, delegate
				{
					Complete(form);
				}, contextCheck: () => MapUIManager.Instance != null && MapUIManager.Instance.Current != null && MapUIManager.Instance.Current.Id == "commission_room");
				return;
			}
			if (inHome)
			{
				// 住宅桌面也使用独立气泡层，不再借用原版后柜台或临时顾客。
				CommissionDialogue.Open(def, form, ActivePrincipal, target, delegate
				{
					Complete(form);
				}, contextCheck: () => VisitViews.IsOpen);
				return;
			}
			JObject variant = CommissionDialogue.SelectVariant(def, form, ActivePrincipal, target);
			string action = variant?.Value<string>("action") ?? "";
			if (!string.IsNullOrEmpty(action))
			{
				CommissionCutscenes.TryPlay(action, def, ActivePrincipal, target);
			}
			if (form == "meet")
			{
				List<CommissionDialoguePage> pages = CommissionDialogue.BuildVariantPages(variant, ActivePrincipal, target);
				if (pages.Count == 0)
				{
					pages = CommissionDialogue.BuildFallbackPages(def, form, ActivePrincipal, target);
				}
				if (CommissionDialoguePanel.Show(pages, delegate
				{
					Complete(form);
				}, contextCheck: () => VisitViews.IsOpen || VisitShop.Active || (MapUIManager.Instance != null && MapUIManager.Instance.Current != null && MapUIManager.Instance.Current.Id == "commission_room")))
				{
					return;
				}
			}
			Dialogue dialogue = CommissionDialogue.BuildDialogue(def, form, ActivePrincipal, target, delegate
			{
				Complete(form);
			});
			if (dialogue != null)
			{
				dialog.StartDialogue(dialogue);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("委托单柜台检测失败：" + ex.Message);
		}
	}

	/// <summary>会客室桌面物品：从到场者中识别委托目标，再走与柜台相同的出示委托单流程。</summary>
	internal static void HandleRoomSlipItem(GameItem item)
	{
		try
		{
			if (SalonSystem.CommissionLocked)
			{
				if (item != null && item.identifier == Const.CommissionSlipItemId)
				{
					Notify(L10n.T("salon.lock.commission"));
				}
				return;
			}
			if (item == null || item.identifier != Const.CommissionSlipItemId || !HasActive || !_slipGiven)
			{
				return;
			}
			if (MapUIManager.Instance == null || MapUIManager.Instance.Current == null || MapUIManager.Instance.Current.Id != "commission_room")
			{
				return;
			}
			List<Profile> arrived = NightOuting.ArrivedAt("commission_room");
			if (arrived == null || arrived.Count == 0)
			{
				return;
			}
			Profile target = ActiveTrustee;
			if (target == null || !Contains(arrived, target.id) || !CanShowSlip(target))
			{
				target = null;
				for (int i = 0; i < arrived.Count; i++)
				{
					if (CanShowSlip(arrived[i]))
					{
						target = arrived[i];
						break;
					}
				}
			}
			if (target != null)
			{
				OnCounterItemAdded(target, item);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("会客室出示委托单失败：" + ex.Message);
		}
	}

	/// <summary>住宅桌面物品：从当前住宅的在场者中识别委托目标，再走出示委托单流程。</summary>
	internal static void HandleHomeSlipItem(GameItem item)
	{
		try
		{
			if (SalonSystem.CommissionLocked)
			{
				if (item != null && item.identifier == Const.CommissionSlipItemId)
				{
					Notify(L10n.T("salon.lock.commission"));
				}
				return;
			}
			if (item == null || item.identifier != Const.CommissionSlipItemId || !HasActive || !_slipGiven)
			{
				return;
			}
			// 桌面内挪动物品时可能会再次触发加入回调；已有委托气泡时不要重复结算。
			if (CommissionDialoguePanel.IsActive)
			{
				return;
			}
			if (MapUIManager.Instance == null || MapUIManager.Instance.Current == null || MapUIManager.Instance.Current.Id != "visit")
			{
				return;
			}
			if (VisitSystem.CurrentKind != VisitKind.Home)
			{
				return;
			}
			Profile host = VisitSystem.Target;
			if (host == null)
			{
				return;
			}
			Profile target = HomeTableTarget(host);
			if (target != null)
			{
				OnCounterItemAdded(target, item);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("住宅桌面出示委托单失败：" + ex.Message);
		}
	}

	internal static void ShowSlip(Profile target)
	{
		try
		{
			if (DialogueGate.IsCustomerTalking())
			{
				return;
			}
			if (SalonSystem.CommissionLocked)
			{
				Notify(L10n.T("salon.lock.commission"));
				return;
			}
			if (!CanShowSlip(target))
			{
				Notify(L10n.T("ui.commission.no_target"));
				return;
			}
			CommissionDef def = ActiveDef;
			if (def == null)
			{
				return;
			}
			_trusteeId = target.id;
			SaveState();
			CommissionSlip.RefreshFields();
			Notebook.RefreshBook();
			if (def.HasForm("handover") && def.HasForm("meet"))
			{
				OpenFormChoice(def, target);
				return;
			}
			if (def.HasForm("handover"))
			{
				CommissionDialogue.Open(def, "handover", ActivePrincipal, target, delegate
				{
					Complete("handover");
				});
				return;
			}
			BeginMeet(target);
		}
		catch (Exception ex)
		{
			Log.Error("出示委托单失败", ex);
		}
	}

	private static void OpenFormChoice(CommissionDef def, Profile target)
	{
		if (CustomUIManager.Instance == null)
		{
			CommissionDialogue.Open(def, "handover", ActivePrincipal, target, delegate
			{
				Complete("handover");
			});
			return;
		}
		CustomUIWindow window = null;
		CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("dsfb_commission_form", L10n.T("ui.commission.form_title"), "meta").SetCloseOnEscape();
		builder.AddLabel(L10n.T("ui.commission.form_hint"));
		builder.AddButton(L10n.T("ui.commission.form_handover"), delegate
		{
			if (DialogueGate.IsCustomerTalking())
			{
				return;
			}
			window?.Close();
			CommissionDialogue.Open(def, "handover", ActivePrincipal, target, delegate
			{
				Complete("handover");
			});
		});
		builder.AddButton(L10n.T("ui.commission.form_meet"), delegate
		{
			window?.Close();
			BeginMeet(target);
		});
		builder.AddButton(L10n.T("ui.commission.cancel"), delegate
		{
			window?.Close();
		});
		window = builder.Show();
	}

	private static void BeginMeet(Profile target)
	{
		if (SalonSystem.CommissionLocked)
		{
			Notify(L10n.T("salon.lock.commission"));
			return;
		}
		CommissionDef def = ActiveDef;
		if (def == null || target == null || !def.HasForm("meet"))
		{
			return;
		}
		_trusteeId = target.id;
		_form = "meet";
		_stage = "meet_pending";
		SaveState();
		CommissionSlip.RefreshFields();
		Notebook.RefreshBook();
		Notify(L10n.F("ui.commission.meet_instruction", target.displayName, ActivePrincipal?.displayName ?? ""));
	}

	internal static bool CanMeetAtHome(Profile host)
	{
		if (!HasActive || !_slipGiven || _form != "meet" || host == null)
		{
			return false;
		}
		if (!VisitSystem.CanVisitHome(host))
		{
			return false;
		}
		List<Profile> present = VisitParticipants(host);
		return Contains(present, _principalId) && Contains(present, _trusteeId);
	}

	internal static bool CanMeetAtRoom()
	{
		if (SalonSystem.CommissionLocked)
		{
			return false;
		}
		if (!HasActive || !_slipGiven || _form != "meet" || string.IsNullOrEmpty(_trusteeId))
		{
			return false;
		}
		List<Profile> arrived = NightOuting.ArrivedAt("commission_room");
		return Contains(arrived, _principalId) && Contains(arrived, _trusteeId);
	}

	private static bool Contains(List<Profile> profiles, string id)
	{
		if (profiles == null || string.IsNullOrEmpty(id))
		{
			return false;
		}
		for (int i = 0; i < profiles.Count; i++)
		{
			if (profiles[i] != null && profiles[i].id == id)
			{
				return true;
			}
		}
		return false;
	}

	internal static bool StartHomeMeet(Profile host)
	{
		if (!CanMeetAtHome(host))
		{
			return false;
		}
		CommissionDef def = ActiveDef;
		Profile trustee = ActiveTrustee;
		if (def == null || trustee == null)
		{
			return false;
		}
		CommissionDialogue.Open(def, "meet", ActivePrincipal, trustee, delegate
		{
			Complete("meet");
		}, () => VisitViews.IsOpen);
		return true;
	}

	internal static bool TryEnterMeetingRoomDirect()
	{
		try
		{
			PlayerStore store = PlayerStore.Instance;
			if (store == null || MapUIManager.Instance == null)
			{
				return false;
			}
			if (!store.isAfterhoursIntroduced)
			{
				Notify(L10n.T("ui.commission.room_direct_not_ready"));
				return false;
			}
			if (!CommissionRoomUnlock.Unlocked)
			{
				Notify(L10n.T("ui.commission.room_direct_locked"));
				return false;
			}
			if (store.storeState != PlayerStore.StoreState.CLOSED)
			{
				Notify(L10n.T("ui.commission.room_direct_closed"));
				return false;
			}
			if (MapUIManager.Instance.Current != null || MapUIManager.Instance.IsInTransit)
			{
				return false;
			}
			if (HealthData.IsSeriouslyWounded())
			{
				Notify(L10n.T("ui.commission.room_direct_blocked"));
				return false;
			}
			if (StoreStation.Instance != null && StoreStation.Instance.storeEventManager != null && StoreStation.Instance.storeEventManager.IsEventActive("crackdown"))
			{
				Notify(L10n.T("ui.commission.room_direct_blocked"));
				return false;
			}
			AfterhourLocation room = AfterhourLocation.Get("commission_room");
			if (room == null || !room.IsAvailable())
			{
				Notify(L10n.T("ui.commission.room_direct_blocked"));
				return false;
			}
			// 会客室入口绕过的是 StoreDoor 的外出限制（含社恐休息期与外出次数门槛），
			// 仍要求已经闭店、已开放夜间外出，并保留重伤/戒严限制。
			// 会客室不消耗外出次数；返回时的扣减由 CommissionRoomLocation.Leave 抵消。
			MapUIManager.Instance.Travel(room);
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("直接进入库房会客室失败：" + ex.Message);
			return false;
		}
	}

	internal static bool StartRoomMeet()
	{
		if (SalonSystem.CommissionLocked)
		{
			Notify(L10n.T("salon.lock.commission"));
			return false;
		}
		if (!CanMeetAtRoom())
		{
			return false;
		}
		CommissionDef def = ActiveDef;
		if (def == null)
		{
			return false;
		}
		CommissionDialogue.Open(def, "meet", ActivePrincipal, ActiveTrustee, delegate
		{
			Complete("meet");
		});
		return true;
	}

	internal static void Complete(string form)
	{
		try
		{
			CommissionDef def = ActiveDef;
			Profile principal = ActivePrincipal;
			Profile trustee = ActiveTrustee;
			if (def == null)
			{
				return;
			}
			_form = form;
			ApplyOutcomes(def, principal, trustee);
			if (!def.HasStructuredOutcome)
			{
				if (trustee != null)
				{
					if (def.TargetJobs != null && def.TargetJobs.Length > 0)
					{
						Jobs.ChangeJob(trustee, PickOutcome(def.TargetJobs));
					}
					if (def.PrincipalJobs != null && def.PrincipalJobs.Length > 0 && principal != null)
					{
						Jobs.ChangeJob(principal, PickOutcome(def.PrincipalJobs));
					}
				}
				else if (def.PrincipalJobs != null && def.PrincipalJobs.Length > 0 && principal != null)
				{
					Jobs.ChangeJob(principal, PickOutcome(def.PrincipalJobs));
				}
			}
			Registry.SaveMain();
			DiscardSlip();
			CompletedIds.Add(def.Id);
			_activeId = "";
			_principalId = "";
			_trusteeId = "";
			_form = "";
			_stage = "";
			_slipGiven = false;
			_startDay = -1;
			SaveState();
			Notify(L10n.T("commission.dialogue.done"));
			Notebook.RefreshBook();
			Log.Msg("委托完成：" + def.Id);
		}
		catch (Exception ex)
		{
			Log.Error("结算委托失败", ex);
		}
	}

	private static void ApplyOutcomes(CommissionDef def, Profile principal, Profile trustee)
	{
		List<JToken> always = ReadEffectTokens(def.OutcomeAll);
		foreach (JToken effect in always)
		{
			ApplyEffect(effect, principal, trustee);
		}
		List<JToken> random = ReadEffectTokens(def.OutcomeOne);
		if (random.Count > 0)
		{
			int index = random.Count == 1 ? 0 : RNG.GetRandomInt(0, random.Count - 1);
			ApplyEffect(random[index], principal, trustee);
		}
	}

	private static List<JToken> ReadEffectTokens(JToken token)
	{
		List<JToken> list = new List<JToken>();
		if (token is JArray array)
		{
			foreach (JToken child in array)
			{
				list.Add(child);
			}
		}
		else if (token is JObject)
		{
			list.Add(token);
		}
		return list;
	}

	private static void ApplyEffect(JToken token, Profile principal, Profile trustee)
	{
		try
		{
			if (!(token is JObject effect))
			{
				return;
			}
			string kind = (effect.Value<string>("effect") ?? effect.Value<string>("type") ?? effect.Value<string>("kind") ?? "").ToLowerInvariant();
			if (string.IsNullOrEmpty(kind))
			{
				return;
			}
			if (kind == "trait_choice" || kind == "traitchoice" || kind == "choice")
			{
				int amount = effect.Value<int?>("amount") ?? effect.Value<int?>("value") ?? 1;
				if (amount != 0)
				{
					int total = SalonSystem.AddTraitChoiceTokens(amount);
					Log.Msg("委托结果：自选特质次数 " + (amount >= 0 ? "+" : "") + amount + " → " + total);
				}
				return;
			}
			string targetName = (effect.Value<string>("target") ?? effect.Value<string>("who") ?? "").ToLowerInvariant();
			Profile target = targetName == "principal" ? principal : (targetName == "trustee" ? trustee : null);
			if (target == null)
			{
				return;
			}
			if (kind == "favor")
			{
				TryReadFloat(effect["amount"] ?? effect["value"], out float amount);
				target.favor = Mathf.Clamp(target.favor + amount, 0f, 100f);
				Traits.Refresh(target);
				Log.Msg("委托结果：好感度 " + target.displayName + " " + (amount >= 0f ? "+" : "") + Favor.Format(amount) + " → " + Favor.Format(target.favor));
				return;
			}
			if (kind == "grace")
			{
				int amount = effect.Value<int?>("amount") ?? effect.Value<int?>("value") ?? 0;
				target.gracePoints = Mathf.Max(0, target.gracePoints + amount);
				Log.Msg("委托结果：恩惠 " + target.displayName + " " + (amount >= 0 ? "+" : "") + amount + " → " + target.gracePoints);
				return;
			}
			if (kind == "job" || kind == "jobchange" || kind == "job_change")
			{
				List<string> jobs = new List<string>();
				JToken jobsToken = effect["jobs"] ?? effect["job"];
				if (jobsToken is JArray jobArray)
				{
					foreach (JToken jobToken in jobArray)
					{
						string jobId = jobToken?.Value<string>();
						if (!string.IsNullOrEmpty(jobId))
						{
							jobs.Add(jobId);
						}
					}
				}
				else
				{
					string jobId = jobsToken?.Value<string>();
					if (!string.IsNullOrEmpty(jobId))
					{
						jobs.Add(jobId);
					}
				}
				if (jobs.Count > 0)
				{
					string jobId2 = PickOutcome(jobs.ToArray());
					Jobs.ChangeJob(target, jobId2);
					Log.Msg("委托结果：职业变更 " + target.displayName + " → " + jobId2);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("应用委托结果失败：" + ex.Message);
		}
	}

	private static string PickOutcome(string[] jobs)
	{
		if (jobs == null || jobs.Length == 0)
		{
			return "";
		}
		return jobs[jobs.Length == 1 ? 0 : RNG.GetRandomInt(0, jobs.Length - 1)];
	}

	internal static void Abandon(bool silent = false)
	{
		try
		{
			string old = _activeId;
			DiscardSlip();
			_activeId = "";
			_principalId = "";
			_trusteeId = "";
			_form = "";
			_stage = "";
			_slipGiven = false;
			_startDay = -1;
			SaveState();
			if (!silent)
			{
				Notify(L10n.T("commission.dialogue.abandon"));
			}
			Log.Msg("委托放弃：" + old);
		}
		catch (Exception ex)
		{
			Log.Warn("放弃委托失败：" + ex.Message);
		}
	}

	private static void DiscardSlip()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance != null)
			{
				List<GameItem> items = new List<GameItem>(instance.GetAllItems());
				foreach (GameItem item in items)
				{
					if (item != null && item.identifier == Const.CommissionSlipItemId)
					{
						item.Destroy();
					}
				}
			}
			foreach (GameItem item in HomeTable.GetItems())
			{
				if (item != null && item.identifier == Const.CommissionSlipItemId)
				{
					item.Destroy();
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("清理委托单失败：" + ex.Message);
		}
	}

	internal static string ActiveSummary()
	{
		CommissionDef def = ActiveDef;
		Profile principal = ActivePrincipal;
		Profile trustee = ActiveTrustee;
		if (def == null)
		{
			return "";
		}
		string description = CommissionText.Format(def.Desc, principal, trustee);
		string favor = CommissionText.TargetFavorRequirement(def.Trustee);
		if (string.IsNullOrEmpty(favor))
		{
			return description;
		}
		return string.IsNullOrEmpty(description) ? favor : description + "\n" + favor;
	}

	internal static string ActiveDetailedSummary()
	{
		CommissionDef def = ActiveDef;
		if (def == null)
		{
			return "";
		}
		string requirements = CommissionText.TargetRequirements(def.Trustee);
		if (string.IsNullOrEmpty(requirements))
		{
			return ActiveSummary();
		}
		return L10n.T("ui.commission.target_requirements") + "\n" + requirements;
	}

	internal static void Notify(string text)
	{
		try
		{
			StoreUIManager.Instance.Notify(text);
		}
		catch
		{
		}
	}
}
