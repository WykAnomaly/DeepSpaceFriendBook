using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>沙龙谈话的阶段名。</summary>
internal static class SalonDialogueStages
{
	internal const string Initiate = "initiate";

	internal const string Success = "success";

	internal const string Failure = "failure";
}

/// <summary>沙龙谈话的两个角色名。</summary>
internal static class SalonDialogueRoles
{
	internal const string Initiator = "initiator";

	internal const string Passive = "passive";
}

internal sealed class SalonDialogueLine
{
	internal string Speaker;

	internal string TextKey;
}

internal sealed class SalonDialogueBranch
{
	internal string Id;

	internal JToken When;

	internal bool IsDefault;

	internal readonly List<SalonDialogueLine> Initiate = new List<SalonDialogueLine>();

	internal readonly List<SalonDialogueLine> Success = new List<SalonDialogueLine>();

	internal readonly List<SalonDialogueLine> Failure = new List<SalonDialogueLine>();

	internal List<SalonDialogueLine> GetStage(string stage)
	{
		switch ((stage ?? "").ToLowerInvariant())
		{
		case SalonDialogueStages.Initiate:
			return Initiate;
		case SalonDialogueStages.Success:
			return Success;
		case SalonDialogueStages.Failure:
			return Failure;
		default:
			return null;
		}
	}

	internal bool Matches(Profile initiator, Profile passive)
	{
		if (IsDefault)
		{
			return true;
		}
		return SalonDialogueConditions.Matches(When, initiator, passive);
	}
}

internal sealed class SalonTopicDialogues
{
	internal string TopicId;

	internal readonly List<SalonDialogueBranch> Branches = new List<SalonDialogueBranch>();

	internal SalonDialogueBranch Default;
}

internal sealed class SalonDialogueSelection
{
	internal SalonTopicDef Topic;

	internal SalonTopicDialogues Dialogues;

	internal SalonDialogueBranch Branch;

	internal Profile Initiator;

	internal Profile Passive;

	internal string BranchLabel
	{
		get
		{
			if (Branch == null)
			{
				return "";
			}
			return Branch.IsDefault ? "default" : (Branch.Id ?? "");
		}
	}

	internal List<SalonDialogueLine> GetStage(string stage)
	{
		List<SalonDialogueLine> lines = Branch?.GetStage(stage);
		if (lines != null && lines.Count > 0)
		{
			return lines;
		}
		lines = Dialogues?.Default?.GetStage(stage);
		if (lines != null)
		{
			return lines;
		}
		return new List<SalonDialogueLine>();
	}
}

/// <summary>
/// 沙龙谈话分支的条件匹配。
/// 条件树沿用 all/any/none/not + subject/field/is；subject 为 initiator 或 passive。
/// is 除了固定值外，还可以是 initiator/passive（与另一角色同字段比较），
/// 或 { "role": "passive", "field": "faction" }（与另一角色指定字段比较）。
/// </summary>
internal static class SalonDialogueConditions
{
	internal static bool Matches(JToken condition, Profile initiator, Profile passive)
	{
		if (condition == null || condition.Type == JTokenType.Null)
		{
			return true;
		}
		if (!(condition is JObject obj))
		{
			return false;
		}
		if (obj["all"] is JArray all)
		{
			foreach (JToken child in all)
			{
				if (!Matches(child, initiator, passive))
				{
					return false;
				}
			}
			return true;
		}
		if (obj["any"] is JArray any)
		{
			foreach (JToken child in any)
			{
				if (Matches(child, initiator, passive))
				{
					return true;
				}
			}
			return false;
		}
		if (obj["not"] != null)
		{
			return !Matches(obj["not"], initiator, passive);
		}
		if (obj["none"] is JArray none)
		{
			foreach (JToken child in none)
			{
				if (Matches(child, initiator, passive))
				{
					return false;
				}
			}
			return true;
		}
		if (obj["subject"] != null && obj["field"] != null)
		{
			return MatchesLeaf(obj, initiator, passive);
		}
		return false;
	}

	private static bool MatchesLeaf(JObject leaf, Profile initiator, Profile passive)
	{
		Profile subject = ResolveRole(leaf.Value<string>("subject") ?? "", initiator, passive);
		if (subject == null)
		{
			return false;
		}
		string field = leaf.Value<string>("field") ?? "";
		JToken expected = leaf["is"];
		if (expected == null || expected.Type == JTokenType.Null)
		{
			return false;
		}
		if (string.Equals(field, "favor", StringComparison.OrdinalIgnoreCase))
		{
			return MatchesFavor(subject.favor, expected, subject, field, initiator, passive);
		}
		string actual;
		if (!TryGetStringField(subject, field, out actual))
		{
			return false;
		}
		return MatchesString(actual, expected, subject, field, initiator, passive);
	}

