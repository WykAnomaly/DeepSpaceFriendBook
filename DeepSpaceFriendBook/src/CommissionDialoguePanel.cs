using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSpaceFriendBook;

/// <summary>
/// 委托面谈的独立展示层。它克隆原版 DialogUIManager 的气泡、名字牌和打字机组件，
/// 自己推进对话；不创建 StoreClientInstance，不写 PlayerStore.currentClientInstance，
/// 也不移动原版对话气泡对象。
/// 实现思路参考 Fallen Heiress（Eleanor）的 HomeBubble/HomeSpeechPanel，代码独立实现。
/// </summary>
internal sealed class CommissionDialoguePanel : MonoBehaviour
{
	private static CommissionDialoguePanel _instance;

	private DialogUIManager _manager;

	private TextBubble _clientBubble;

	private TextBubble _playerBubble;

	private GameObject _nameObject;

	private RectTransform _clientRect;

	private RectTransform _nameRect;

	private RectTransform _playerRect;

	private TextMeshProUGUI _nameText;

	private Image _nameImage;

	private Vector3 _clientDefaultLocal;

	private Vector3 _nameDefaultLocal;

	private Vector3 _playerDefaultLocal;

	private List<CommissionDialoguePage> _pages;

	private int _pageIndex;

	private Action _onDone;

	private bool _active;

	private bool _hidden;

	private bool _recordHistory;

	private Func<bool> _contextCheck;

	private AfterhourLocation _mapLocation;

	private bool _showPlayer;

	private float _autoAdvanceAt;

	private bool _autoArmed;

	private Profile _currentProfile;

	private string _portraitId = "";

	private Transform _cachedPortrait;

	private float _nextPortraitLookup;

	internal static bool IsActive => _instance != null && _instance._active;

	internal static void Install()
	{
		if (_instance != null)
		{
			return;
		}
		try
		{
			GameObject obj = new GameObject("dsfb_commission_dialogue_panel");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<CommissionDialoguePanel>();
		}
		catch (Exception ex)
		{
			Log.Warn("创建面谈对话面板失败：" + ex.Message);
		}
	}

	internal static bool Show(List<CommissionDialoguePage> pages, Action onDone, bool recordHistory = true, Func<bool> contextCheck = null)
	{
		if (pages == null || pages.Count == 0)
		{
			return false;
		}
		Install();
		if (_instance == null)
		{
			return false;
		}
		return _instance.Begin(pages, onDone, recordHistory, contextCheck);
	}

	internal static void CancelCurrent()
	{
		if (_instance != null)
		{
			try
			{
				_instance.Cleanup();
			}
			catch (Exception ex)
			{
				Log.Warn("取消面谈对话失败：" + ex.Message);
			}
		}
	}

	private void Awake()
	{
		if (_instance == null)
		{
			_instance = this;
		}
	}

	private bool Begin(List<CommissionDialoguePage> pages, Action onDone, bool recordHistory, Func<bool> contextCheck)
	{
		try
		{
			DialogUIManager dialog = DialogUIManager.Instance;
			if (_active || dialog == null || dialog.currentDialog != null)
			{
				return false;
			}
			if (!CreateClones(dialog))
			{
				return false;
			}
			_manager = dialog;
			_pages = pages;
			_pageIndex = 0;
			_onDone = onDone;
			_recordHistory = recordHistory;
			_contextCheck = contextCheck;
			_mapLocation = MapUIManager.Instance != null ? MapUIManager.Instance.Current : null;
			_active = true;
			_hidden = false;
			ShowPage(0);
			return true;
		}
		catch (Exception ex)
		{
			Log.Error("打开委托面谈面板失败", ex);
			Cleanup();
			return false;
		}
	}

