using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

internal sealed class CommissionDialoguePage
{
	internal string Speaker;
	internal string SpeakerName;
	internal string Text;
	internal Profile Profile;
}

/// <summary>
/// 委托对话：解析阶段变体、条件、分支、说话人和随机文本。
/// </summary>
internal static class CommissionDialogue
{
	private sealed class LineData
	{
		internal string Speaker;
		internal string SpeakerName;
		internal string Text;
	}

	internal static JObject SelectVariant(CommissionDef def, string stage, Profile principal, Profile trustee)
	{
		try
		{
			if (def?.Dialogue == null)
			{
				return null;
			}
			if (!(def.Dialogue[stage] is JArray variants))
			{
				return null;
			}
			foreach (JToken token in variants)
			{
				if (!(token is JObject variant))
				{
					continue;
				}
				if (MatchesCondition(variant["when"], principal, trustee))
				{
					return variant;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("选择委托对话变体失败：" + ex.Message);
		}
		return null;
	}

	/// <summary>
	/// 对话条件树：all / any / not + 叶子 subject/field/is。
	/// 旧格式 principal/trustee 包装条件仍保留兼容。
	/// </summary>
	internal static bool MatchesCondition(JToken condition, Profile principal, Profile trustee)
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
				if (!MatchesCondition(child, principal, trustee))
				{
					return false;
				}
			}
			return true;
		}
		if (obj["any"] is JArray any)
		{
			bool matched = false;
			foreach (JToken child in any)
			{
				if (MatchesCondition(child, principal, trustee))
				{
					matched = true;
					break;
				}
			}
			return matched;
		}
		if (obj["not"] != null)
		{
			return !MatchesCondition(obj["not"], principal, trustee);
		}
		if (obj["none"] is JArray none)
		{
			foreach (JToken child in none)
			{
				if (MatchesCondition(child, principal, trustee))
				{
					return false;
				}
			}
			return true;
		}
		if (obj["subject"] != null && obj["field"] != null)
		{
			return MatchesLeaf(obj, principal, trustee);
		}
		if (obj["all"] != null || obj["any"] != null)
		{
			return false;
		}
		// 旧格式：{ principal: {...}, trustee: {...} } 或直接字段条件。
		return CommissionSystem.MatchesVariant(condition, principal, trustee);
	}

	private static bool MatchesLeaf(JObject leaf, Profile principal, Profile trustee)
	{
		string subject = leaf.Value<string>("subject") ?? "";
		Profile profile;
		if (string.Equals(subject, "principal", StringComparison.OrdinalIgnoreCase))
		{
			profile = principal;
		}
		else if (string.Equals(subject, "trustee", StringComparison.OrdinalIgnoreCase))
		{
			profile = trustee;
		}
		else
		{
			return false;
		}
		if (profile == null)
		{
			return false;
		}
		string field = leaf.Value<string>("field") ?? "";
		string actual;
		switch (field)
		{
		case "job":
			actual = profile.jobId;
			break;
		case "sideJob":
			actual = profile.sideJobId;
			break;
		case "experience":
			actual = profile.experienceId;
			break;
		case "faction":
			actual = profile.faction;
			break;
		default:
			return false;
		}
		JToken expected = leaf["is"];
		if (expected == null || expected.Type == JTokenType.Null)
		{
			return false;
		}
		if (expected is JArray array)
		{
			foreach (JToken value in array)
			{
				if (string.Equals(actual, value.Value<string>(), StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}
		return string.Equals(actual, expected.Value<string>(), StringComparison.Ordinal);
	}

	private static string SpeakerName(string speaker, string custom, Profile principal, Profile trustee)
	{
		if (!string.IsNullOrEmpty(custom))
		{
			return custom;
		}
		switch ((speaker ?? "").ToLowerInvariant())
		{
		case "trustee":
			return trustee?.displayName ?? "";
		case "player":
			return L10n.T("ui.commission.player");
		case "principal":
			return principal?.displayName ?? "";
		default:
			return speaker ?? "";
		}
	}

	internal static string SelectText(CommissionDef def, string stage, Profile principal, Profile trustee)
	{
		JObject variant = SelectVariant(def, stage, principal, trustee);
		string key = variant?.Value<string>("key");
		if (string.IsNullOrEmpty(key))
		{
			key = "commission." + def?.Id + "." + stage;
		}
		string text = CommissionText.Local(key);
		if (string.IsNullOrEmpty(text) || text == key)
		{
			// 旧结构变体自身带 key 时，优先使用它；否则仍按旧逻辑回退。
			string stageKey = "commission." + def?.Id + "." + stage;
			string stageText = CommissionText.Local(stageKey);
			if (!string.IsNullOrEmpty(stageText) && stageText != stageKey)
			{
				text = stageText;
			}
		}
		return CommissionText.Format(text, principal, trustee);
	}

	private static List<LineData> ResolveLines(JToken blocksToken, Profile principal, Profile trustee)
	{
		List<LineData> result = new List<LineData>();
		AppendLines(blocksToken, principal, trustee, result);
		return result;
	}

	private static void AppendLines(JToken blocksToken, Profile principal, Profile trustee, List<LineData> result)
	{
		if (!(blocksToken is JArray blocks))
		{
			return;
		}
		foreach (JToken token in blocks)
		{
			if (!(token is JObject block))
			{
				continue;
			}
			if (block["if"] != null)
			{
				AppendLines(MatchesCondition(block["if"], principal, trustee) ? block["then"] : block["else"], principal, trustee, result);
				continue;
			}
			// 兼容旧结构：线条上的 when。
			if (block["when"] != null && !MatchesCondition(block["when"], principal, trustee))
			{
				continue;
			}
			string speaker = block.Value<string>("speaker") ?? "principal";
			string textKey = block.Value<string>("key") ?? block.Value<string>("textKey");
			string raw = !string.IsNullOrEmpty(textKey)
				? CommissionText.Local(textKey)
				: (block.Value<string>("text") ?? "");
			if (string.IsNullOrEmpty(textKey) && block.Value<string>("text") == null)
			{
				continue;
			}
			string text = CommissionText.Format(raw, principal, trustee);
			result.Add(new LineData
			{
				Speaker = speaker,
				SpeakerName = SpeakerName(speaker, block.Value<string>("speakerName"), principal, trustee),
				Text = text
			});
		}
	}

	private static Profile SpeakerProfile(string speaker, Profile principal, Profile trustee)
	{
		switch ((speaker ?? "").ToLowerInvariant())
		{
		case "trustee":
			return trustee;
		case "principal":
			return principal;
		default:
			return null;
		}
	}

	private static void AppendLinePages(List<CommissionDialoguePage> pages, LineData line, Profile principal, Profile trustee)
	{
		Profile profile = SpeakerProfile(line.Speaker, principal, trustee);
		Dialogue chain = Dlg.Chain(DialogueTitle(line), new string[1] { line.Text }, out Dialogue _);
		while (chain != null)
		{
			pages.Add(new CommissionDialoguePage
			{
				Speaker = line.Speaker,
				SpeakerName = line.SpeakerName,
				Text = chain.plainText ?? "",
				Profile = profile
			});
			chain = chain.nextDialogue;
		}
	}

	internal static List<CommissionDialoguePage> BuildVariantPages(JObject variant, Profile principal, Profile trustee)
	{
		List<CommissionDialoguePage> pages = new List<CommissionDialoguePage>();
		foreach (LineData line in ResolveLines(variant?["lines"], principal, trustee))
		{
			AppendLinePages(pages, line, principal, trustee);
		}
		return pages;
	}

	internal static List<CommissionDialoguePage> BuildFallbackPages(CommissionDef def, string stage, Profile principal, Profile trustee)
	{
		Profile profile = trustee ?? principal;
		string speaker = trustee != null ? "trustee" : "principal";
		string name = trustee?.displayName ?? principal?.displayName ?? "";
		string text = SelectText(def, stage, principal, trustee);
		List<CommissionDialoguePage> pages = new List<CommissionDialoguePage>();
		Dialogue chain = Dlg.Chain(name, new string[1] { text }, out Dialogue _);
		while (chain != null)
		{
			pages.Add(new CommissionDialoguePage
			{
				Speaker = speaker,
				SpeakerName = name,
				Text = chain.plainText ?? "",
				Profile = profile
			});
			chain = chain.nextDialogue;
		}
		return pages;
	}

	internal static List<CommissionDialoguePage> BuildPages(CommissionDef def, string stage, Profile principal, Profile trustee)
	{
		JObject variant = SelectVariant(def, stage, principal, trustee);
		List<CommissionDialoguePage> pages = BuildVariantPages(variant, principal, trustee);
		if (pages.Count == 0)
		{
			pages = BuildFallbackPages(def, stage, principal, trustee);
		}
		return pages;
	}

	private static string DialogueTitle(LineData line)
	{
		if (string.Equals(line.Speaker, "player", StringComparison.OrdinalIgnoreCase))
		{
			return Dlg.Player;
		}
		return line.SpeakerName;
	}

	private static void ApplySpeakerContext(Dialogue chain, string speakerAlias, Action<Dialogue, string> configurePage)
	{
		if (configurePage == null)
		{
			return;
		}
		Dialogue page = chain;
		while (page != null)
		{
			configurePage(page, speakerAlias);
			page = page.nextDialogue;
		}
	}

	private static Dialogue BuildVariantBody(JObject variant, Profile principal, Profile trustee, Action<Dialogue, string> configurePage, out Dialogue last)
	{
		List<LineData> lines = ResolveLines(variant?["lines"], principal, trustee);
		Dialogue first = null;
		Dialogue tail = null;
		foreach (LineData line in lines)
		{
			Dialogue chain = Dlg.Chain(DialogueTitle(line), new string[1] { line.Text }, out Dialogue chainLast);
			ApplySpeakerContext(chain, line.Speaker, configurePage);
			if (first == null)
			{
				first = chain;
			}
			else
			{
				tail.SetNextDialogue(chain);
			}
			tail = chainLast;
		}
		last = tail;
		return first;
	}

	/// <summary>测试用：不判断 when，直接显示指定变体。</summary>
	internal static Dialogue BuildVariantDialogue(JObject variant, Profile principal, Profile trustee, out Dialogue last)
	{
		return BuildVariantBody(variant, principal, trustee, null, out last);
	}

	internal static Dialogue BuildVariantDialogue(JObject variant, Profile principal, Profile trustee, Action<Dialogue, string> configurePage, out Dialogue last)
	{
		return BuildVariantBody(variant, principal, trustee, configurePage, out last);
	}

	internal static Dialogue BuildDialogue(CommissionDef def, string stage, Profile principal, Profile trustee, Action onDone)
	{
		return BuildDialogue(def, stage, principal, trustee, null, out Dialogue _, onDone);
	}

	internal static Dialogue BuildDialogue(CommissionDef def, string stage, Profile principal, Profile trustee, out Dialogue last, Action onDone)
	{
		return BuildDialogue(def, stage, principal, trustee, null, out last, onDone);
	}

	internal static Dialogue BuildDialogue(CommissionDef def, string stage, Profile principal, Profile trustee, Action<Dialogue, string> configurePage, out Dialogue last, Action onDone)
	{
		JObject variant = SelectVariant(def, stage, principal, trustee);
		Dialogue first = BuildVariantBody(variant, principal, trustee, configurePage, out Dialogue tail);
		if (first == null)
		{
			string alias = trustee != null ? "trustee" : "principal";
			string speaker = trustee?.displayName ?? principal?.displayName ?? "";
			string text = SelectText(def, stage, principal, trustee);
			first = Dlg.Chain(speaker, new string[1] { text }, out tail);
			ApplySpeakerContext(first, alias, configurePage);
		}
		last = tail;
		if (onDone != null)
		{
			tail.SetEndAction(onDone);
		}
		return first;
	}

	internal static void Open(CommissionDef def, string stage, Profile principal, Profile trustee, Action onDone, Func<bool> contextCheck = null)
	{
		try
		{
			if (def == null || DialogUIManager.Instance == null)
			{
				onDone?.Invoke();
				return;
			}
			JObject variant = SelectVariant(def, stage, principal, trustee);
			string action = variant?.Value<string>("action") ?? "";
			if (!string.IsNullOrEmpty(action))
			{
				CommissionCutscenes.TryPlay(action, def, principal, trustee);
			}
			List<CommissionDialoguePage> pages = BuildVariantPages(variant, principal, trustee);
			if (pages.Count == 0)
			{
				pages = BuildFallbackPages(def, stage, principal, trustee);
			}
			if (!CommissionDialoguePanel.Show(pages, onDone, contextCheck: contextCheck))
			{
				Log.Warn("打开委托面谈对话失败：面板不可用或已有对话。");
				onDone?.Invoke();
			}
		}
		catch (Exception ex)
		{
			Log.Error("打开委托对话失败", ex);
			onDone?.Invoke();
		}
	}
}