	private static bool MatchesString(string actual, JToken expected, Profile subject, string field, Profile initiator, Profile passive)
	{
		if (expected is JArray array)
		{
			foreach (JToken child in array)
			{
				if (MatchesString(actual, child, subject, field, initiator, passive))
				{
					return true;
				}
			}
			return false;
		}
		if (expected is JObject obj)
		{
			string role = obj.Value<string>("role") ?? "";
			Profile other = ResolveRole(role, initiator, passive);
			if (other == null)
			{
				return false;
			}
			string otherField = obj.Value<string>("field") ?? field;
			string otherValue;
			if (!TryGetStringField(other, otherField, out otherValue))
			{
				return false;
			}
			return string.Equals(actual, otherValue, StringComparison.Ordinal);
		}
		string expectedValue = expected.Value<string>() ?? "";
		if (IsRoleToken(expectedValue))
		{
			Profile other = ResolveRole(expectedValue, initiator, passive);
			if (other == null)
			{
				return false;
			}
			string otherValue;
			if (!TryGetStringField(other, field, out otherValue))
			{
				return false;
			}
			return string.Equals(actual, otherValue, StringComparison.Ordinal);
		}
		return string.Equals(actual, expectedValue, StringComparison.Ordinal);
	}

	private static bool MatchesFavor(float actual, JToken expected, Profile subject, string field, Profile initiator, Profile passive)
	{
		if (expected is JArray array)
		{
			foreach (JToken child in array)
			{
				if (MatchesFavor(actual, child, subject, field, initiator, passive))
				{
					return true;
				}
			}
			return false;
		}
		if (expected is JObject obj)
		{
			string role = obj.Value<string>("role") ?? "";
			if (!string.IsNullOrEmpty(role))
			{
				Profile other = ResolveRole(role, initiator, passive);
				string otherField = obj.Value<string>("field") ?? "favor";
				if (other != null && string.Equals(otherField, "favor", StringComparison.OrdinalIgnoreCase))
				{
					return Math.Abs(actual - other.favor) < 0.0001f;
				}
				return false;
			}
			foreach (JProperty property in obj.Properties())
			{
				float value;
				if (!TryReadFloat(property.Value, out value))
				{
					continue;
				}
				switch (property.Name)
				{
				case ">=":
					if (actual < value) return false;
					break;
				case ">":
					if (actual <= value) return false;
					break;
				case "<=":
					if (actual > value) return false;
					break;
				case "<":
					if (actual >= value) return false;
					break;
				case "==":
					if (Math.Abs(actual - value) >= 0.0001f) return false;
					break;
				case "!=":
					if (Math.Abs(actual - value) < 0.0001f) return false;
					break;
				default:
					return false;
				}
			}
			return true;
		}
		if (expected.Type == JTokenType.Integer || expected.Type == JTokenType.Float)
		{
			return Math.Abs(actual - expected.Value<float>()) < 0.0001f;
		}
		string text = expected.Value<string>() ?? "";
		if (IsRoleToken(text))
		{
			Profile other = ResolveRole(text, initiator, passive);
			return other != null && Math.Abs(actual - other.favor) < 0.0001f;
		}
		float number;
		return TryParseFloat(text, out number) && Math.Abs(actual - number) < 0.0001f;
	}

	private static bool TryGetStringField(Profile profile, string field, out string value)
	{
		value = "";
		if (profile == null)
		{
			return false;
		}
		switch ((field ?? "").ToLowerInvariant())
		{
		case "faction":
			value = profile.faction ?? "";
			return true;
		case "job":
			value = profile.jobId ?? "";
			return true;
		case "sidejob":
			value = profile.sideJobId ?? "";
			return true;
		case "experience":
			value = profile.experienceId ?? "";
			return true;
		default:
			return false;
		}
	}

	private static Profile ResolveRole(string role, Profile initiator, Profile passive)
	{
		if (string.Equals(role, SalonDialogueRoles.Initiator, StringComparison.OrdinalIgnoreCase))
		{
			return initiator;
		}
		if (string.Equals(role, SalonDialogueRoles.Passive, StringComparison.OrdinalIgnoreCase))
		{
			return passive;
		}
		return null;
	}