	private bool CreateClones(DialogUIManager dialog)
	{
		if (dialog.clientBubble == null || dialog.playerBubble == null || dialog.clientNameBubble == null)
		{
			return false;
		}
		Transform parent = dialog.clientBubble.transform.parent;
		if (parent == null || !parent.gameObject.activeInHierarchy)
		{
			parent = dialog.playerBubble.transform.parent;
		}
		if (parent == null || !parent.gameObject.activeInHierarchy)
		{
			return false;
		}
		GameObject client = UnityEngine.Object.Instantiate(dialog.clientBubble.gameObject, parent, false);
		client.name = "dsfb_commission_dialogue_client";
		_clientBubble = client.GetComponent<TextBubble>();
		_clientRect = client.transform as RectTransform;
		GameObject player = UnityEngine.Object.Instantiate(dialog.playerBubble.gameObject, parent, false);
		player.name = "dsfb_commission_dialogue_player";
		_playerBubble = player.GetComponent<TextBubble>();
		_playerRect = player.transform as RectTransform;
		GameObject name = UnityEngine.Object.Instantiate(dialog.clientNameBubble, parent, false);
		name.name = "dsfb_commission_dialogue_name";
		_nameObject = name;
		_nameRect = name.transform as RectTransform;
		if (_clientBubble == null || _playerBubble == null || _clientRect == null || _playerRect == null || _nameRect == null)
		{
			Cleanup();
			return false;
		}
		_clientBubble.gameObject.SetActive(false);
		_playerBubble.gameObject.SetActive(false);
		_nameObject.SetActive(false);
		_clientDefaultLocal = _clientRect.localPosition;
		_nameDefaultLocal = _nameRect.localPosition;
		_playerDefaultLocal = _playerRect.localPosition;
		_nameText = FindClonedComponent<TextMeshProUGUI>(dialog.clientNameBubble.transform, dialog.clientNameTMP != null ? dialog.clientNameTMP.transform : null, name.transform);
		_nameImage = FindClonedComponent<Image>(dialog.clientNameBubble.transform, dialog.clientNameBubbleImage != null ? dialog.clientNameBubbleImage.transform : null, name.transform);
		PrepareBubble(_clientBubble);
		PrepareBubble(_playerBubble);
		AttachClick(client);
		AttachClick(player);
		AttachClick(name);
		if (_nameImage != null)
		{
			_nameImage.raycastTarget = true;
		}
		if (_nameText != null)
		{
			_nameText.raycastTarget = _nameImage == null;
		}
		return true;
	}

	private void AttachClick(GameObject target)
	{
		if (target == null)
		{
			return;
		}
		DialogBubbleClickAdvance legacy = target.GetComponent<DialogBubbleClickAdvance>();
		if (legacy != null)
		{
			UnityEngine.Object.Destroy(legacy);
		}
		CommissionDialogueClick click = target.GetComponent<CommissionDialogueClick>();
		if (click == null)
		{
			click = target.AddComponent<CommissionDialogueClick>();
		}
		click.Click = OnBubbleClicked;
	}

	private static void PrepareBubble(TextBubble bubble)
	{
		if (bubble == null)
		{
			return;
		}
		if (bubble.backgroundImage != null)
		{
			bubble.backgroundImage.raycastTarget = true;
		}
		if (bubble.textfield != null)
		{
			bubble.textfield.raycastTarget = false;
		}
		if (bubble.typewriter != null)
		{
			bubble.typewriter.StopShowingText();
			bubble.typewriter.onTextShowed.RemoveAllListeners();
			bubble.typewriter.onTextDisappeared.RemoveAllListeners();
			bubble.typewriter.onTypewriterStart.RemoveAllListeners();
		}
	}

