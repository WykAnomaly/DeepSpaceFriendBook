namespace DeepSpaceFriendBook;

internal static class Const
{
	internal const string ModId = "deep_space_friend_book";

	internal static string ModFolder => ModHelper.GetModFolder(ModId) ?? System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "DeepSpaceFriendBook");

	internal static readonly bool TestBuild = false;

	internal const int TierFullInfo = 50;

	internal const int TierDiscount = 75;

	internal const int TierGenerous = 100;

	internal const int HaggleFavorPenaltyThreshold = 40;

	internal const int HaggleFavorPenalty = 5;

	internal const int HaggleFailExtraPenalty = 3;

	internal static readonly int[] DiscountTiers = new int[4] { 10, 25, 50, 75 };








	internal const int RefusedHighFavor = 60;


	internal const int PhoneVisitGiftChance = 15;

	internal const int AddictAtBirthLower = 15;

	internal const int AddictAtBirthOther = 8;


	internal const int UpperNarcanChance = 20;

	internal const int MaxIdentityChanges = 2;

	internal const int IdentityChangeMinGapDays = 7;

	internal const int IdentityReportPerNight = 1;


	

	internal const int PotentialChance = 5;

	

	internal const int RegularArrivalsPerDay = 2;


	internal const string CureOrcamoth = "pink_alt_injector";

	internal const string CureSynaprest = "black_injector";

	internal const string CureNaloxone = "pure_white_injector";

	internal static readonly string[] CureIds = new string[3] { "pink_alt_injector", "black_injector", "pure_white_injector" };

	internal const string BookItemId = "dsfb_archive_book";

	internal const string CardItemId = "dsfb_business_card";

	internal const string CommissionSlipItemId = "dsfb_commission_slip";

	internal static readonly string[] NewFaceFactions = new string[6] { "FACTION_LOWER_LEVEL", "FACTION_LOWER_LEVEL", "FACTION_LOWER_LEVEL", "FACTION_BLACK_MARKET", "FACTION_UPPER_LEVEL", "FACTION_REVOLUTION" };

	internal const int ContactFavor = 30;


	internal const int HaggleFavorBonusCap = 10;

	internal const int VisitDiscountRollHigh = 75;

	internal const int VisitDiscountRollMid = 50;

	

	internal const int VisitWeightBase = 100;

	

	internal const int ArrivalChanceNormal = 60;


	internal const int GiftChanceNormal = 40;


	internal const int AddictWantChanceNormal = 50;

	internal const int DisguiseAddictChanceNormal = 50;


	internal const int IdentityChangeChanceNormal = 20;

	internal const int CureChanceNormal = 50;



	internal static int Chance(int normal)
	{
		if (!TestBuild)
		{
			return normal;
		}
		return 100;
	}

	internal static int DrugSeekerBudget(string faction)
	{
		switch (faction)
		{
		case "FACTION_UPPER_LEVEL":
			return 800;
		case "FACTION_BLACK_MARKET":
		case "FACTION_REVOLUTION":
		case "FACTION_SECURITY":
			return 400;
		default:
			return 200;
		}
	}

	internal static int AddictChance(int normal)
	{
		if (!TestBuild)
		{
			return normal;
		}
		return 40;
	}

	internal static int CureFavorNeeded(string id)
	{
		if (!(id == "pure_white_injector"))
		{
			return 50;
		}
		return 10;
	}
}