	private static bool IsRoleToken(string value)
	{
		return string.Equals(value, SalonDialogueRoles.Initiator, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(value, SalonDialogueRoles.Passive, StringComparison.OrdinalIgnoreCase);
	}

	private static bool TryReadFloat(JToken token, out float value)
	{
		value = 0f;
		return token != null && TryParseFloat(token.Value<string>() ?? "", out value);
	}

	private static bool TryParseFloat(string text, out float value)
	{
		return float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
	}
}

/// <summary>
/// 读取 ModFolder/SalonDialogues.json。
/// 文件缺少的默认分支或阶段会退回到旧版话题文本键，保证升级或写坏文件时仍有对话。
/// </summary>
internal static class SalonDialogueLibrary
{
	private const string FileName = "SalonDialogues.json";

	private static readonly Dictionary<string, SalonTopicDialogues> ByTopic = new Dictionary<string, SalonTopicDialogues>(StringComparer.Ordinal);

	private static bool _loaded;

	internal static void EnsureLoaded(IReadOnlyList<SalonTopicDef> topics)
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		ByTopic.Clear();
		string path = Path.Combine(Const.ModFolder, FileName);
		int fileTopicCount = 0;
		try
		{
			if (!File.Exists(path))
			{
				Log.Warn("找不到 " + FileName + "：沙龙谈话将使用旧版默认文本。");
			}
			else
			{
				JObject root = JObject.Parse(File.ReadAllText(path));
				JObject topicObjects = root["topics"] as JObject;
				if (topicObjects == null)
				{
					Log.Warn(FileName + " 缺少 topics 对象。");
				}
				else
				{
					foreach (JProperty property in topicObjects.Properties())
					{
						if (!(property.Value is JObject obj))
						{
							continue;
						}
						SalonTopicDialogues parsed = ParseTopic(property.Name, obj);
						if (parsed == null)
						{
							continue;
						}
						ByTopic[property.Name] = parsed;
						fileTopicCount++;
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取 " + FileName + " 失败：" + ex.Message);
		}
		if (topics != null)
		{
			foreach (SalonTopicDef topic in topics)
			{
				if (topic == null || string.IsNullOrEmpty(topic.Id))
				{
					continue;
				}
				SalonTopicDialogues dialogues;
				if (!ByTopic.TryGetValue(topic.Id, out dialogues) || dialogues == null)
				{
					dialogues = new SalonTopicDialogues
					{
						TopicId = topic.Id
					};
					ByTopic[topic.Id] = dialogues;
				}
				EnsureDefault(dialogues, topic);
			}
		}
		Log.Msg("沙龙谈话已加载：" + ByTopic.Count + " 个话题，条件文件 " + fileTopicCount + " 个（" + path + "）");
	}

	internal static SalonTopicDialogues Get(string topicId)
	{
		if (string.IsNullOrEmpty(topicId))
		{
			return null;
		}
		SalonTopicDialogues value;
		ByTopic.TryGetValue(topicId, out value);
		return value;
	}

	private static SalonTopicDialogues ParseTopic(string topicId, JObject obj)
	{
		SalonTopicDialogues dialogues = new SalonTopicDialogues
		{
			TopicId = topicId
		};
		if (obj["branches"] is JArray branches)
		{
			int index = 0;
			foreach (JToken token in branches)
			{
				index++;
				if (!(token is JObject branchObj))
				{
					continue;
				}
				SalonDialogueBranch branch = ParseBranch(branchObj, topicId + "#" + index, isDefault: false);
				if (branch != null)
				{
					dialogues.Branches.Add(branch);
				}
			}
		}
		if (obj["default"] is JObject defaultObj)
		{
			dialogues.Default = ParseBranch(defaultObj, "default", isDefault: true);
		}
		return dialogues;
	}

	private static SalonDialogueBranch ParseBranch(JObject obj, string fallbackId, bool isDefault)
	{
		if (obj == null || obj.Type == JTokenType.Null)
		{
			return null;
		}
		SalonDialogueBranch branch = new SalonDialogueBranch
		{
			Id = obj.Value<string>("id") ?? fallbackId,
			When = obj["when"] ?? obj["condition"],
			IsDefault = isDefault
		};
		if (!isDefault && (branch.When == null || branch.When.Type == JTokenType.Null))
		{
			Log.Warn("沙龙谈话分支缺少 when：" + branch.Id + "，已忽略。");
			return null;
		}
		ReadStage(obj["initiate"], branch.Initiate, branch.Id, SalonDialogueStages.Initiate);
		ReadStage(obj["success"], branch.Success, branch.Id, SalonDialogueStages.Success);
		ReadStage(obj["failure"], branch.Failure, branch.Id, SalonDialogueStages.Failure);
		if (!isDefault && (branch.Initiate.Count == 0 || branch.Success.Count == 0 || branch.Failure.Count == 0))
		{
			Log.Warn("沙龙谈话分支缺少阶段（将使用默认分支对应阶段）：" + branch.Id);
		}
		return branch;
	}

	private static void ReadStage(JToken token, List<SalonDialogueLine> lines, string branchId, string stage)
	{
		if (token == null || token.Type == JTokenType.Null)
		{
			return;
		}
		if (token is JObject single)
		{
			AddLine(single, lines, branchId, stage);
			return;
		}
		if (!(token is JArray array))
		{
			Log.Warn("沙龙谈话阶段格式错误：" + branchId + "." + stage + " 需要数组。");
			return;
		}
		foreach (JToken item in array)
		{
			if (item is JObject line)
			{
				AddLine(line, lines, branchId, stage);
			}
		}
	}

	private static void AddLine(JObject obj, List<SalonDialogueLine> lines, string branchId, string stage)
	{
		string speaker = obj.Value<string>("speaker") ?? "";
		if (!string.Equals(speaker, SalonDialogueRoles.Initiator, StringComparison.OrdinalIgnoreCase)
			&& !string.Equals(speaker, SalonDialogueRoles.Passive, StringComparison.OrdinalIgnoreCase))
		{
			Log.Warn("沙龙谈话 speaker 非法（只能是 initiator/passive）：" + branchId + "." + stage);
			return;
		}
		string key = obj.Value<string>("key") ?? obj.Value<string>("textKey") ?? "";
		if (string.IsNullOrEmpty(key))
		{
			Log.Warn("沙龙谈话台词缺少 key：" + branchId + "." + stage);
			return;
		}
		lines.Add(new SalonDialogueLine
		{
			Speaker = speaker,
			TextKey = key
		});
	}

	private static void EnsureDefault(SalonTopicDialogues dialogues, SalonTopicDef topic)
	{
		SalonDialogueBranch fallback = CreateFallbackDefault(topic);
		if (dialogues.Default == null)
		{
			dialogues.Default = fallback;
			return;
		}
		dialogues.Default.IsDefault = true;
		FillDefaultStage(dialogues.Default.Initiate, fallback.Initiate);
		FillDefaultStage(dialogues.Default.Success, fallback.Success);
		FillDefaultStage(dialogues.Default.Failure, fallback.Failure);
	}

	private static void FillDefaultStage(List<SalonDialogueLine> target, List<SalonDialogueLine> fallback)
	{
		if (target.Count == 0)
		{
			target.AddRange(fallback);
		}
	}

	private static SalonDialogueBranch CreateFallbackDefault(SalonTopicDef topic)
	{
		string id = topic?.Id ?? "";
		SalonDialogueBranch branch = new SalonDialogueBranch
		{
			Id = "default",
			IsDefault = true
		};
		branch.Initiate.Add(new SalonDialogueLine
		{
			Speaker = SalonDialogueRoles.Initiator,
			TextKey = string.IsNullOrEmpty(topic?.PreKey) ? ("salon.topic." + id + ".pre") : topic.PreKey
		});
		branch.Success.Add(new SalonDialogueLine
		{
			Speaker = SalonDialogueRoles.Passive,
			TextKey = string.IsNullOrEmpty(topic?.PostKey) ? ("salon.topic." + id + ".post") : topic.PostKey
		});
		branch.Failure.Add(new SalonDialogueLine
		{
			Speaker = SalonDialogueRoles.Passive,
			TextKey = "salon.topic.give_up"
		});
		return branch;
	}
}

internal static class SalonDialoguePicker
{
	internal static SalonDialogueSelection Pick(SalonTopicDef topic, List<Profile> guests, HashSet<string> initiatedIds, HashSet<string> spokenIds, SalonTopicDialogues dialogues)
	{
		if (topic == null || guests == null || guests.Count == 0 || dialogues == null)
		{
			return null;
		}
		List<Profile> candidates = new List<Profile>();
		foreach (Profile guest in guests)
		{
			if (guest != null && topic.CanInitiate(guest))
			{
				candidates.Add(guest);
			}
		}
		if (candidates.Count == 0)
		{
			return null;
		}
		List<Profile> fresh = new List<Profile>();
		foreach (Profile candidate in candidates)
		{
			if (!ContainsId(initiatedIds, candidate.id))
			{
				fresh.Add(candidate);
			}
		}
		Profile initiator = PickRandom(fresh.Count > 0 ? fresh : candidates);
		if (initiator == null)
		{
			return null;
		}
		SalonDialogueBranch branch = null;
		Profile passive = null;
		if (TryPickConditional(initiator, guests, spokenIds, dialogues, requireUnspoken: true, out branch, out passive)
			|| TryPickConditional(initiator, guests, spokenIds, dialogues, requireUnspoken: false, out branch, out passive))
		{
			return NewSelection(topic, dialogues, branch, initiator, passive);
		}
		if (TryPickDefault(initiator, guests, spokenIds, dialogues, requireUnspoken: true, out passive)
			|| TryPickDefault(initiator, guests, spokenIds, dialogues, requireUnspoken: false, out passive))
		{
			branch = dialogues.Default;
			return NewSelection(topic, dialogues, branch, initiator, passive);
		}
		return null;
	}

	private static SalonDialogueSelection NewSelection(SalonTopicDef topic, SalonTopicDialogues dialogues, SalonDialogueBranch branch, Profile initiator, Profile passive)
	{
		return new SalonDialogueSelection
		{
			Topic = topic,
			Dialogues = dialogues,
			Branch = branch,
			Initiator = initiator,
			Passive = passive
		};
	}

	private static bool TryPickConditional(Profile initiator, List<Profile> guests, HashSet<string> spokenIds, SalonTopicDialogues dialogues, bool requireUnspoken, out SalonDialogueBranch branch, out Profile passive)
	{
		branch = null;
		passive = null;
		List<SalonDialogueBranch> branches = new List<SalonDialogueBranch>();
		List<List<Profile>> choices = new List<List<Profile>>();
		foreach (SalonDialogueBranch candidate in dialogues.Branches)
		{
			if (candidate == null)
			{
				continue;
			}
			List<Profile> passives = new List<Profile>();
			foreach (Profile guest in guests)
			{
				if (guest == null || SameProfile(guest, initiator))
				{
					continue;
				}
				bool unspoken = !ContainsId(spokenIds, guest.id);
				if (unspoken != requireUnspoken)
				{
					continue;
				}
				if (candidate.Matches(initiator, guest))
				{
					passives.Add(guest);
				}
			}
			if (passives.Count > 0)
			{
				branches.Add(candidate);
				choices.Add(passives);
			}
		}
		if (branches.Count == 0)
		{
			return false;
		}
		int index = RandomIndex(branches.Count);
		branch = branches[index];
		List<Profile> selected = choices[index];
		passive = selected[RandomIndex(selected.Count)];
		return passive != null;
	}

	private static bool TryPickDefault(Profile initiator, List<Profile> guests, HashSet<string> spokenIds, SalonTopicDialogues dialogues, bool requireUnspoken, out Profile passive)
	{
		passive = null;
		if (dialogues.Default == null)
		{
			return false;
		}
		List<Profile> passives = new List<Profile>();
		foreach (Profile guest in guests)
		{
			if (guest == null || SameProfile(guest, initiator))
			{
				continue;
			}
			bool unspoken = !ContainsId(spokenIds, guest.id);
			if (unspoken == requireUnspoken)
			{
				passives.Add(guest);
			}
		}
		if (passives.Count == 0)
		{
			return false;
		}
		passive = passives[RandomIndex(passives.Count)];
		return passive != null;
	}

	private static Profile PickRandom(List<Profile> list)
	{
		if (list == null || list.Count == 0)
		{
			return null;
		}
		return list[RandomIndex(list.Count)];
	}

	private static int RandomIndex(int count)
	{
		if (count <= 1)
		{
			return 0;
		}
		return RNG.GetRandomInt(0, count - 1);
	}

	private static bool SameProfile(Profile a, Profile b)
	{
		if (a == null || b == null)
		{
			return false;
		}
		if (!string.IsNullOrEmpty(a.id) && !string.IsNullOrEmpty(b.id))
		{
			return string.Equals(a.id, b.id, StringComparison.Ordinal);
		}
		return a == b;
	}

	private static bool ContainsId(HashSet<string> ids, string id)
	{
		if (ids == null || string.IsNullOrEmpty(id))
		{
			return false;
		}
		return ids.Contains(id);
	}
}
