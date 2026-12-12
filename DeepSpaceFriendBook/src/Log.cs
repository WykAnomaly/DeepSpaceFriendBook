using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal static class Log
{
	private const string Prefix = "[deep_space_friend_book] ";

	private static ModLog _log;

	private static readonly HashSet<string> _seen = new HashSet<string>();

	internal static void Attach(ModLog log)
	{
		_log = log;
	}

	internal static void Msg(string text)
	{
		string message = "[deep_space_friend_book] " + text;
		try
		{
			if (_log != null)
			{
				_log.Log(message);
			}
			else
			{
				Debug.Log(message);
			}
		}
		catch
		{
		}
	}

	internal static void Warn(string text)
	{
		string message = "[deep_space_friend_book] " + text;
		try
		{
			if (_log != null)
			{
				_log.Warning(message);
			}
			else
			{
				Debug.LogWarning(message);
			}
		}
		catch
		{
		}
	}

	internal static void Once(string key, string text)
	{
		if (key != null && _seen.Add(key))
		{
			Msg(text);
		}
	}

	internal static void Error(string text, Exception ex = null)
	{
		string message = "[deep_space_friend_book] " + text + ((ex != null) ? (" :: " + ex.Message) : "");
		try
		{
			if (_log != null)
			{
				_log.Error(message);
			}
			else
			{
				Debug.LogError(message);
			}
		}
		catch
		{
		}
		if (ex != null)
		{
			Debug.LogException(ex);
		}
	}
}
