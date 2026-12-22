using System;

namespace DeepSpaceFriendBook;

/// <summary>沙龙确认/提示窗口的小工具；所有窗口都使用本模组自己的 CustomUI。</summary>
internal static class SalonUI
{
	internal static void Notify(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			StoreUIManager.Instance?.Notify(text);
		}
		catch
		{
		}
		Log.Msg("沙龙：" + text);
	}

	internal static void CloseWindow(string id)
	{
		if (string.IsNullOrEmpty(id) || CustomUIManager.Instance == null)
		{
			return;
		}
		try
		{
			CustomUIManager.Instance.CloseWindow(id);
		}
		catch
		{
		}
	}

	internal static void Confirm(string id, string title, string message, string yesLabel, string noLabel, Action onConfirm)
	{
		try
		{
			CustomUIManager manager = CustomUIManager.Instance;
			if (manager == null)
			{
				onConfirm?.Invoke();
				return;
			}
			CustomUIBuilder builder = manager.CreateWindow(id, title, "meta").SetCloseOnEscape();
			builder.SetSize(600f, 240f);
			builder.AddLabel(message);
			builder.BeginRow();
			builder.AddButton(string.IsNullOrEmpty(yesLabel) ? L10n.T("ui.0b47b71bf895") : yesLabel, delegate
			{
				CloseWindow(id);
				onConfirm?.Invoke();
			});
			builder.AddButton(string.IsNullOrEmpty(noLabel) ? L10n.T("ui.20053d1c8e1b") : noLabel, delegate
			{
				CloseWindow(id);
			});
			builder.End();
			builder.Show();
		}
		catch (Exception ex)
		{
			Log.Warn("打开沙龙确认窗口失败：" + ex.Message);
		}
	}
}
