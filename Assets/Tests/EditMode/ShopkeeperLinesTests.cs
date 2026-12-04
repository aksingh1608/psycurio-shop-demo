using System;
using NUnit.Framework;

namespace PsyCurio.Shop.Tests
{
    public class ShopkeeperLinesTests
    {
        [Test]
        public void Default_KeepsTheJuneTexts()
        {
            ShopkeeperLines lines = ShopkeeperLines.Default;

            Assert.AreEqual("Hey there! Welcome to my shop.", lines.Welcome);
            Assert.AreEqual("Hey there!", lines.Hello);
            Assert.AreEqual("Shall I pack everything up for you?", lines.PackQuestion);
            Assert.AreEqual("All packed! Thank you —\nnext customer, please!", lines.Goodbye);
        }

        [Test]
        public void Default_HasEveryLine()
        {
            ShopkeeperLines l = ShopkeeperLines.Default;
            foreach (string line in new[] { l.Welcome, l.Hello, l.CounterFull, l.NothingPicked,
                                            l.Cleared, l.EmptyAgain, l.PackQuestion, l.Goodbye })
                Assert.IsFalse(string.IsNullOrWhiteSpace(line));
        }

        [Test]
        public void Constructor_RejectsAnEmptyLine()
        {
            Assert.Throws<ArgumentException>(() =>
                new ShopkeeperLines("Hi", "Hi", "Full", "Nothing", "Cleared", "Empty", "Pack?", " "));
        }
    }
}
