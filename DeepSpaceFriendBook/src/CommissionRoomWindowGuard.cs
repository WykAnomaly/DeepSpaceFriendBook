using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>会客室常驻窗口守卫：原版 EmporiumEntry 会周期性/按条件重置窗口布局与显隐。</summary>
internal sealed class CommissionRoomWindowGuard : MonoBehaviour
{
	private void LateUpdate()
	{
		CommissionRoomLocation.RefreshRoomWindows();
		SalonSystem.TickRoom();
	}
}
