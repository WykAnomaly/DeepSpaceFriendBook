using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>电话根按键注册表：每个正交通讯功能注册一个不冲突的根键。</summary>
internal static class PhoneServices
{
	internal sealed class Service
	{
		internal string Id;
		internal string RootKey;
		internal string Label;
		internal Func<Profile, bool> Available;
		internal Action<Profile, string> OnInput;
		internal Func<Profile, bool> HandlesZero;
	}

	private static readonly List<Service> Services = new List<Service>();

	private static readonly Dictionary<string, Service> Active = new Dictionary<string, Service>(StringComparer.Ordinal);

	internal static void Register(Service service)
	{
		if (service == null || string.IsNullOrEmpty(service.RootKey) || service.OnInput == null)
		{
			return;
		}
		foreach (Service item in Services)
		{
			if (item.RootKey == service.RootKey)
			{
				Log.Warn("电话按键冲突：" + service.RootKey + "（" + service.Id + " / " + item.Id + "）");
				return;
			}
		}
		Services.Add(service);
	}

	internal static List<Service> For(Profile profile)
	{
		List<Service> list = new List<Service>();
		foreach (Service service in Services)
		{
			if (service.Available == null || (profile != null && service.Available(profile)))
			{
				list.Add(service);
			}
		}
		return list;
	}

	internal static string Menu(Profile profile)
	{
		List<Service> list = For(profile);
		if (list.Count == 0)
		{
			return L10n.T("ui.fe25c65bc66f");
		}
		string text = "";
		foreach (Service service in list)
		{
			if (text.Length > 0)
			{
				text += " / ";
			}
			text += service.RootKey + " " + service.Label;
		}
		return text + L10n.T("phone.menu.hangup_suffix");
	}

	internal static bool ActiveHandlesZero(Profile profile)
	{
		if (profile == null || string.IsNullOrEmpty(profile.id) || !Active.TryGetValue(profile.id, out Service active) || active.HandlesZero == null)
		{
			return false;
		}
		try
		{
			return active.HandlesZero(profile);
		}
		catch
		{
			return false;
		}
	}

	internal static bool Dispatch(Profile profile, string code)
	{
		if (profile == null || string.IsNullOrEmpty(code))
		{
			return false;
		}
		if (Active.TryGetValue(profile.id, out var active))
		{
			active.OnInput(profile, code);
			return true;
		}
		Service matched = null;
		foreach (Service service in Services)
		{
			if (code.StartsWith(service.RootKey, StringComparison.Ordinal) && (service.Available == null || service.Available(profile)))
			{
				if (matched == null || service.RootKey.Length > matched.RootKey.Length)
				{
					matched = service;
				}
			}
		}
		if (matched != null)
		{
			Active[profile.id] = matched;
			matched.OnInput(profile, code.Substring(matched.RootKey.Length));
			return true;
		}
		return false;
	}

	internal static void Clear(Profile profile)
	{
		if (profile != null)
		{
			Active.Remove(profile.id);
		}
	}
}
