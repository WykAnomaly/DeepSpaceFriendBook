using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

internal static class Dlg
{
	public const string Player = "PLAYER";

	public static Dialogue Line(string speaker, string text)
	{
		return new Dialogue().SetText(speaker, text);
	}

	public static Dialogue Chain(string speaker, IList<string> texts, out Dialogue last)
	{
		List<string> lines = new List<string>();
		if (texts != null)
		{
			foreach (string text in texts)
			{
				if (text == null)
				{
					continue;
				}
				foreach (string part in text.Split(new char[] { '\n', '|' }))
				{
					if (part.Length > 0)
					{
						lines.Add(part);
					}
				}
			}
		}
		Dialogue dialogue = new Dialogue();
		Dialogue dialogue2 = dialogue;
		if (lines.Count == 0)
		{
			dialogue2.SetText(speaker, "...");
			last = dialogue2;
			return dialogue;
		}
		for (int i = 0; i < lines.Count; i++)
		{
			if (i > 0)
			{
				dialogue2 = dialogue2.NextDialogue();
			}
			dialogue2.SetText(speaker, lines[i]);
		}
		last = dialogue2;
		return dialogue;
	}

	public static Dialogue Chain(string speaker, IList<string> texts)
	{
		Dialogue last;
		return Chain(speaker, texts, out last);
	}

	public static void Choice(Dialogue at, string label, Dialogue then, Action onPick = null, string icon = "yes")
	{
		Dialogue choiceNextDialogue = Line("PLAYER", label).SetNextDialogue(then);
		GameItem gameItem = DirectoryMaster.Item(icon);
		if (gameItem == null)
		{
			gameItem = DirectoryMaster.Item("$");
		}
		at.AddChoice(gameItem, label, "", choiceNextDialogue, onPick ?? ((Action)delegate
		{
		}));
	}

	public static Dialogue Urgent(Dialogue d)
	{
		int num = 0;
		Dialogue dialogue = d;
		while (dialogue != null && num++ < 64)
		{
			dialogue.priority = 7;
			if (dialogue.choices != null && dialogue.choices.Count > 0)
			{
				break;
			}
			dialogue = dialogue.nextDialogue;
		}
		return d;
	}

	public static bool Interrupt(StoreClient c, Dialogue d)
	{
		DialogUIManager.Instance.HideChoiceBubble();
		bool num = DialogUIManager.Instance.StartDialogue(Urgent(d));
		if (num && c != null)
		{
			c.dismissable = false;
		}
		return num;
	}

	public static bool SayAndLeave(StoreClient c, string speaker, string line)
	{
		try
		{
			if (c != null)
			{
				c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
			}
			Dialogue dialogue = Line(speaker, line);
			dialogue.priority = 7;
			dialogue.SetEndAction(delegate
			{
				Leave();
			});
			return DialogUIManager.Instance.StartDialogue(dialogue);
		}
		catch (Exception ex)
		{
			Log.Error("播放离场台词失败", ex);
			return false;
		}
	}

	public static void Leave()
	{
		PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
	}
}