	private static T FindClonedComponent<T>(Transform sourceRoot, Transform sourceTarget, Transform cloneRoot) where T : Component
	{
		if (cloneRoot == null)
		{
			return null;
		}
		if (sourceRoot != null && sourceTarget != null)
		{
			List<string> parts = new List<string>();
			Transform current = sourceTarget;
			while (current != null && current != sourceRoot)
			{
				parts.Add(current.name);
				current = current.parent;
			}
			if (current == sourceRoot)
			{
				parts.Reverse();
				Transform cloned = cloneRoot;
				for (int i = 0; i < parts.Count && cloned != null; i++)
				{
					cloned = cloned.Find(parts[i]);
				}
				if (cloned != null)
				{
					T component = cloned.GetComponent<T>();
					if (component != null)
					{
						return component;
					}
				}
			}
		}
		return cloneRoot.GetComponentInChildren<T>(true);
	}

	private void ShowPage(int index)
	{
		if (index < 0 || index >= _pages.Count)
		{
			return;
		}
		_pageIndex = index;
		CommissionDialoguePage page = _pages[index];
		_showPlayer = string.Equals(page.Speaker, "player", StringComparison.OrdinalIgnoreCase);
		_currentProfile = page.Profile;
		ResetPortraitLookup();
		if (_clientBubble.typewriter != null)
		{
			_clientBubble.typewriter.StopShowingText();
		}
		if (_playerBubble.typewriter != null)
		{
			_playerBubble.typewriter.StopShowingText();
		}
		_clientBubble.gameObject.SetActive(false);
		_playerBubble.gameObject.SetActive(false);
		_nameObject.SetActive(false);
		_autoArmed = false;
		_autoAdvanceAt = 0f;
		_clientRect.localPosition = _clientDefaultLocal;
		_nameRect.localPosition = _nameDefaultLocal;
		_playerRect.localPosition = _playerDefaultLocal;
		if (_showPlayer)
		{
			_playerBubble.gameObject.SetActive(true);
			_playerBubble.transform.SetAsLastSibling();
			PlayText(_playerBubble, page.Text);
		}
		else
		{
			_clientBubble.gameObject.SetActive(true);
			_nameObject.SetActive(true);
			ApplyClientLook(page);
			_nameObject.transform.SetAsLastSibling();
			_clientBubble.transform.SetAsLastSibling();
			PlayText(_clientBubble, page.Text);
		}
		RecordHistory(page);
		PositionCurrentPage();
		if (_manager.currentDialog != null)
		{
			_hidden = true;
			ApplyPageVisibility();
		}
	}

	private void ApplyClientLook(CommissionDialoguePage page)
	{
		if (_nameText != null)
		{
			_nameText.text = page.SpeakerName ?? "";
		}
		string color = BubbleColorKey(page.Profile);
		StoreUIManager store = StoreUIManager.Instance;
		if (store != null && store.dialogBubbleList != null)
		{
			if (_clientBubble.backgroundImage != null)
			{
				Sprite sprite = store.dialogBubbleList.GetSprite(color + "p");
				if (sprite != null)
				{
					_clientBubble.backgroundImage.sprite = sprite;
				}
			}
			if (_nameImage != null)
			{
				Sprite sprite2 = store.dialogBubbleList.GetSprite(color);
				if (sprite2 != null)
				{
					_nameImage.sprite = sprite2;
				}
			}
		}
		if (_nameRect != null)
		{
			LayoutRebuilder.ForceRebuildLayoutImmediate(_nameRect);
		}
	}

	private static string BubbleColorKey(Profile profile)
	{
		string faction = profile?.faction ?? "";
		switch (faction)
		{
		case "FACTION_SECURITY":
			return "sec";
		case "FACTION_BLACK_MARKET":
			return "dark";
		case "FACTION_REVOLUTION":
			return "greenrev";
		case "FACTION_UPPER_LEVEL":
		case "FACTION_TOURIST":
			return "upper";
		default:
			return "default";
		}
	}

