namespace DeepSpaceFriendBook;

internal static class Pron
{
	internal static string He(Profile p)
	{
		bool flag = p?.Female ?? false;
		return L10n.T(flag ? "pron.female" : "pron.male");
	}

	internal static string HeCap(Profile p)
	{
		bool flag = p?.Female ?? false;
		return L10n.T(flag ? "pron.female.cap" : "pron.male.cap");
	}
}
