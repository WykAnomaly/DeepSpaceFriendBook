using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 只显示/隐藏两个外出窗口：原版 afterhour_location（会客室/外出地点面板，含返回按钮）
/// 与 ProbablyThief 的随行增益/特质列表。按键注册在原版游戏设置的按键绑定分区。
/// </summary>
internal static class OutingUiVisibility
{
	private const string KeyBindSection = "keybind";

	private const string KeyBindOption = "hide_ui";

	private const string KeySaveName = "keybind_dsfb_hide_ui";

	// 隐藏快捷键只作用于这两个窗口；提示注入也共用这份名单。
	private static readonly string[] WindowIds = new string[2]
	{
		"afterhour_location",
		"probably_thief_buffs"
	};

	private static readonly Dictionary<string, CustomUIWindow> HiddenWindows = new Dictionary<string, CustomUIWindow>(StringComparer.Ordinal);

	private static bool _installed;

	private static bool _keyBindRegistered;

	private static bool _keyLoaded;

	private static bool _hidden;

	private static KeyCode _hideUiKey = KeyCode.Z;

	internal static KeyCode HideUiKey
	{
		get
		{
			LoadHideKey();
			return _hideUiKey;
		}
	}

	internal static string HotkeyLabel
	{
		get
		{
			return KeyBindHelper.KeyName(HideUiKey);
		}
	}

	internal static void Install()
	{
		if (!_installed)
		{
			_installed = true;
			try
			{
				GameObject obj = new GameObject("deep_space_friend_book_ui_toggle");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				obj.AddComponent<OutingUiHotkey>();
				if (Settings.Debug)
				{
					Log.Msg("文字UI快捷键组件已创建");
				}
			}
			catch (Exception ex)
			{
				Log.Warn("无法创建文字UI显示/隐藏快捷键：" + ex.Message);
			}
		}
		RegisterGameKeyBind();
	}

	internal static void HandleHotkey()
	{
		try
		{
			if (!Input.GetKeyDown(HideUiKey))
			{
				return;
			}
			if (KeyBindHelper.SuppressHotkeys)
			{
				if (Settings.Debug)
				{
					Log.Msg("文字UI：按键捕获期间忽略快捷键");
				}
				return;
			}
			if (StoreUIManager.Instance != null && StoreUIManager.Instance.IsTyping())
			{
				if (Settings.Debug)
				{
					Log.Msg("文字UI：输入框输入期间忽略快捷键");
				}
				return;
			}
			Toggle();
		}
		catch (Exception ex)
		{
			Log.Warn("处理文字UI快捷键失败：" + ex.Message);
		}
	}

	internal static void Apply()
	{
		CustomUIManager manager = CustomUIManager.Instance;
		if (manager == null)
		{
			HiddenWindows.Clear();
			_hidden = false;
			return;
		}
		if (!_hidden)
		{
			Restore(manager);
			return;
		}
		RemoveStaleWindows(manager);
		bool found = false;
		foreach (string id in WindowIds)
		{
			CustomUIWindow window = manager.GetWindow(id);
			if (window == null || window.root == null)
			{
				continue;
			}
			if (window.root.activeSelf)
			{
				found = true;
				HiddenWindows[id] = window;
				window.root.SetActive(false);
			}
		}
		if (HiddenWindows.Count == 0 && !found)
		{
			_hidden = false;
		}
	}

	private static void RegisterGameKeyBind()
	{
		if (_keyBindRegistered)
		{
			return;
		}
		_keyBindRegistered = true;
		try
		{
			ModHelper.AddGameOptionKeyBind(Const.ModId, KeyBindSection, KeyBindOption, () => L10n.T("ui.hide_ui.keybind_label"), () => HideUiKey, SetHideUiKey, () => L10n.T("ui.hide_ui.keybind_desc"));
			if (Settings.Debug)
			{
				Log.Msg("文字UI快捷键已加入原版按键绑定：" + HotkeyLabel);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("注册文字UI快捷键失败：" + ex.Message);
		}
	}

	private static void Toggle()
	{
		CustomUIManager manager = CustomUIManager.Instance;
		if (manager == null)
		{
			return;
		}
		if (_hidden)
		{
			int count = HiddenWindows.Count;
			_hidden = false;
			Apply();
			if (Settings.Debug)
			{
				Log.Msg("文字UI：显示 " + count + " 个窗口");
			}
			return;
		}
		if (!HasVisibleWindow(manager))
		{
			if (Settings.Debug)
			{
				Log.Msg("文字UI：当前没有可见的目标窗口");
			}
			return;
		}
		_hidden = true;
		Apply();
		if (Settings.Debug)
		{
			Log.Msg("文字UI：隐藏 " + HiddenWindows.Count + " 个窗口：" + string.Join(", ", HiddenWindows.Keys));
		}
	}

	internal static bool IsTargetWindow(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return false;
		}
		for (int i = 0; i < WindowIds.Length; i++)
		{
			if (string.Equals(WindowIds[i], id, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}

	private static bool HasVisibleWindow(CustomUIManager manager)
	{
		foreach (string id in WindowIds)
		{
			CustomUIWindow window = manager.GetWindow(id);
			if (window != null && window.root != null && window.root.activeSelf)
			{
				return true;
			}
		}
		return false;
	}

	private static void RemoveStaleWindows(CustomUIManager manager)
	{
		if (HiddenWindows.Count == 0)
		{
			return;
		}
		List<string> stale = null;
		foreach (KeyValuePair<string, CustomUIWindow> pair in HiddenWindows)
		{
			CustomUIWindow current = manager.GetWindow(pair.Key);
			if (current == null || current != pair.Value || current.root == null)
			{
				if (stale == null)
				{
					stale = new List<string>();
				}
				stale.Add(pair.Key);
			}
		}
		if (stale != null)
		{
			foreach (string id in stale)
			{
				HiddenWindows.Remove(id);
			}
		}
	}

	private static void Restore(CustomUIManager manager)
	{
		if (HiddenWindows.Count == 0)
		{
			return;
		}
		foreach (KeyValuePair<string, CustomUIWindow> pair in HiddenWindows)
		{
			CustomUIWindow current = manager.GetWindow(pair.Key);
			if (current != null && current == pair.Value && current.root != null)
			{
				current.root.SetActive(true);
			}
		}
		HiddenWindows.Clear();
	}

	private static void LoadHideKey()
	{
		if (_keyLoaded)
		{
			return;
		}
		_keyLoaded = true;
		try
		{
			if (ES3.KeyExists(KeySaveName))
			{
				_hideUiKey = (KeyCode)ES3.Load<int>(KeySaveName);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取文字UI快捷键失败：" + ex.Message);
		}
		if (!IsValidKey(_hideUiKey))
		{
			_hideUiKey = KeyCode.Z;
		}
	}

	private static void SetHideUiKey(KeyCode key)
	{
		if (!IsValidKey(key))
		{
			return;
		}
		_hideUiKey = key;
		_keyLoaded = true;
		try
		{
			ES3.Save(KeySaveName, (int)key);
		}
		catch (Exception ex)
		{
			Log.Warn("保存文字UI快捷键失败：" + ex.Message);
		}
	}

	private static bool IsValidKey(KeyCode key)
	{
		return key != KeyCode.None && Enum.IsDefined(typeof(KeyCode), key);
	}
}

/// <summary>每帧检测文字UI快捷键，并在窗口管理器之后应用显隐状态。</summary>
public sealed class OutingUiHotkey : MonoBehaviour
{
	private void Update()
	{
		OutingUiVisibility.HandleHotkey();
	}

	private void LateUpdate()
	{
		OutingUiVisibility.Apply();
	}
}
