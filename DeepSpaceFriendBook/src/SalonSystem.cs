using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 仓库沙龙：每周一次，在会客室用桌上的餐食招待已到场熟客。
/// 会话状态只存在于当前会客室行程；每周次数、特质机会和礼物使用模组存档持久化。
/// </summary>
internal static class SalonSystem
{
	private enum TalkPhase
	{
		None,
		PreDialogue,
		Waiting,
		PostDialogue,
		FailureDialogue
	}

	private const string StateKey = "salon_v1";

	private const string ConfirmWindowId = "dsfb_salon_confirm";

	private const string SummaryWindowId = "dsfb_salon_summary";

	private const int DaysPerWeek = 7;

	private const string RoomId = "commission_room";

	private static int _lastSalonDay = -1;

	private static int _traitRerollTokens;

	private static int _traitChoiceTokens;

	private static bool _stateLoaded;

	private static bool _inRoom;

	private static CustomUIWindow _panelWindow;

	private static bool _panelDirty = true;

	private static bool _sessionStarted;

	private static bool _sessionFinished;

	private static bool _sessionSettled;

	private static bool _lockedForVisit;

	private static readonly List<Profile> _guests = new List<Profile>();

	private static readonly HashSet<string> _giftEligibleIds = new HashSet<string>(StringComparer.Ordinal);

	private static readonly List<GameItem> _consumedItems = new List<GameItem>();

	private static readonly List<SalonTopicDef> _topics = new List<SalonTopicDef>();

	private static readonly HashSet<string> _initiatedIds = new HashSet<string>(StringComparer.Ordinal);

	private static readonly HashSet<string> _spokenIds = new HashSet<string>(StringComparer.Ordinal);

	private static int _topicIndex;

	private static int _topicSuccesses;

	private static int _eligibleTopicCount;

	private static int _autoTopicPoints;

	private static int _menuPoints;

	private static int _guestCount;

	private static SalonTopicDef _currentTopic;

	private static SalonDialogueSelection _currentDialogue;

	private static TalkPhase _phase;

	private static bool _topicShown;

	private static readonly HashSet<string> _giftMealCache = new HashSet<string>(StringComparer.Ordinal);

	private static readonly HashSet<string> _giftNonMealCache = new HashSet<string>(StringComparer.Ordinal);

	private static string _resultTierKey = "salon.summary.tier_poor";

	private static int _resultRaw;

	private static int _resultFinal;

	private static int _resultPreference;

	private static int _resultTopics;

	private static int _resultAuto;

	private static int _resultPerfumeInfluence;

	private static int _resultPerfumeBonus;

	private static bool _resultEarly;

	private static int _resultPointsPerGuest;

	private static int _resultPointsTotal;

	private static int _resultFavor;

	private static int _resultReroll;

	private static int _resultChoice;

	private static readonly List<string> _resultGiftLines = new List<string>();

	internal static int TraitRerollTokens => _traitRerollTokens;

	internal static int TraitChoiceTokens => _traitChoiceTokens;

	internal static bool CommissionLocked => _lockedForVisit && IsCurrentRoom();

	internal static string ArchiveSummary()
	{
		string status = WeeklyAvailable() ? L10n.T("salon.archive.ready") : L10n.F("salon.archive.cooldown", NextSalonDay());
		return L10n.F("ui.archive.salon", status, _traitRerollTokens, _traitChoiceTokens);
	}

