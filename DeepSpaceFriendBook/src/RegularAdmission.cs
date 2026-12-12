using System;

namespace DeepSpaceFriendBook;

/// <summary>熟客准入唯一入口。所有创建/转正路径都必须调用这里。</summary>
internal static class RegularAdmission
{
	internal static bool CanConvert(StoreClient client, out string reason)
	{
		reason = "";
		try
		{
			if (client == null)
			{
				reason = "顾客为空";
				return false;
			}
			RegularRules.EnsureReady();
			Profile existing = Arrival.ProfileFromClient(client);
			if (existing != null && existing.trades > 0)
			{
				reason = "已经是熟客";
				return false;
			}
			string prototype = ((existing != null) ? existing.prototypeId : client.identifier) ?? "";
			if (string.IsNullOrEmpty(prototype) || prototype.StartsWith("rr_", StringComparison.Ordinal) || prototype.StartsWith("dsfb_c_", StringComparison.Ordinal) || prototype.StartsWith("DSFB_", StringComparison.Ordinal))
			{
				reason = "特殊客户";
				return false;
			}
			if (!PrototypeCatalog.IsRegularPrototype(prototype))
			{
				reason = "不在熟客原型总表";
				return false;
			}
			if (!RegularRules.IsAllowed(prototype))
			{
				reason = "被顾客规则禁用";
				return false;
			}
			return true;
		}
		catch (Exception ex)
		{
			reason = "准入检查异常：" + ex.Message;
			return false;
		}
	}
}
