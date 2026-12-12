namespace DeepSpaceFriendBook;

internal static class Hook
{
	private static volatile bool _armed;

	internal static bool Armed => _armed;

	internal static void Arm()
	{
		_armed = true;
	}
}
