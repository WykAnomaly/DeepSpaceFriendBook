using System;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>F11 打开本 Mod 的设置窗口。</summary>
public sealed class SettingsHotkey : MonoBehaviour
{
	private static bool _created;

	internal static void Create()
	{
		if (_created)
		{
			return;
		}
		_created = true;
		try
		{
			GameObject obj = new GameObject("deep_space_friend_book_hotkeys");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			obj.AddComponent<SettingsHotkey>();
		}
		catch (Exception ex)
		{
			Log.Warn("无法创建 F11 设置快捷键：" + ex.Message);
		}
	}

	private void Update()
	{
		try
		{
			if (!Input.GetKeyDown(KeyCode.F11))
			{
				return;
			}
			if (StoreUIManager.Instance != null && StoreUIManager.Instance.IsTyping())
			{
				return;
			}
			LoadedMod mod = null;
			foreach (LoadedMod item in ModLoader.Mods)
			{
				if (item != null && item.Manifest != null && string.Equals(item.Manifest.ID, Const.ModId, StringComparison.Ordinal))
				{
					mod = item;
					break;
				}
			}
			if (mod == null)
			{
				Log.Warn("F11 打开设置失败：找不到本 Mod 的 LoadedMod。");
				return;
			}
			ModConfigWindow.Open(mod);
		}
		catch (Exception ex)
		{
			Log.Warn("F11 打开设置失败：" + ex.Message);
		}
	}
}