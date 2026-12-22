using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>
/// 会客室里的开发者测试入口：按顺序播放所有委托的所有阶段变体。
/// 使用独立的原版气泡克隆层；主/目标角色由会客室里实际邀请到的两位熟客充当。
/// </summary>
internal static class CommissionDialogueTest
{
	private static readonly string[] StageOrder = new string[3] { "initiate", "handover", "meet" };

	internal static void PlayAll()
	{
		if (!Settings.TestMode)
		{
			return;
		}
		try
		{
			if (SalonSystem.CommissionLocked)
			{
				CommissionSystem.Notify(L10n.T("salon.lock.commission"));
				return;
			}
			if (DialogUIManager.Instance == null)
			{
				CommissionSystem.Notify(L10n.T("ui.commission.test_empty"));
				return;
			}
			if (DialogUIManager.Instance.currentDialog != null || CommissionDialoguePanel.IsActive)
			{
				return;
			}
			PickTestProfiles(out Profile principal, out Profile trustee);
			List<CommissionDialoguePage> pages = new List<CommissionDialoguePage>();
			int variantsShown = 0;
			foreach (CommissionDef def in CommissionSystem.AllDefs)
			{
				if (def?.Dialogue == null)
				{
					continue;
				}
				foreach (string stage in StageOrder)
				{
					if (!(def.Dialogue[stage] is JArray variants))
					{
						continue;
					}
					for (int i = 0; i < variants.Count; i++)
					{
						if (!(variants[i] is JObject variant))
						{
							continue;
						}
						List<CommissionDialoguePage> body = CommissionDialogue.BuildVariantPages(variant, principal, trustee);
						if (body.Count == 0)
						{
							continue;
						}
						string kind = variant["when"] != null
							? L10n.T("ui.commission.test_conditional")
							: L10n.T("ui.commission.test_default");
						string headerText = L10n.F("ui.commission.test_header", def.Name, StageLabel(stage), i + 1, variants.Count, kind);
						pages.Add(new CommissionDialoguePage
						{
							Speaker = "test",
							SpeakerName = L10n.T("ui.commission.test_speaker"),
							Text = headerText,
							Profile = null
						});
						pages.AddRange(body);
						variantsShown++;
					}
				}
			}
			if (pages.Count == 0)
			{
				CommissionSystem.Notify(L10n.T("ui.commission.test_empty"));
				return;
			}
			pages.Add(new CommissionDialoguePage
			{
				Speaker = "test",
				SpeakerName = L10n.T("ui.commission.test_speaker"),
				Text = L10n.T("ui.commission.test_finished"),
				Profile = null
			});
			if (!CommissionDialoguePanel.Show(pages, null, recordHistory: false))
			{
				Log.Warn("对话测试启动失败：面谈面板不可用或已有对话。");
				return;
			}
			Log.Msg("对话测试：已载入 " + variantsShown + " 个阶段变体（使用 " + principal.displayName + " / " + trustee.displayName + "）。");
		}
		catch (Exception ex)
		{
			Log.Error("打开全部对话测试失败", ex);
		}
	}

	private static void PickTestProfiles(out Profile principal, out Profile trustee)
	{
		List<Profile> arrived = NightOuting.ArrivedAt("commission_room");
		if (arrived != null && arrived.Count >= 2)
		{
			principal = arrived[0];
			trustee = arrived[1];
			return;
		}
		Profile activePrincipal = CommissionSystem.ActivePrincipal;
		Profile activeTrustee = CommissionSystem.ActiveTrustee;
		if (activePrincipal != null && activeTrustee != null)
		{
			principal = activePrincipal;
			trustee = activeTrustee;
			return;
		}
		principal = TestProfile("__dsfb_test_principal", L10n.T("ui.commission.test_principal"), false, "FACTION_LOWER_LEVEL", "scavenger");
		trustee = TestProfile("__dsfb_test_trustee", L10n.T("ui.commission.test_trustee"), true, "FACTION_UPPER_LEVEL", "corporate_hospital");
	}

	private static Profile TestProfile(string id, string name, bool female, string faction, string job)
	{
		return new Profile
		{
			id = id,
			displayName = name,
			female = female,
			faction = faction,
			jobId = job,
			favor = 100,
			trades = 1
		};
	}

	private static string StageLabel(string stage)
	{
		switch (stage)
		{
		case "initiate":
			return L10n.T("ui.commission.test_stage_initiate");
		case "handover":
			return L10n.T("ui.commission.test_stage_handover");
		case "meet":
			return L10n.T("ui.commission.test_stage_meet");
		default:
			return stage;
		}
	}
}
