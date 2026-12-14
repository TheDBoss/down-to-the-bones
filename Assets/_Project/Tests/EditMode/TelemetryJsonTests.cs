using Game.Shared;
using NUnit.Framework;

namespace Game.Tests
{
    public class TelemetryJsonTests
    {
        [Test]
        public void Line_IsValidJsonWithEscapesNumbersAndLists()
        {
            string line = TelemetryJson.Line("loot_pickup", 12.5, "jogador", 0, "item", "Ouro \"raro\"", "valor", 2.25f,
                "itens", new[] { 1, 0, 3 }, "ok", true, "nada", null);
            Assert.That(line, Is.EqualTo(
                "{\"t\":12.5,\"ev\":\"loot_pickup\",\"jogador\":0,\"item\":\"Ouro \\\"raro\\\"\",\"valor\":2.25,\"itens\":[1,0,3],\"ok\":true,\"nada\":null}"));
            var parsed = UnityEngine.JsonUtility.FromJson<Probe>(line);
            Assert.That(parsed.ev, Is.EqualTo("loot_pickup"));
            Assert.That(parsed.jogador, Is.EqualTo(0));
            Assert.That(parsed.itens, Is.EqualTo(new[] { 1, 0, 3 }));
        }

        [Test]
        public void WeaponFamilies()
        {
            Assert.That(TelemetryJson.WeaponFamily("espada"), Is.EqualTo("corpo_a_corpo"));
            Assert.That(TelemetryJson.WeaponFamily("bola_de_fogo"), Is.EqualTo("magia"));
            Assert.That(TelemetryJson.WeaponFamily("esqueleto_arqueiro"), Is.EqualTo("monstro"));
            Assert.That(TelemetryJson.WeaponFamily("espinhos"), Is.EqualTo("armadilha"));
        }

        [System.Serializable]
        private class Probe
        {
            public string ev;
            public int jogador;
            public int[] itens;
        }
    }
}
