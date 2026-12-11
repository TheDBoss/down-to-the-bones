using Game.Shared;
using NUnit.Framework;

namespace Game.Tests
{
    public class GameConstantsTests
    {
        [Test]
        public void TickDelta_MatchesTickRate()
        {
            Assert.That(GameConstants.TickDelta * GameConstants.TickRate, Is.EqualTo(1f).Within(1e-5f));
        }
    }
}
