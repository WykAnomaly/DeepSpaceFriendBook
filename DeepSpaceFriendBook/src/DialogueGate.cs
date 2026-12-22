namespace DeepSpaceFriendBook;

/// <summary>判断当前是否有正在进行或即将开始的主对话，避免自定义点击打断顾客的出售等行动。</summary>
internal static class DialogueGate
{
	internal static bool IsCustomerTalking()
	{
		DialogUIManager dialog = DialogUIManager.Instance;
		if (dialog != null && (dialog.currentDialog != null || dialog.HasPausedConversation))
		{
			return true;
		}
		if (CommissionDialoguePanel.IsActive)
		{
			return true;
		}
		try
		{
			if (StoreUIManager.Instance != null && StoreUIManager.Instance.isAboutToStartMainDialog)
			{
				return true;
			}
		}
		catch
		{
		}
		try
		{
			StoreClient client = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
			if (client != null && client.mainDialogue != null && !client.isMainDialogueStarted)
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}
}
