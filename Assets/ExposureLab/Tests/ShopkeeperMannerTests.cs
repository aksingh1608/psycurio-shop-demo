using NUnit.Framework;
using PsyCurio.Shop;

namespace PsyCurio.ExposureLab.Tests
{
    public class ShopkeeperMannerTests
    {
        [Test]
        public void Friendly_IsTheShopDefault()
        {
            Assert.AreSame(ShopkeeperLines.Default, MannerLines.For(ShopkeeperManner.Friendly));
        }

        [Test]
        public void Impatient_IsCurt()
        {
            ShopkeeperLines lines = MannerLines.For(ShopkeeperManner.Impatient);

            Assert.AreEqual("Anything else? People are waiting.", lines.PackQuestion);
            StringAssert.Contains("Next, please.", lines.Goodbye);
        }

        [Test]
        public void EveryMannerHasItsOwnPackQuestion()
        {
            Assert.AreNotEqual(MannerLines.For(ShopkeeperManner.Friendly).PackQuestion,
                MannerLines.For(ShopkeeperManner.Neutral).PackQuestion);
            Assert.AreNotEqual(MannerLines.For(ShopkeeperManner.Neutral).PackQuestion,
                MannerLines.For(ShopkeeperManner.Impatient).PackQuestion);
        }
    }
}
