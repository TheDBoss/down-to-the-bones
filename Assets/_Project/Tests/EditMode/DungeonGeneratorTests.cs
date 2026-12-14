using System.Collections.Generic;
using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class DungeonGeneratorTests
    {
        [Test]
        public void SameSeed_SameLayout()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                DungeonLayout a = DungeonGenerator.Generate(seed);
                DungeonLayout b = DungeonGenerator.Generate(seed);
                Assert.That(b.Hash(), Is.EqualTo(a.Hash()), $"seed {seed}");
                Assert.That(DungeonRuntime.Describe(b), Is.EqualTo(DungeonRuntime.Describe(a)));
            }
        }

        [Test]
        public void DifferentSeeds_GiveVariety()
        {
            var hashes = new HashSet<uint>();
            for (int seed = 0; seed < 50; seed++) hashes.Add(DungeonGenerator.Generate(seed).Hash());
            Assert.That(hashes.Count, Is.GreaterThan(25));
        }

        [Test]
        public void TwoHundredSeeds_AreValid()
        {
            var templatesUsed = new HashSet<string>();
            for (int seed = 1000; seed < 1200; seed++)
            {
                DungeonLayout layout = DungeonGenerator.Generate(seed);
                Assert.That(layout.Validate(out string error), Is.True, $"seed {seed}: {error}");
                Assert.That(layout.Rooms.Count, Is.EqualTo(5), $"seed {seed}");
                foreach (PlacedRoom r in layout.Rooms) templatesUsed.Add(r.Template.Id);
            }
            // Todas as variações aparecem em algum andar.
            foreach (RoomTemplate t in RoomCatalog.All)
                Assert.That(templatesUsed, Does.Contain(t.Id));
        }

        [Test]
        public void EntranceFirst_ExitFarthest_TreasureOnBranch()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                DungeonLayout layout = DungeonGenerator.Generate(seed);
                int[] dist = layout.GraphDistances();
                Assert.That(layout.Rooms[0].Type, Is.EqualTo(RoomType.Entrance));
                int exit = layout.IndexOf(RoomType.Exit);
                for (int i = 0; i < dist.Length; i++)
                    if (i != exit) Assert.That(dist[i], Is.LessThan(dist[exit]), $"seed {seed}");

                // Caminho principal: Entrada → Combate → Armadilhas → Saída. Tesouro sai do Combate.
                PlacedRoom exitRoom = layout.Rooms[exit];
                Assert.That(layout.Rooms[exitRoom.Parent].Type, Is.EqualTo(RoomType.Trap));
                PlacedRoom treasure = layout.Rooms[layout.IndexOf(RoomType.Treasure)];
                Assert.That(layout.Rooms[treasure.Parent].Type, Is.EqualTo(RoomType.Combat));
            }
        }

        [Test]
        public void Walkable_CoversRoomsAndCorridorsOnly()
        {
            DungeonLayout layout = DungeonGenerator.Generate(7);
            PlacedRoom entrance = layout.Rooms[0];
            Assert.That(layout.IsWalkable(RoomCatalog.CellCenter(entrance.X, entrance.Y)), Is.True);
            foreach (Corridor c in layout.Corridors)
                foreach (Vector2Int cell in c.Cells)
                    Assert.That(layout.IsWalkableCell(cell), Is.True);
            Assert.That(layout.IsWalkableCell(new Vector2Int(999, 999)), Is.False);
        }

        [Test]
        public void Sockets_AreOnTheMatchingBorder()
        {
            foreach (RoomTemplate t in RoomCatalog.All)
                foreach (SocketDef s in t.Sockets)
                {
                    bool ok = s.Dir switch
                    {
                        Dir.North => s.Y == t.Height - 1,
                        Dir.South => s.Y == 0,
                        Dir.East => s.X == t.Width - 1,
                        _ => s.X == 0,
                    };
                    Assert.That(ok, Is.True, $"{t.Id} porta {s.X},{s.Y} {s.Dir}");
                }
        }
    }
}
