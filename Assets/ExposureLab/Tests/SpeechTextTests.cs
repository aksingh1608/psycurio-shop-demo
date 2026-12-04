using NUnit.Framework;

namespace PsyCurio.ExposureLab.Tests
{
    public class SpeechTextTests
    {
        [Test]
        public void Receipt_ReadsOnlyTheTotalAndTheClosingLine()
        {
            string bubble = "Your purchase:\nBottle \u2013 2,20 \u20AC\n2x Can \u2013 1,80 \u20AC\n<b>Total: 4,00 \u20AC</b>\nShall I pack everything up for you?";
            Assert.AreEqual("Total: 4,00 euros Shall I pack everything up for you?", SpeechText.From(bubble));
        }

        [Test]
        public void LineBreaksAndDashes_BecomeSpeakable()
        {
            Assert.AreEqual("Your counter is empty again , pick something from the shelf!",
                SpeechText.From("Your counter is empty again \u2014\npick something from the shelf!"));
        }

        [Test]
        public void Empty_GivesNull()
        {
            Assert.IsNull(SpeechText.From("  "));
        }
    }
}