	private static void PlayText(TextBubble bubble, string text)
	{
		if (bubble == null)
		{
			return;
		}
		if (bubble.typewriter != null)
		{
			bubble.typewriter.StopShowingText();
			bubble.typewriter.hideAppearancesOnSkip = false;
			bubble.typewriter.ShowText(text ?? "");
			if (EmporiumOption.Instance != null && !EmporiumOption.Instance.enableTypewriterEffect)
			{
				bubble.typewriter.hideAppearancesOnSkip = true;
				bubble.typewriter.SkipTypewriter();
			}
		}
		else if (bubble.textfield != null)
		{
			bubble.textfield.text = text ?? "";
		}
		RectTransform rect = bubble.transform as RectTransform;
		if (rect != null)
		{
			LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
		}
	}

	private void RecordHistory(CommissionDialoguePage page)
	{
		if (!_recordHistory || _manager == null)
		{
			return;
		}
		try
		{
			string prefix = string.Equals(page.Speaker, "player", StringComparison.OrdinalIgnoreCase)
				? "<color=#6ecf5f>Player:</color> "
				: "<color=#eb4034>" + (page.SpeakerName ?? "") + ":</color> ";
			_manager.UpdateDialogHistory(prefix + page.Text);
		}
		catch (Exception ex)
		{
			Log.Warn("写入对话记录失败：" + ex.Message);
		}
	}

	private void OnBubbleClicked()
	{
		if (!_active || _hidden)
		{
			return;
		}
		OnAdvancePressed();
	}

	private bool ContextStillValid()
	{
		if (_contextCheck != null)
		{
			try
			{
				if (!_contextCheck())
				{
					return false;
				}
			}
			catch
			{
				return false;
			}
		}
		MapUIManager map = MapUIManager.Instance;
		AfterhourLocation current = map != null ? map.Current : null;
		return ReferenceEquals(current, _mapLocation);
	}

	private void Cancel()
	{
		Cleanup();
	}

	private void Update()
	{
		if (!_active)
		{
			return;
		}
		if (!ContextStillValid())
		{
			Cancel();
			return;
		}
		DialogUIManager dialog = DialogUIManager.Instance;
		if (dialog == null)
		{
			return;
		}
		if (dialog.currentDialog != null)
		{
			if (!_hidden)
			{
				_hidden = true;
				ApplyPageVisibility();
			}
			return;
		}
		if (_hidden)
		{
			_hidden = false;
			ApplyPageVisibility();
		}
		bool advance = false;
		try
		{
			advance = KeyBindHelper.GetKeyDown("advance_dialogue");
		}
		catch
		{
		}
		if (!advance)
		{
			advance = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
		}
		if (advance)
		{
			OnAdvancePressed();
			return;
		}
		UpdateAutoAdvance();
	}

	private void LateUpdate()
	{
		if (!_active || _hidden)
		{
			return;
		}
		PositionCurrentPage();
	}

	private void PositionCurrentPage()
	{
		if (_showPlayer)
		{
			if (_playerRect != null)
			{
				_playerRect.localPosition = _playerDefaultLocal;
			}
			return;
		}
		if (_clientRect == null)
		{
			return;
		}
		Transform portrait = Settings.OffstoreBubbleAnchor && _currentProfile != null
			? ResolvePortrait(_currentProfile.id)
			: null;
		if (portrait != null && DialogueBubbleGeometry.TryMove(_clientRect, _nameRect, portrait))
		{
			return;
		}
		_clientRect.localPosition = _clientDefaultLocal;
		if (_nameRect != null)
		{
			_nameRect.localPosition = _nameDefaultLocal;
		}
	}

	private Transform ResolvePortrait(string profileId)
	{
		if (string.IsNullOrEmpty(profileId))
		{
			_cachedPortrait = null;
			_portraitId = "";
			return null;
		}
		if (!string.Equals(profileId, _portraitId, StringComparison.Ordinal))
		{
			_portraitId = profileId;
			_cachedPortrait = null;
			_nextPortraitLookup = 0f;
		}
		if (_cachedPortrait != null && _cachedPortrait.gameObject.activeInHierarchy)
		{
			return _cachedPortrait;
		}
		float now = Time.unscaledTime;
		if (_cachedPortrait == null && now < _nextPortraitLookup)
		{
			return null;
		}
		GameObject portrait = GameObject.Find("dsfb_home_portrait_" + profileId);
		if (portrait == null)
		{
			portrait = GameObject.Find("dsfb_visit_portrait_" + profileId);
		}
		_cachedPortrait = portrait != null ? portrait.transform : null;
		_nextPortraitLookup = _cachedPortrait == null ? now + 0.25f : 0f;
		return _cachedPortrait;
	}

