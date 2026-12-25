using System;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal sealed class Bootstrap : MonoBehaviour
{
	private const float MinWaitSeconds = 1f;

	private const float MaxWaitSeconds = 30f;

	private Action _action;

	private float _started;

	internal static void Run(Action action)
	{
		try
		{
			GameObject obj = new GameObject("deep_space_friend_book_bootstrap");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			Bootstrap bootstrap = obj.AddComponent<Bootstrap>();
			bootstrap._action = action;
			bootstrap._started = Time.realtimeSinceStartup;
		}
		catch (Exception ex)
		{
			Log.Warn("无法创建启动器，改为立即初始化（可能不安全）：" + ex.Message);
			try
			{
				action?.Invoke();
			}
			catch (Exception ex2)
			{
				Log.Warn("立即初始化失败：" + ex2.Message);
			}
		}
	}

	private void Update()
	{
		if (_action == null)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		float num = Time.realtimeSinceStartup - _started;
		if (!(num < 1f) && (!(num < 30f) || LocalizationReady()))
		{
			Action action = _action;
			_action = null;
			try
			{
				action();
			}
			catch (Exception ex)
			{
				Log.Warn("延迟初始化失败：" + ex.Message);
			}
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}

	private static bool LocalizationReady()
	{
		try
		{
			if (string.IsNullOrEmpty(LocHelper.GetCurrentLocaleCode()))
			{
				return false;
			}
			Localization.EnableLiveLanguage();
			return true;
		}
		catch
		{
			return false;
		}
	}
}
