using PsyCurio.Shop;

namespace PsyCurio.ExposureLab
{
    /// <summary>How the shopkeeper talks: a text-only social stressor set by the therapist.</summary>
    public enum ShopkeeperManner
    {
        Friendly,
        Neutral,
        Impatient
    }

    /// <summary>The shopkeeper's lines per manner. Friendly is the shop's default set (the June texts).</summary>
    public static class MannerLines
    {
        private static readonly ShopkeeperLines Neutral = new ShopkeeperLines(
            welcome: "Hello. Welcome.",
            hello: "Hello.",
            counterFull: "The counter is full.\nRemove an item, reset, or check out.",
            nothingPicked: "There is nothing to pay for yet.\nPick an item from the shelf.",
            cleared: "Cleared.",
            emptyAgain: "The counter is empty.",
            packQuestion: "Shall I pack it?",
            goodbye: "Here you go. Goodbye.");

        private static readonly ShopkeeperLines Impatient = new ShopkeeperLines(
            welcome: "Yes? What do you need?",
            hello: "Yes? Can I help you?",
            counterFull: "That's enough. Pay or put something back.\nPeople are waiting.",
            nothingPicked: "You haven't picked anything.\nNext, please.",
            cleared: "Fine. Make up your mind.",
            emptyAgain: "Nothing left? Then step aside, please.",
            packQuestion: "Anything else? People are waiting.",
            goodbye: "There. Next, please.");

        public static ShopkeeperLines For(ShopkeeperManner manner)
        {
            switch (manner)
            {
                case ShopkeeperManner.Neutral: return Neutral;
                case ShopkeeperManner.Impatient: return Impatient;
                default: return ShopkeeperLines.Default;
            }
        }
    }
}
