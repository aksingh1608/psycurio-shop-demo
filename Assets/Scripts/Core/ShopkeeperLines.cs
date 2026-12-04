using System;

namespace PsyCurio.Shop
{
    /// <summary>
    /// Everything the shopkeeper says. <see cref="Default"/> holds the June texts; a layer on
    /// top of the shop can give the shopkeeper another set.
    /// </summary>
    public sealed class ShopkeeperLines
    {
        public string Welcome { get; }
        public string Hello { get; }
        public string CounterFull { get; }
        public string NothingPicked { get; }
        public string Cleared { get; }
        public string EmptyAgain { get; }
        public string PackQuestion { get; }
        public string Goodbye { get; }

        public ShopkeeperLines(string welcome, string hello, string counterFull, string nothingPicked,
            string cleared, string emptyAgain, string packQuestion, string goodbye)
        {
            Welcome = Require(welcome, nameof(welcome));
            Hello = Require(hello, nameof(hello));
            CounterFull = Require(counterFull, nameof(counterFull));
            NothingPicked = Require(nothingPicked, nameof(nothingPicked));
            Cleared = Require(cleared, nameof(cleared));
            EmptyAgain = Require(emptyAgain, nameof(emptyAgain));
            PackQuestion = Require(packQuestion, nameof(packQuestion));
            Goodbye = Require(goodbye, nameof(goodbye));
        }

        public static readonly ShopkeeperLines Default = new ShopkeeperLines(
            welcome: "Hey there! Welcome to my shop.",
            hello: "Hey there!",
            counterFull: "My counter is full!\nClick an item on the counter to remove it,\nreset, or check out.",
            nothingPicked: "You haven't picked anything yet!\nClick an item on the shelf.",
            cleared: "All cleared!\nStart fresh whenever you like.",
            emptyAgain: "Your counter is empty again —\npick something from the shelf!",
            packQuestion: "Shall I pack everything up for you?",
            goodbye: "All packed! Thank you —\nnext customer, please!");

        private static string Require(string line, string name) =>
            string.IsNullOrWhiteSpace(line) ? throw new ArgumentException("A shopkeeper line must not be empty.", name) : line;
    }
}
