namespace CardImageModMaker;

// The three portraits share one model in the game. Only project entries need distinct IDs.
internal static class CardVariants
{
    internal const string Dagger = "CARD.DINGY_DAGGER";
    internal const string Fine = Dagger + "_FINE";
    internal const string Pristine = Dagger + "_PRISTINE";
    internal const string DaggerType = "MegaCrit.Sts2.Core.Models.Cards.DingyDagger";

    internal static int Stage(string cardId) => cardId switch
    {
        Fine => 3,
        Pristine => 6,
        _ => 0,
    };

    internal static int Stage(int level) => level >= 6 ? 6 : level >= 3 ? 3 : 0;
}