	internal static void LoadState()
	{
		_stateLoaded = true;
		ResetSessionFields();
		_lastSalonDay = -1;
		_traitRerollTokens = 0;
		_traitChoiceTokens = 0;
		try
		{
			string raw = ModHelper.GetModData(Const.ModId, StateKey);
			if (!string.IsNullOrEmpty(raw))
			{
				JObject root = JObject.Parse(raw);
				_lastSalonDay = root.Value<int?>("lastSalonDay") ?? -1;
				_traitRerollTokens = Math.Max(0, root.Value<int?>("traitRerollTokens") ?? 0);
				_traitChoiceTokens = Math.Max(0, root.Value<int?>("traitChoiceTokens") ?? 0);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取沙龙状态失败：" + ex.Message);
		}
	}

	internal static void ResetAll()
	{
		_stateLoaded = true;
		ResetSessionFields();
		_lastSalonDay = -1;
		_traitRerollTokens = 0;
		_traitChoiceTokens = 0;
		SaveState();
	}

	private static void SaveState()
	{
		try
		{
			JObject root = new JObject
			{
				["lastSalonDay"] = _lastSalonDay,
				["traitRerollTokens"] = _traitRerollTokens,
				["traitChoiceTokens"] = _traitChoiceTokens
			};
			ModHelper.SetModData(Const.ModId, StateKey, root.ToString());
		}
		catch (Exception ex)
		{
			Log.Warn("保存沙龙状态失败：" + ex.Message);
		}
	}

	internal static int AddTraitChoiceTokens(int amount)
	{
		if (!_stateLoaded)
		{
			LoadState();
		}
		if (amount != 0)
		{
			_traitChoiceTokens = Math.Max(0, _traitChoiceTokens + amount);
			SaveState();
		}
		return _traitChoiceTokens;
	}

	/// <summary>第一日是周一；按 (day - 1) / 7 划分周一到周日的自然周。</summary>
	private static int WeekOfDay(int day)
	{
		return (day <= 0) ? 0 : (day - 1) / DaysPerWeek;
	}

	private static bool WeeklyAvailable()
	{
		if (_lastSalonDay < 0)
		{
			return true;
		}
		return WeekOfDay(Registry.Day()) > WeekOfDay(_lastSalonDay);
	}

	private static int NextSalonDay()
	{
		if (_lastSalonDay < 0)
		{
			return Registry.Day();
		}
		return (WeekOfDay(_lastSalonDay) + 1) * DaysPerWeek + 1;
	}

	private static bool IsCurrentRoom()
	{
		try
		{
			return MapUIManager.Instance != null && MapUIManager.Instance.Current != null && string.Equals(MapUIManager.Instance.Current.Id, RoomId, StringComparison.Ordinal);
		}
		catch
		{
			return false;
		}
	}

	internal static void OnRoomArrive()
	{
		ResetSessionFields();
		_inRoom = true;
		_panelDirty = true;
		_panelWindow = null;
	}

	internal static void OnRoomLeave()
	{
		try
		{
			if (_sessionStarted && !_sessionSettled)
			{
				_sessionFinished = true;
				_phase = TalkPhase.None;
				CancelDialogue();
				Settle(early: true);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("离开会客室结算沙龙失败：" + ex.Message);
		}
		finally
		{
			CancelDialogue();
			DestroyConsumedItems();
			ClosePendingBellConfirm();
			ResetSessionFields();
			_panelWindow = null;
			_inRoom = false;
		}
	}

	private static void ClosePendingBellConfirm()
	{
		SalonUI.CloseWindow(ConfirmWindowId);
	}

	private static void ResetSessionFields()
	{
		_sessionStarted = false;
		_sessionFinished = false;
		_sessionSettled = false;
		_lockedForVisit = false;
		_guests.Clear();
		_giftEligibleIds.Clear();
		_consumedItems.Clear();
		_topics.Clear();
		_initiatedIds.Clear();
		_spokenIds.Clear();
		_topicIndex = 0;
		_topicSuccesses = 0;
		_eligibleTopicCount = 0;
		_autoTopicPoints = 0;
		_menuPoints = 0;
		_guestCount = 0;
		_currentTopic = null;
		_currentDialogue = null;
		_phase = TalkPhase.None;
		_topicShown = false;
		_panelDirty = true;
	}

	private static void ResetResultFields()
	{
		_resultTierKey = "salon.summary.tier_poor";
		_resultRaw = 0;
		_resultFinal = 0;
		_resultPreference = 0;
		_resultTopics = 0;
		_resultAuto = 0;
		_resultPerfumeInfluence = 0;
		_resultPerfumeBonus = 0;
		_resultEarly = false;
		_resultPointsPerGuest = 0;
		_resultPointsTotal = 0;
		_resultFavor = 0;
		_resultReroll = 0;
		_resultChoice = 0;
		_resultGiftLines.Clear();
	}

	internal static void BuildRoomPanel(CustomUIBuilder builder)
	{
		if (builder == null)
		{
			return;
		}
		_panelWindow = builder.Handle;
		builder.AddSeparator(null, 4);
		builder.AddHeader(L10n.T("salon.panel.title"));
		builder.AddLabel("", "salon_week");
		builder.AddLabel("", "salon_guests");
		builder.AddLabel("", "salon_menu");
		builder.AddLabel(L10n.T("salon.panel.bell_hint"), "salon_bell_hint");
		builder.AddButton(L10n.T("salon.panel.bell"), OnBellPressed, "salon_bell");
		builder.AddLabel("", "salon_phase");
		builder.AddLabel("", "salon_topic");
		builder.AddLabel("", "salon_topic_hint");
		builder.AddButton(L10n.T("salon.panel.next"), OnNextPressed, "salon_next");
		_panelDirty = true;
		RefreshPanel();
	}

	internal static void TickRoom()
	{
		if (!_inRoom)
		{
			return;
		}
		if (_panelWindow == null || !_panelWindow.IsAlive)
		{
			return;
		}
		if (!_panelDirty)
		{
			return;
		}
		_panelDirty = false;
		RefreshPanel();
	}

	internal static void MarkDirty()
	{
		_panelDirty = true;
	}

	internal static void OnTableItemAdded(GameItem item)
	{
		_panelDirty = true;
		try
		{
			if (!_sessionStarted || _sessionFinished || _sessionSettled || _currentTopic == null || _topicShown)
			{
				return;
			}
			if (_phase != TalkPhase.PreDialogue && _phase != TalkPhase.Waiting)
			{
				return;
			}
			if (item == null || !GeneralHelper.IsItemOwned(item))
			{
				return;
			}
			if (!_currentTopic.MatchesItem(item))
			{
				Log.Msg("沙龙出示未匹配：" + _currentTopic.Id + " ← " + item.identifier + "，纯度 " + SalonRules.GetEffectivePurity(item).ToString("0.##", CultureInfo.InvariantCulture) + "，类型 " + string.Join("/", item.GetGameItemType()));
				return;
			}
			if (_phase == TalkPhase.PreDialogue)
			{
				CancelDialogue();
			}
			ShowTopicSuccess();
		}
		catch (Exception ex)
		{
			Log.Warn("沙龙话题物品检测失败：" + ex.Message);
		}
	}

	internal static void OnTableItemRemoved(GameItem item)
	{
		_panelDirty = true;
	}

	private static List<GameItem> GetTableItems()
	{
		List<GameItem> result = new List<GameItem>();
		try
		{
			EmporiumEntry emporium = EmporiumEntry.Instance;
			if (emporium != null && emporium.frontInvinvElement != null && emporium.frontInvinvElement.childItems != null)
			{
				result.AddRange(emporium.frontInvinvElement.childItems);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取会客室桌面失败：" + ex.Message);
		}
		return result;
	}

	private static SalonMenuEvaluation EvaluateCurrentMenu()
	{
		return SalonRules.EvaluateMenu(NightOuting.ArrivedAt(RoomId), GetTableItems());
	}

	private static void RefreshPanel()
	{
		if (_panelWindow == null || !_panelWindow.IsAlive)
		{
			return;
		}
		try
		{
			if (_sessionStarted)
			{
				SetLabel("salon_week", "");
				SetLabel("salon_guests", "");
				SetLabel("salon_menu", "");
				SetLabel("salon_bell_hint", "");
				SetButton("salon_bell", visible: false, interactable: false);
				SetLabel("salon_phase", "");
				SetLabel("salon_topic", "");
				SetLabel("salon_topic_hint", "");
				SetButton("salon_next", visible: false, interactable: false);
				if (_sessionFinished)
				{
					SetLabel("salon_phase", L10n.T("salon.panel.finished"));
					SetLabel("salon_topic_hint", L10n.T("salon.panel.locked"));
				}
				else
				{
					SetLabel("salon_phase", L10n.F("salon.panel.active", _topicSuccesses, _guestCount));
					if (_currentTopic != null)
					{
						SetLabel("salon_topic", L10n.F("salon.panel.topic", L10n.T(_currentTopic.NameKey)));
						string hint = L10n.T(_currentTopic.HintKey);
						string tail = (_phase == TalkPhase.PostDialogue || _phase == TalkPhase.FailureDialogue) ? L10n.T("salon.panel.reacting") : L10n.T("salon.panel.waiting");
						SetLabel("salon_topic_hint", hint + "\n" + tail);
					}
					else
					{
						SetLabel("salon_topic_hint", L10n.T("salon.panel.no_topic"));
					}
					bool canSkip = _phase == TalkPhase.PreDialogue || _phase == TalkPhase.Waiting;
					SetButton("salon_next", visible: canSkip, interactable: canSkip);
				}
			}
			else
			{
				List<Profile> guests = NightOuting.ArrivedAt(RoomId);
				SalonMenuEvaluation evaluation = SalonRules.EvaluateMenu(guests, GetTableItems());
				int count = evaluation.Guests.Count;
				if (WeeklyAvailable())
				{
					SetLabel("salon_week", L10n.T("salon.panel.weekly_ready"));
				}
				else
				{
					int nextDay = NextSalonDay();
					int daysLeft = Math.Max(0, nextDay - Registry.Day());
					SetLabel("salon_week", L10n.F("salon.panel.weekly_cooldown", nextDay, daysLeft));
				}
				if (guests.Count == 0)
				{
					SetLabel("salon_guests", L10n.T("salon.panel.no_guests"));
					SetLabel("salon_menu", "");
				}
				else
				{
					List<string> names = new List<string>();
					foreach (Profile guest in guests)
					{
						names.Add(guest.displayName);
					}
					SetLabel("salon_guests", L10n.F("salon.panel.guests", string.Join("、", names), count));
					SetLabel("salon_menu", L10n.F("salon.panel.menu", evaluation.Total, count * 2, evaluation.Food, count, evaluation.Drink, count));
				}
				SetLabel("salon_bell_hint", L10n.T("salon.panel.bell_hint"));
				SetLabel("salon_phase", "");
				SetLabel("salon_topic", "");
				SetLabel("salon_topic_hint", "");
				bool canStart = WeeklyAvailable() && evaluation.MeetsCounts && IsCurrentRoom();
				SetButton("salon_bell", visible: true, interactable: canStart);
				SetButton("salon_next", visible: false, interactable: false);
			}
			CustomUIBuilder.RebuildLayout(_panelWindow.ContentRoot);
			WindowFit.FitHeight(_panelWindow);
		}
		catch (Exception ex)
		{
			Log.Warn("刷新沙龙面板失败：" + ex.Message);
		}
	}

	private static void SetLabel(string id, string text)
	{
		CustomUIElement element = _panelWindow?.Get(id);
		if (element == null)
		{
			return;
		}
		element.SetText(text ?? "");
		element.SetVisible(!string.IsNullOrEmpty(text));
	}

	private static void SetButton(string id, bool visible, bool interactable)
	{
		CustomUIElement element = _panelWindow?.Get(id);
		if (element == null)
		{
			return;
		}
		element.SetVisible(visible);
		element.SetInteractable(interactable);
	}

	private static bool DialogueBusy()
	{
		try
		{
			if (CommissionDialoguePanel.IsActive)
			{
				return true;
			}
			DialogUIManager dialog = DialogUIManager.Instance;
			return dialog != null && dialog.currentDialog != null;
		}
		catch
		{
			return true;
		}
	}

	private static void OnBellPressed()
	{
		try
		{
			if (!_inRoom || _sessionStarted || _sessionSettled || !IsCurrentRoom())
			{
				return;
			}
			if (!WeeklyAvailable())
			{
				SalonUI.Notify(L10n.T("salon.confirm.cooldown"));
				return;
			}
			if (DialogueBusy())
			{
				SalonUI.Notify(L10n.T("salon.confirm.busy"));
				return;
			}
			SalonMenuEvaluation evaluation = EvaluateCurrentMenu();
			if (evaluation.Guests.Count == 0)
			{
				SalonUI.Notify(L10n.T("salon.confirm.no_guests"));
				return;
			}
			if (!evaluation.HasEnoughGuests)
			{
				SalonUI.Notify(L10n.T("salon.confirm.not_enough_guests"));
				return;
			}
			if (!evaluation.MeetsCounts)
			{
				SalonUI.Notify(L10n.T("salon.confirm.quantity_failed"));
				return;
			}
			string message = evaluation.Unmet.Count > 0
				? L10n.F("salon.confirm.unmet", evaluation.UnmetNames())
				: L10n.T("salon.confirm.all_met");
			SalonUI.Confirm(ConfirmWindowId, L10n.T("salon.confirm.title"), message, L10n.T("salon.confirm.yes"), L10n.T("salon.confirm.no"), OnBellConfirmed);
		}
		catch (Exception ex)
		{
			Log.Warn("摇铃失败：" + ex.Message);
		}
	}

	private static void OnBellConfirmed()
	{
		try
		{
			if (!TryStartSalon())
			{
				return;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("开始沙龙失败：" + ex.Message);
			SalonUI.Notify("沙龙开始失败，请查看日志。");
		}
	}

	private static bool TryStartSalon()
	{
		if (!_inRoom || !IsCurrentRoom() || _sessionStarted || _sessionSettled)
		{
			return false;
		}
		if (!WeeklyAvailable())
		{
			SalonUI.Notify(L10n.T("salon.confirm.cooldown"));
			return false;
		}
		if (DialogueBusy())
		{
			SalonUI.Notify(L10n.T("salon.confirm.busy"));
			return false;
		}
		SalonMenuEvaluation evaluation = EvaluateCurrentMenu();
		if (evaluation.Guests.Count == 0)
		{
			SalonUI.Notify(L10n.T("salon.confirm.no_guests"));
			return false;
		}
		if (!evaluation.HasEnoughGuests)
		{
			SalonUI.Notify(L10n.T("salon.confirm.not_enough_guests"));
			return false;
		}
		if (!evaluation.MeetsCounts)
		{
			SalonUI.Notify(L10n.T("salon.confirm.quantity_failed"));
			_panelDirty = true;
			return false;
		}
		ResetResultFields();
		_sessionStarted = true;
		_sessionFinished = false;
		_sessionSettled = false;
		_lockedForVisit = true;
		_guests.Clear();
		_giftEligibleIds.Clear();
		foreach (Profile guest in evaluation.Guests)
		{
			_guests.Add(guest);
			if (guest.favor > 50f)
			{
				_giftEligibleIds.Add(guest.id ?? "");
			}
		}
		_guestCount = _guests.Count;
		_menuPoints = evaluation.PreferencePoints;
		_consumedItems.Clear();
		foreach (GameItem item in evaluation.Items)
		{
			_consumedItems.Add(item);
			try
			{
				GeneralHelper.SetItemOwned(item, false);
			}
			catch (Exception ex)
			{
				Log.Warn("标记沙龙餐食失败：" + ex.Message);
			}
		}
		_lastSalonDay = Registry.Day();
		SaveState();
		try
		{
			Notebook.RefreshBook();
		}
		catch (Exception ex)
		{
			Log.Warn("刷新沙龙档案簿失败：" + ex.Message);
		}
		BuildTopicSequence();
		_initiatedIds.Clear();
		_spokenIds.Clear();
		_topicIndex = 0;
		_topicSuccesses = 0;
		_currentTopic = null;
		_currentDialogue = null;
		_phase = TalkPhase.None;
		_topicShown = false;
		_panelDirty = true;
		Log.Msg("沙龙开始：" + _guestCount + " 位宾客，" + _consumedItems.Count + " 组餐食，偏好分 " + _menuPoints + "，话题池 " + _eligibleTopicCount + "，补偿分 " + _autoTopicPoints + "，可用话题 " + _topics.Count);
		if (_topics.Count == 0)
		{
			FinishTalk();
		}
		else
		{
			BeginTopic();
		}
		return true;
	}

	private static void BuildTopicSequence()
	{
		_topics.Clear();
		List<SalonTopicDef> eligible = new List<SalonTopicDef>();
		SalonRules.EnsureLoaded();
		foreach (SalonTopicDef topic in SalonRules.Topics)
		{
			if (topic == null)
			{
				continue;
			}
			foreach (Profile guest in _guests)
			{
				if (topic.CanInitiate(guest))
				{
					eligible.Add(topic);
					break;
				}
			}
		}
		_eligibleTopicCount = eligible.Count;
		_autoTopicPoints = Math.Max(0, _guestCount - _eligibleTopicCount);
		for (int i = eligible.Count - 1; i > 0; i--)
		{
			int j = RNG.GetRandomInt(0, i);
			SalonTopicDef tmp = eligible[i];
			eligible[i] = eligible[j];
			eligible[j] = tmp;
		}
		int take = Math.Min(eligible.Count, _guestCount + 1);
		for (int i = 0; i < take; i++)
		{
			_topics.Add(eligible[i]);
		}
	}

	private static void BeginTopic()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled)
		{
			return;
		}
		if (_topicIndex >= _topics.Count)
		{
			FinishTalk();
			return;
		}
		_currentTopic = _topics[_topicIndex];
		_topicShown = false;
		_phase = TalkPhase.None;
		_currentDialogue = null;
		_panelDirty = true;
		SalonTopicDialogues dialogues = SalonDialogueLibrary.Get(_currentTopic.Id);
		_currentDialogue = SalonDialoguePicker.Pick(_currentTopic, _guests, _initiatedIds, _spokenIds, dialogues);
		if (_currentDialogue == null)
		{
			Log.Warn("沙龙话题无法选出谈话：" + _currentTopic.Id);
			AdvanceAfterTopic();
			return;
		}
		if (!string.IsNullOrEmpty(_currentDialogue.Initiator.id) && !_initiatedIds.Contains(_currentDialogue.Initiator.id))
		{
			_initiatedIds.Add(_currentDialogue.Initiator.id);
		}
		if (!string.IsNullOrEmpty(_currentDialogue.Initiator.id))
		{
			_spokenIds.Add(_currentDialogue.Initiator.id);
		}
		if (!string.IsNullOrEmpty(_currentDialogue.Passive.id))
		{
			_spokenIds.Add(_currentDialogue.Passive.id);
		}
		Log.Msg("沙龙话题：" + _currentTopic.Id + "，发起人：" + (_currentDialogue.Initiator.displayName ?? "") + "，被动方：" + (_currentDialogue.Passive.displayName ?? "") + "，分支：" + _currentDialogue.BranchLabel);
		ShowPreDialogue();
	}

	private static void ShowPreDialogue()
	{
		if (_currentTopic == null || _sessionFinished || _currentDialogue == null)
		{
			_panelDirty = true;
			return;
		}
		List<CommissionDialoguePage> pages = BuildTopicPages(_currentDialogue, SalonDialogueStages.Initiate);
		bool shown = pages.Count > 0 && CommissionDialoguePanel.Show(pages, OnPreDialogueDone, recordHistory: false, RoomContextCheck);
		if (shown)
		{
			_phase = TalkPhase.PreDialogue;
		}
		else
		{
			_phase = TalkPhase.Waiting;
		}
		_panelDirty = true;
	}

	private static List<CommissionDialoguePage> BuildTopicPages(SalonDialogueSelection selection, string stage)
	{
		List<CommissionDialoguePage> pages = new List<CommissionDialoguePage>();
		if (selection == null)
		{
			return pages;
		}
		List<SalonDialogueLine> lines = selection.GetStage(stage);
		if (lines == null)
		{
			return pages;
		}
		foreach (SalonDialogueLine line in lines)
		{
			if (line == null || string.IsNullOrEmpty(line.TextKey))
			{
				continue;
			}
			bool passive = string.Equals(line.Speaker, SalonDialogueRoles.Passive, StringComparison.OrdinalIgnoreCase);
			Profile speaker = passive ? selection.Passive : selection.Initiator;
			if (speaker == null)
			{
				continue;
			}
			string text = L10n.T(line.TextKey);
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			pages.Add(new CommissionDialoguePage
			{
				Speaker = "guest",
				SpeakerName = speaker.displayName,
				Text = text,
				Profile = speaker
			});
		}
		return pages;
	}

	private static bool RoomContextCheck()
	{
		return _inRoom && _sessionStarted && !_sessionFinished && IsCurrentRoom();
	}

	private static void OnPreDialogueDone()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled || _currentTopic == null || _phase != TalkPhase.PreDialogue)
		{
			return;
		}
		_phase = TalkPhase.Waiting;
		_panelDirty = true;
	}