	private void ResetPortraitLookup()
	{
		_portraitId = "";
		_cachedPortrait = null;
		_nextPortraitLookup = 0f;
	}

	private void OnAdvancePressed()
	{
		TextBubble bubble = _showPlayer ? _playerBubble : _clientBubble;
		if (bubble != null && bubble.typewriter != null && bubble.typewriter.isShowingText)
		{
			bubble.typewriter.SkipTypewriter();
			_autoArmed = false;
			return;
		}
		AdvancePage();
	}

	private void AdvancePage()
	{
		_autoArmed = false;
		_autoAdvanceAt = 0f;
		if (_pageIndex + 1 >= _pages.Count)
		{
			Finish();
			return;
		}
		ShowPage(_pageIndex + 1);
	}

	private void UpdateAutoAdvance()
	{
		EmporiumOption option = EmporiumOption.Instance;
		if (option == null || !option.autoNextDialog)
		{
			_autoArmed = false;
			return;
		}
		TextBubble bubble = _showPlayer ? _playerBubble : _clientBubble;
		if (bubble != null && bubble.typewriter != null && bubble.typewriter.isShowingText)
		{
			_autoArmed = false;
			return;
		}
		if (!_autoArmed)
		{
			_autoArmed = true;
			_autoAdvanceAt = Time.unscaledTime + AutoAdvanceDelay();
			return;
		}
		if (Time.unscaledTime >= _autoAdvanceAt)
		{
			_autoArmed = false;
			AdvancePage();
		}
	}

	private static float AutoAdvanceDelay()
	{
		try
		{
			return Mathf.Max(0.05f, DialogUIManager.ScaleByDialogSpeed(0.99f) + DialogUIManager.GetTypewriterDelay());
		}
		catch
		{
			return 0.3f;
		}
	}

	private void ApplyPageVisibility()
	{
		if (_clientBubble == null || _playerBubble == null || _nameObject == null)
		{
			return;
		}
		bool visible = !_hidden;
		_clientBubble.gameObject.SetActive(visible && !_showPlayer);
		_nameObject.SetActive(visible && !_showPlayer);
		_playerBubble.gameObject.SetActive(visible && _showPlayer);
	}

	private void Finish()
	{
		Action done = _onDone;
		Cleanup();
		if (done != null)
		{
			try
			{
				done();
			}
			catch (Exception ex)
			{
				Log.Error("面谈对话结束回调失败", ex);
			}
		}
	}

	private void Cleanup()
	{
		if (_clientBubble != null)
		{
			UnityEngine.Object.Destroy(_clientBubble.gameObject);
		}
		if (_playerBubble != null)
		{
			UnityEngine.Object.Destroy(_playerBubble.gameObject);
		}
		if (_nameObject != null)
		{
			UnityEngine.Object.Destroy(_nameObject);
		}
		_clientBubble = null;
		_playerBubble = null;
		_nameObject = null;
		_clientRect = null;
		_nameRect = null;
		_playerRect = null;
		_nameText = null;
		_nameImage = null;
		_pages = null;
		_pageIndex = 0;
		_onDone = null;
		_contextCheck = null;
		_mapLocation = null;
		_active = false;
		_hidden = false;
		_autoArmed = false;
		_currentProfile = null;
		ResetPortraitLookup();
		_manager = null;
	}

	private void OnDestroy()
	{
		Cleanup();
		if (_instance == this)
		{
			_instance = null;
		}
	}
}
