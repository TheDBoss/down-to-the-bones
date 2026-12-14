using System;
using System.Collections.Generic;
using Game.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Net
{
    /// <summary>
    /// Bot do teste automático (-botmove), roda no cliente dono e só gera input, como um jogador.
    /// Anda pelo NavMesh (montado só neste cliente de teste) e faz uma partida inteira:
    /// luta na sala de Combate, pega itens e a chave, abre a porta e os baús.
    /// O dono ímpar morre nos espinhos com loot. O par pega a mochila e extrai, saindo do portal no meio uma vez
    /// (interrupção). Depois o ímpar renasce e extrai. No recomeço da partida os dois param.
    /// </summary>
    public class PlayerBot
    {
        private readonly PlayerMotor _motor;
        private readonly PlayerHealth _health;
        private readonly PlayerRun _run;
        private readonly PlayerEquipment _equipment;
        private readonly bool _staff;
        private float _nextGear;
        private float _nextTake;
        private LootDrop _looting;
        private float _fullSince = -1f;
        private readonly HashSet<LootDrop> _ignored = new();
        private float _startTime;
        private static readonly bool Once = Array.IndexOf(Environment.GetCommandLineArgs(), "-botonce") >= 0;

        private static NavMeshDataInstance _nav;
        private static GameObject _navRoot;
        private static bool _navDoorOpen;

        private readonly NavMeshPath _path = new();
        private readonly List<Vector3> _corners = new();
        private float _partialSince = -1f;
        private float _nextPathLog;
        private int _corner;
        private Vector3 _pathGoal = new(float.MaxValue, 0f, 0f);
        private float _repathAt;

        private Vector2 _aim = Vector2.up;
        private bool _diedOnce;
        private bool _spikeDeath;
        private bool _sawOtherDie;
        private bool _interrupted;
        private float _leavePortalUntil;
        private int _match;
        private float _stoppedAt = -1f;
        private string _goal = "";

        private Monster _fightTarget;
        private float _fightCheckAt;

        public PlayerBot(PlayerMotor motor)
        {
            _motor = motor;
            _health = motor.GetComponent<PlayerHealth>();
            _run = motor.GetComponent<PlayerRun>();
            _equipment = motor.GetComponent<PlayerEquipment>();
            _staff = motor.OwnerId % 2 == 0;
            _startTime = Time.time;
        }

        public PlayerMotor.MoveInput Next(uint tick)
        {
            var input = new PlayerMotor.MoveInput { Aim = _aim };
            if (_run == null || DungeonRuntime.Root == null) return input;
            EnsureNav();

            RunState state = RunState.Instance;
            if (state != null)
            {
                if (_match == 0) _match = state.Match;
                if (state.Match > _match && _stoppedAt < 0f)
                {
                    Debug.Log($"[Bot] dono={_motor.OwnerId} partida nova={state.Match} mochila={LootRules.Describe(_run.Counts())} " +
                              $"pos={_motor.transform.position.x:F1},{_motor.transform.position.z:F1}; {(Once ? "parando" : "jogando de novo")}");
                    _match = state.Match;
                    if (Once) _stoppedAt = Time.time;
                    else ResetForNewMatch();
                }
            }
            if (_stoppedAt >= 0f) return input;

            ManageGear();
            foreach (PlayerHealth p in PlayerHealth.All)
                if (p != null && p != _health && p.IsDead && p.Run != null && Time.time - _startTime > 20f && HasBackpackOrLater()) _sawOtherDie = true;

            if (_health.IsDead)
            {
                if (!_diedOnce) Debug.Log($"[Bot] dono={_motor.OwnerId} morreu ({_goal})");
                if (_goal == "espinhos") _spikeDeath = true;
                _diedOnce = true;
                return input;
            }
            if (_run.IsOut) return input;

            Vector3 pos = _motor.transform.position;

            // 1. Esqueleto perto e alcançável: luta.
            Monster monster = FightTarget(pos);
            if (monster != null)
            {
                SetGoal("lutar");
                Fight(monster, pos, tick, ref input);
                return input;
            }

            // 2. Contêiner de loot perto (baú aberto, restos): F, espera a revelação e pega tudo.
            LootDrop item = NearestDrop(pos, false, 30f);
            if (item != null)
            {
                SetGoal("saquear");
                Loot(item, pos, ref input);
                return input;
            }

            bool keyKnown = RunFloor.DoorOpen;
            foreach (PlayerRun r in PlayerRun.All) keyKnown |= r != null && r.HasKey;

            // 3. Chave na mochila: abre a porta do Tesouro.
            if (_run.HasKey && RunFloor.HasDoor && !RunFloor.DoorOpen)
            {
                SetGoal("porta");
                if (GoTo(RunFloor.DoorOutside, pos, ref input, 0.4f) || Near(InteractKind.Door, pos)) Interact(ref input);
                return input;
            }

            // 4. Sem chave ainda: vai para a sala de Combate e espera as ondas.
            if (!keyKnown)
            {
                SetGoal("sala de combate");
                GoTo(RoomCenter(RoomType.Combat), pos, ref input, 1.5f);
                return input;
            }

            // 5. Baús.
            int chest = PickChest(pos);
            if (chest >= 0)
            {
                SetGoal(RunFloor.Chests[chest].Treasure ? "bau do tesouro" : "bau comum");
                Vector3 c = RunFloor.Chests[chest].Position;
                // Ponto do NavMesh mais perto do baú. O antigo "1,6 m na direção do bot" caía dentro da parede
                // quando o baú fica encostado nela (bots presos no teste de 15 min).
                Vector3 stand = NavMesh.SamplePosition(c, out NavMeshHit standHit, 3f, NavMesh.AllAreas)
                    ? standHit.position
                    : RunFloor.Flat(c) + Vector3.back * 1.6f;
                if (Near(InteractKind.Chest, pos)) Interact(ref input);
                else GoTo(stand, pos, ref input, 0.3f);
                return input;
            }

            // 6. Ímpar: morre nos espinhos com loot (teste da mochila).
            if (!_staff && !_spikeDeath && LootRules.Value(_run.Counts(), LootSettings.Defaults) > 0 &&
                RunFloor.Plates.Count > 0)
            {
                SetGoal("espinhos");
                GoTo(RunFloor.Flat(RunFloor.Plates[0].transform.position), pos, ref input, 0.3f);
                return input;
            }

            // 7. Par: pega a mochila de quem morreu.
            LootDrop backpack = NearestDrop(pos, true, 200f);
            if (_staff && backpack != null)
            {
                SetGoal("mochila");
                Loot(backpack, pos, ref input);
                return input;
            }

            // 8. Extração. O par espera o outro morrer e a mochila ser pega (ou 4 min).
            bool ready = _staff ? (_sawOtherDie && backpack == null) || Time.time - _startTime > 240f : _spikeDeath;
            if (!ready || !RunFloor.HasPortal)
            {
                SetGoal("esperar");
                return input;
            }

            if (Time.time < _leavePortalUntil)
            {
                // Sai do portal no meio da canalização (teste de interrupção).
                SetGoal("sair do portal");
                Vector3 away = RunFloor.Flat(pos - RunFloor.Portal);
                Vector3 dir = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
                input.Move = new Vector2(dir.x, dir.z);
                return input;
            }
            if (_staff && !_interrupted && _run.ExtractProgress > 0.4f)
            {
                _interrupted = true;
                _leavePortalUntil = Time.time + 1.2f;
                Debug.Log($"[Bot] dono={_motor.OwnerId} saindo do portal com {_run.ExtractProgress:P0}");
            }
            SetGoal("portal");
            GoTo(RunFloor.Portal, pos, ref input, 0.4f);
            return input;
        }

        /// <summary>O outro morreu com loot (há mochila no chão) ou já se passaram 90 s.</summary>
        private bool HasBackpackOrLater() => NearestDrop(_motor.transform.position, true, 500f) != null || Time.time - _startTime > 150f;

        private void ResetForNewMatch()
        {
            _diedOnce = false;
            _spikeDeath = false;
            _sawOtherDie = false;
            _interrupted = false;
            _leavePortalUntil = 0f;
            _startTime = Time.time;
            _goal = "";
            _fightTarget = null;
            _pathGoal = new Vector3(float.MaxValue, 0f, 0f);
            _ignored.Clear();
            _looting = null;
        }

        // ---------- Saque e equipamento ----------

        /// <summary>
        /// Mesmo fluxo do jogador: chega perto, F, fica parado enquanto revela, pega o revelado.
        /// Contêiner que não esvazia (mochila cheia) é ignorado depois de 2 s revelado por inteiro.
        /// </summary>
        private void Loot(LootDrop drop, Vector3 pos, ref PlayerMotor.MoveInput input)
        {
            if (drop.Looter == _motor.OwnerId)
            {
                input.Move = Vector2.zero;
                if (_looting != drop)
                {
                    _looting = drop;
                    _fullSince = -1f;
                }
                if (Time.time >= _nextTake && drop.RevealedCount > 0)
                {
                    _nextTake = Time.time + 0.5f;
                    _run.RequestTake(drop, -1);
                }
                if (drop.FullyRevealed)
                {
                    if (_fullSince < 0f) _fullSince = Time.time;
                    else if (Time.time - _fullSince > 2f)
                    {
                        Debug.Log($"[Bot] dono={_motor.OwnerId} deixou \"{drop.Label}\" (não coube)");
                        _ignored.Add(drop);
                        _run.RequestStopLoot(drop);
                    }
                }
                return;
            }
            if (drop.Looter >= 0)
            {
                _ignored.Add(drop); // outro jogador está saqueando
                return;
            }
            float d = (RunFloor.Flat(drop.transform.position) - RunFloor.Flat(pos)).magnitude - (drop.Kind == ContainerKind.Bau ? 0.9f : 0f);
            if (d <= MatchSettings.Defaults.InteractRange - 0.3f && Near(InteractKind.Loot, pos)) Interact(ref input);
            else GoTo(drop.transform.position, pos, ref input, drop.Kind == ContainerKind.Bau ? 1.2f : 0.5f);
        }

        /// <summary>O par usa o cajado (troca pela mochila). Os dois equipam o que acharem de raridade maior.</summary>
        private void ManageGear()
        {
            if (_equipment == null || Time.time < _nextGear) return;
            _nextGear = Time.time + 2f;
            IReadOnlyList<ItemStack> pack = _equipment.Backpack;
            Weapon wanted = _staff ? Weapon.Staff : Weapon.SwordAndShield;
            for (int i = 0; i < pack.Count; i++)
            {
                ItemDefinition def = _equipment.Def(pack[i]);
                if (def == null || def.Kind == ItemKind.Consumivel) continue;
                if (!Loadout.SlotFor(def.Kind, out EquipSlot slot)) continue;
                ItemStack current = _equipment.Equipped(slot);
                ItemDefinition currentDef = _equipment.Def(current);
                bool better;
                if (def.Kind == ItemKind.Arma)
                {
                    if (def.Weapon != wanted) continue;
                    better = currentDef == null || currentDef.Weapon != wanted ||
                             RarityRules.PowerTier(pack[i].Rarity) > RarityRules.PowerTier(current.Rarity);
                }
                else better = current.IsEmpty || RarityRules.PowerTier(pack[i].Rarity) > RarityRules.PowerTier(current.Rarity);
                if (!better) continue;
                Debug.Log($"[Bot] dono={_motor.OwnerId} equipando {_equipment.Catalog.Describe(pack[i])} no lugar de {_equipment.Catalog.Describe(current)}");
                _equipment.RequestEquip(i);
                return;
            }
        }

        private void SetGoal(string goal)
        {
            if (goal == _goal) return;
            _goal = goal;
            Debug.Log($"[Bot] dono={_motor.OwnerId} objetivo={goal} pos={_motor.transform.position.x:F1},{_motor.transform.position.z:F1}");
        }

        private void Interact(ref PlayerMotor.MoveInput input)
        {
            input.Move = Vector2.zero;
            _run.RequestInteract();
        }

        private bool Near(InteractKind kind, Vector3 pos) =>
            PlayerRun.FindTarget(pos, _run.HasKey, MatchSettings.Defaults.InteractRange - 0.3f, out InteractTarget t) && t.Kind == kind;

        private int PickChest(Vector3 pos)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < RunFloor.Chests.Count; i++)
            {
                if (RunFloor.IsChestOpened(i)) continue;
                RunFloor.Chest c = RunFloor.Chests[i];
                if (c.Treasure && !RunFloor.DoorOpen) continue;
                // Cada bot prefere um: o par o do Tesouro, o ímpar o da sala de Armadilhas.
                float score = (RunFloor.Flat(c.Position) - RunFloor.Flat(pos)).magnitude + (c.Treasure == _staff ? 0f : 40f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }

        private LootDrop NearestDrop(Vector3 pos, bool backpack, float maxDistance)
        {
            LootDrop best = null;
            float bestD = maxDistance;
            foreach (LootDrop d in LootDrop.All)
            {
                if (d == null || d.Taken || !d.HasLoot || d.IsBackpack != backpack || _ignored.Contains(d)) continue;
                float dist = (RunFloor.Flat(d.transform.position) - RunFloor.Flat(pos)).magnitude;
                if (dist < bestD)
                {
                    bestD = dist;
                    best = d;
                }
            }
            return best;
        }

        private static Vector3 RoomCenter(RoomType type)
        {
            DungeonLayout layout = DungeonRuntime.Current;
            PlacedRoom r = layout.Rooms[layout.IndexOf(type)];
            Vector3 c = new((r.X + r.Template.Width / 2f) * RoomCatalog.CellSize, 0f, (r.Y + r.Template.Height / 2f) * RoomCatalog.CellSize);
            if (NavMesh.SamplePosition(c, out NavMeshHit hit, 4f, NavMesh.AllAreas)) c = hit.position;
            return c;
        }

        // ---------- Luta ----------

        private Monster FightTarget(Vector3 pos)
        {
            if (Time.time < _fightCheckAt && (_fightTarget == null || !_fightTarget.IsDead)) return _fightTarget;
            _fightCheckAt = Time.time + 0.4f;
            _fightTarget = null;
            float best = 9f;
            foreach (Monster m in Monster.All)
            {
                if (m == null || m.IsDead) continue;
                float d = (RunFloor.Flat(m.transform.position) - RunFloor.Flat(pos)).magnitude;
                if (d >= best) continue;
                // Só luta com quem dá para alcançar andando (não o do Tesouro atrás da porta trancada).
                if (!NavMesh.CalculatePath(Sample(pos), Sample(m.transform.position), NavMesh.AllAreas, _path) ||
                    _path.status != NavMeshPathStatus.PathComplete) continue;
                best = d;
                _fightTarget = m;
            }
            _pathGoal = new Vector3(float.MaxValue, 0f, 0f); // o caminho de antes foi sobrescrito
            return _fightTarget;
        }

        private void Fight(Monster target, Vector3 pos, uint tick, ref PlayerMotor.MoveInput input)
        {
            Vector3 to = RunFloor.Flat(target.transform.position - pos);
            float distance = to.magnitude;
            Vector3 dir = distance > 1e-3f ? to / distance : _motor.transform.forward;
            _aim = new Vector2(dir.x, dir.z);
            input.Aim = _aim;
            input.AimDistance = distance;

            if (_staff)
            {
                if (distance > 7f) GoTo(target.transform.position, pos, ref input, 6f);
                else if (distance < 4.5f) input.Move = -_aim;
                input.Aim = _aim;
                input.Attack = tick % 3 == 0;
                if (tick % 90 == 45) input.UseSlot = 2; // pergaminho de bola de fogo (se tiver)
            }
            else
            {
                input.Block = target.IsWindingUp && distance < 3.5f;
                if (distance > 1.4f && !input.Block) GoTo(target.transform.position, pos, ref input, 1.2f);
                input.Aim = _aim;
                input.Attack = !input.Block && distance < 2.2f && tick % 5 == 0;
            }
            // Habilidades e consumíveis no meio da luta (o servidor recusa o que estiver em recarga).
            if (tick % 120 == 7) input.Armor = true;
            if (tick % 200 == 11) input.Relic = true;
            if (_health.Health < _health.MaxHealth * 0.5f && tick % 30 == 0) input.UseSlot = 1; // poção
            if (tick % 240 == 100) input.Dodge = true;
        }

        // ---------- Caminho ----------

        /// <summary>Anda pelo NavMesh até <paramref name="goal"/>. Verdadeiro quando chegou.</summary>
        private bool GoTo(Vector3 goal, Vector3 pos, ref PlayerMotor.MoveInput input, float stopDistance)
        {
            goal = RunFloor.Flat(goal);
            Vector3 flatPos = RunFloor.Flat(pos);
            if ((flatPos - goal).magnitude <= stopDistance) return true;

            if ((goal - _pathGoal).sqrMagnitude > 0.25f || Time.time >= _repathAt)
            {
                _pathGoal = goal;
                _repathAt = Time.time + 1f;
                _corners.Clear();
                _corner = 0;
                bool found = NavMesh.CalculatePath(Sample(pos), Sample(goal), NavMesh.AllAreas, _path);
                if (found && _path.corners.Length > 0)
                {
                    _corners.AddRange(_path.corners);
                    _corner = 1;
                }
                if (!found || _path.status != NavMeshPathStatus.PathComplete)
                {
                    // Caminho incompleto por muito tempo: o NavMesh pode ter sido montado cedo demais; monta de novo.
                    if (_partialSince < 0f) _partialSince = Time.time;
                    else if (Time.time - _partialSince > 5f)
                    {
                        _navRoot = null;
                        _partialSince = -1f;
                    }
                }
                else _partialSince = -1f;
                if ((!found || _path.status != NavMeshPathStatus.PathComplete) && Time.time >= _nextPathLog)
                {
                    _nextPathLog = Time.time + 5f;
                    Debug.Log($"[Bot] dono={_motor.OwnerId} sem caminho completo ({(found ? _path.status.ToString() : "nenhum")}) de {pos.x:F1},{pos.z:F1} para {goal.x:F1},{goal.z:F1} objetivo={_goal}");
                }
            }

            Vector3 next = goal;
            while (_corner < _corners.Count && (RunFloor.Flat(_corners[_corner]) - flatPos).magnitude < 0.35f) _corner++;
            if (_corner < _corners.Count) next = RunFloor.Flat(_corners[_corner]);
            Vector3 to = next - flatPos;
            if (to.sqrMagnitude < 1e-4f) return false;
            Vector3 dir = to.normalized;
            input.Move = new Vector2(dir.x, dir.z);
            _aim = input.Move;
            input.Aim = _aim;
            return false;
        }

        private static Vector3 Sample(Vector3 p) =>
            NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : p;

        /// <summary>NavMesh só para o bot neste cliente de teste; refeito quando o andar muda ou a porta abre.</summary>
        private static void EnsureNav()
        {
            if (_navRoot == DungeonRuntime.Root && _navDoorOpen == RunFloor.DoorOpen && _nav.valid) return;
            NavMeshDataInstance old = _nav;
            _navRoot = DungeonRuntime.Root;
            _navDoorOpen = RunFloor.DoorOpen;
            _nav = NavBaker.Bake(_navRoot, 0.45f, "Bot");
            NavBaker.Release(old);
        }
    }
}