	private static void ShowTopicSuccess()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled || _currentTopic == null)
		{
			return;
		}
		if (_topicShown)
		{
			return;
		}
		_topicShown = true;
		_phase = TalkPhase.PostDialogue;
		_topicSuccesses++;
		_panelDirty = true;
		List<CommissionDialoguePage> pages = BuildTopicPages(_currentDialogue, SalonDialogueStages.Success);
		bool shown = pages.Count > 0 && CommissionDialoguePanel.Show(pages, OnPostDialogueDone, recordHistory: false, RoomContextCheck);
		if (!shown)
		{
			OnPostDialogueDone();
		}
	}

	private static void OnPostDialogueDone()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled || _currentTopic == null || _phase != TalkPhase.PostDialogue)
		{
			return;
		}
		_phase = TalkPhase.None;
		AdvanceAfterTopic();
	}

	private static void ShowTopicFailure()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled || _currentTopic == null)
		{
			return;
		}
		if (_currentDialogue == null)
		{
			OnFailureDialogueDone();
			return;
		}
		_phase = TalkPhase.FailureDialogue;
		_panelDirty = true;
		List<CommissionDialoguePage> pages = BuildTopicPages(_currentDialogue, SalonDialogueStages.Failure);
		bool shown = pages.Count > 0 && CommissionDialoguePanel.Show(pages, OnFailureDialogueDone, recordHistory: false, RoomContextCheck);
		if (!shown)
		{
			OnFailureDialogueDone();
		}
	}

	private static void OnFailureDialogueDone()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled || _currentTopic == null || _phase != TalkPhase.FailureDialogue)
		{
			return;
		}
		_phase = TalkPhase.None;
		AdvanceAfterTopic();
	}

	private static void AdvanceAfterTopic()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled)
		{
			return;
		}
		if (_topicSuccesses >= _guestCount || _topicIndex + 1 >= _topics.Count)
		{
			FinishTalk();
			return;
		}
		_topicIndex++;
		_currentTopic = null;
		_currentDialogue = null;
		BeginTopic();
	}

	private static void OnNextPressed()
	{
		if (!_sessionStarted || _sessionFinished || _sessionSettled)
		{
			return;
		}
		if (_phase != TalkPhase.PreDialogue && _phase != TalkPhase.Waiting)
		{
			return;
		}
		_phase = TalkPhase.None;
		CancelDialogue();
		ShowTopicFailure();
	}

	private static void CancelDialogue()
	{
		try
		{
			if (CommissionDialoguePanel.IsActive)
			{
				CommissionDialoguePanel.CancelCurrent();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("取消沙龙对话失败：" + ex.Message);
		}
	}

	private static void FinishTalk()
	{
		if (_sessionFinished)
		{
			return;
		}
		_sessionFinished = true;
		_phase = TalkPhase.None;
		_currentTopic = null;
		_currentDialogue = null;
		CancelDialogue();
		Settle(early: false);
		_panelDirty = true;
	}

	private static void Settle(bool early)
	{
		if (_sessionSettled || !_sessionStarted)
		{
			return;
		}
		int raw = _menuPoints + _topicSuccesses + _autoTopicPoints;
		int final = _guestCount > 0 ? raw / _guestCount : 0;
		int perfumeInfluence = OutingPerfume.ActiveInfluence;
		int perfumeBonus = 0;
		if (perfumeInfluence == OutingPerfume.Neuroactive)
		{
			if (RNG.Roll(50))
			{
				perfumeBonus = 1;
			}
		}
		else if (perfumeInfluence == OutingPerfume.Pheromone)
		{
			perfumeBonus = 1;
		}
		final += perfumeBonus;
		string tierKey;
		if (final <= 0)
		{
			tierKey = "salon.summary.tier_poor";
		}
		else if (final >= 3)
		{
			tierKey = "salon.summary.tier_lively";
		}
		else
		{
			tierKey = "salon.summary.tier_quiet";
		}
		int pointsPerGuest = final <= 0 ? 1 : ((final >= 3) ? 3 : 2);
		int favorGain = final <= 0 ? 0 : ((final >= 3) ? 5 : 3);
		int reroll = (final == 1 || final == 2) ? _guestCount : 0;
		int choice = final >= 3 ? _guestCount : 0;
		_resultTierKey = tierKey;
		_resultRaw = raw;
		_resultFinal = final;
		_resultPreference = _menuPoints;
		_resultTopics = _topicSuccesses;
		_resultAuto = _autoTopicPoints;
		_resultPerfumeInfluence = perfumeInfluence;
		_resultPerfumeBonus = perfumeBonus;
		_resultEarly = early;
		_resultPointsPerGuest = pointsPerGuest;
		_resultPointsTotal = pointsPerGuest * _guestCount;
		_resultFavor = favorGain;
		_resultReroll = reroll;
		_resultChoice = choice;
		_resultGiftLines.Clear();
		foreach (Profile guest in _guests)
		{
			if (guest == null)
			{
				continue;
			}
			try
			{
				guest.salonTraitPoints = Math.Max(0, guest.salonTraitPoints + pointsPerGuest);
				if (favorGain > 0)
				{
					guest.favor = Mathf.Clamp(guest.favor + (float)favorGain, 0f, 100f);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("发放沙龙奖励失败：" + ex.Message);
			}
		}
		_traitRerollTokens += reroll;
		_traitChoiceTokens += choice;
		_traitRerollTokens = Math.Max(0, _traitRerollTokens);
		_traitChoiceTokens = Math.Max(0, _traitChoiceTokens);
		try
		{
			GiveGifts();
		}
		catch (Exception ex)
		{
			Log.Warn("发放沙龙礼物失败：" + ex.Message);
		}
		_sessionSettled = true;
		Registry.SaveMain();
		SaveState();
		try
		{
			Notebook.RefreshBook();
		}
		catch (Exception ex)
		{
			Log.Warn("刷新沙龙结算档案簿失败：" + ex.Message);
		}
		Log.Msg("沙龙结算：" + L10n.T(tierKey) + "，总分 " + raw + "/" + _guestCount + " → " + final + "，特质点 " + _resultPointsTotal + "，好感 +" + favorGain + "，重掷 " + reroll + "，选择 " + choice + "，礼物 " + _resultGiftLines.Count + " 组" + (early ? "（中途离场）" : ""));
		if (perfumeInfluence != OutingPerfume.None)
		{
			Log.Msg("沙龙香水评分：状态 " + perfumeInfluence + "，加成 +" + perfumeBonus);
		}
		ShowSummary();
	}

	private static void GiveGifts()
	{
		foreach (Profile guest in _guests)
		{
			if (guest == null || !_giftEligibleIds.Contains(guest.id ?? ""))
			{
				continue;
			}
			List<GiftItemSpec> candidates = GetMealGiftCandidates(guest);
			if (candidates.Count == 0)
			{
				continue;
			}
			Dictionary<string, int> gifts = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = 0; i < 2; i++)
			{
				GiftItemSpec spec = candidates[RNG.GetRandomInt(0, candidates.Count - 1)];
				GameItem item = null;
				try
				{
					item = GiftPlanner.Create(spec);
				}
				catch (Exception ex)
				{
					Log.Warn("生成沙龙礼物失败：" + ex.Message);
				}
				if (item == null)
				{
					continue;
				}
				GeneralHelper.SetItemOwned(item, true);
				string itemName = string.IsNullOrEmpty(item.name) ? spec.Id : item.name;
				gifts.TryGetValue(itemName, out int amount);
				gifts[itemName] = amount + 1;
				DeliverGift(item);
			}
			if (gifts.Count == 0)
			{
				continue;
			}
			List<string> names = new List<string>();
			foreach (KeyValuePair<string, int> gift in gifts)
			{
				names.Add(gift.Key + "×" + gift.Value);
			}
			_resultGiftLines.Add(L10n.F("salon.summary.gift_pair", guest.displayName, string.Join("、", names)));
		}
	}

	private static List<GiftItemSpec> GetMealGiftCandidates(Profile guest)
	{
		return FilterMealGifts(GiftPlanner.SalonCandidates(guest));
	}

	private static List<GiftItemSpec> FilterMealGifts(List<GiftItemSpec> specs)
	{
		List<GiftItemSpec> result = new List<GiftItemSpec>();
		if (specs == null)
		{
			return result;
		}
		foreach (GiftItemSpec spec in specs)
		{
			if (spec == null || string.IsNullOrEmpty(spec.Id))
			{
				continue;
			}
			bool meal;
			if (_giftMealCache.Contains(spec.Id))
			{
				meal = true;
			}
			else if (_giftNonMealCache.Contains(spec.Id))
			{
				meal = false;
			}
			else
			{
				meal = false;
				GameItem probe = null;
				try
				{
					probe = GiftPlanner.Create(spec);
					meal = probe != null && SalonRules.IsMeal(probe);
				}
				catch
				{
				}
				finally
				{
					try
					{
						probe?.Destroy();
					}
					catch
					{
					}
				}
				if (meal)
				{
					_giftMealCache.Add(spec.Id);
				}
				else
				{
					_giftNonMealCache.Add(spec.Id);
				}
			}
			if (meal)
			{
				result.Add(spec);
			}
		}
		return result;
	}

	private static void DeliverGift(GameItem item)
	{
		try
		{
			EmporiumEntry emporium = EmporiumEntry.Instance;
			if (emporium != null && item != null)
			{
				int remaining = item.unitCount;
				if (emporium.invElement != null)
				{
					remaining = GraphUtils.TryAcceptAll(emporium.invElement, item);
				}
				if (remaining > 0 && emporium.backInvinvElement != null)
				{
					remaining = GraphUtils.TryAcceptAll(emporium.backInvinvElement, item);
				}
				if (remaining > 0)
				{
					Drop.IntoStoreOrDiscard(item, "沙龙礼物");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("发放沙龙礼物失败：" + ex.Message);
		}
	}

	private static void ShowSummary()
	{
		try
		{
			CustomUIManager manager = CustomUIManager.Instance;
			if (manager == null)
			{
				return;
			}
			CustomUIBuilder builder = manager.CreateWindow(SummaryWindowId, L10n.T("salon.summary.title"), "meta").SetCloseOnEscape();
			builder.SetSize(660f, 500f);
			builder.AddLabel(L10n.F("salon.summary.result", L10n.T(_resultTierKey)));
			builder.AddLabel(L10n.F("salon.summary.detail", _resultRaw, _guestCount, _resultFinal));
			if (_resultPerfumeInfluence != 0)
			{
				builder.AddLabel(L10n.F("salon.summary.perfume_bonus", _resultPerfumeBonus));
			}
			builder.AddLabel(L10n.F("salon.summary.parts", _resultPreference, _resultTopics, _resultAuto));
			if (_resultEarly)
			{
				builder.AddLabel(L10n.T("salon.summary.early"));
			}
			if (_guests.Count > 0)
			{
				List<string> names = new List<string>();
				foreach (Profile guest in _guests)
				{
					if (guest != null)
					{
						names.Add(guest.displayName);
					}
				}
				builder.AddLabel(L10n.F("salon.summary.guests", string.Join("、", names)));
			}
			builder.AddLabel(L10n.F("salon.summary.points", _resultPointsPerGuest, _resultPointsTotal));
			builder.AddLabel(L10n.F("salon.summary.favor", _resultFavor));
			builder.AddLabel(L10n.F("salon.summary.tokens", _resultReroll, _resultChoice));
			if (_resultGiftLines.Count > 0)
			{
				foreach (string line in _resultGiftLines)
				{
					builder.AddLabel(line);
				}
			}
			else
			{
				builder.AddLabel(L10n.T("salon.summary.no_gifts"));
			}
			builder.AddButton(L10n.T("salon.summary.close"), delegate
			{
				SalonUI.CloseWindow(SummaryWindowId);
			});
			builder.Show();
		}
		catch (Exception ex)
		{
			Log.Warn("打开沙龙结算窗口失败：" + ex.Message);
		}
	}

	private static void DestroyConsumedItems()
	{
		foreach (GameItem item in _consumedItems)
		{
			if (item == null)
			{
				continue;
			}
			try
			{
				item.Destroy();
			}
			catch
			{
			}
		}
		_consumedItems.Clear();
	}

	internal static bool TrySpendTraitPoint(Profile profile, NightTraitSource source)
	{
		if (!NightTraits.TrySpendSalonTraitPoint(profile, source))
		{
			return false;
		}
		return true;
	}

	internal static bool TryRerollTrait(Profile profile, NightTraitSource source)
	{
		if (_traitRerollTokens <= 0)
		{
			return false;
		}
		if (!NightTraits.TryRerollSalonTrait(profile, source))
		{
			return false;
		}
		_traitRerollTokens--;
		SaveState();
		Notebook.RefreshBook();
		return true;
	}

	internal static bool TryChooseTrait(Profile profile, NightTraitSource source, string newId)
	{
		if (_traitChoiceTokens <= 0)
		{
			return false;
		}
		if (!NightTraits.TryChooseSalonTrait(profile, source, newId))
		{
			return false;
		}
		_traitChoiceTokens--;
		SaveState();
		Notebook.RefreshBook();
		return true;
	}
}
