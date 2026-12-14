using System.Collections.Generic;
using Game.Net;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Visual provisório das magias, a partir dos RPCs do servidor (nada aqui muda o jogo):
    /// esferas dos projéteis, círculo da explosão e cone da rajada de gelo.
    /// Um por cena (o builder coloca).
    /// </summary>
    public class MagicFeedback : MonoBehaviour
    {
        [SerializeField] private Material _staffMaterial;
        [SerializeField] private Material _fireballMaterial;
        [SerializeField] private Material _explosionMaterial;
        [SerializeField] private Material _frostMaterial;
        [SerializeField] private Material _arrowMaterial;
        [SerializeField] private float _areaFlashSeconds = 0.35f;

        private struct Flying
        {
            public GameObject Go;
            public Vector3 Direction;
            public float Speed;
            public float Remaining;
        }

        private readonly Dictionary<int, Flying> _flying = new();
        private readonly List<int> _toRemove = new();
        private readonly List<(GameObject go, float until)> _flashes = new();

        private void OnEnable()
        {
            MagicEvents.ProjectileFired += OnFired;
            MagicEvents.ProjectileEnded += OnEnded;
            MagicEvents.FrostCast += OnFrost;
        }

        private void OnDisable()
        {
            MagicEvents.ProjectileFired -= OnFired;
            MagicEvents.ProjectileEnded -= OnEnded;
            MagicEvents.FrostCast -= OnFrost;
        }

        private void OnFired(int id, ProjectileKind kind, Vector3 origin, Vector3 dir, float speed, float maxDistance)
        {
            bool arrow = kind == ProjectileKind.Arrow;
            GameObject go = GameObject.CreatePrimitive(arrow ? PrimitiveType.Cube : PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = $"Projectile {kind}";
            go.transform.position = origin;
            if (arrow)
            {
                // Flecha: haste fina e comprida, virada para onde voa.
                go.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : Vector3.forward);
                go.transform.localScale = new Vector3(0.07f, 0.07f, 0.8f);
            }
            else
            {
                go.transform.localScale = Vector3.one * (kind == ProjectileKind.Fireball ? 0.6f : 0.3f);
            }
            go.GetComponent<MeshRenderer>().sharedMaterial =
                arrow ? _arrowMaterial : kind == ProjectileKind.Fireball ? _fireballMaterial : _staffMaterial;
            if (_flying.TryGetValue(id, out Flying old)) Destroy(old.Go);
            _flying[id] = new Flying { Go = go, Direction = dir.normalized, Speed = speed, Remaining = maxDistance };
        }

        private void OnEnded(int id, ProjectileKind kind, Vector3 point, float radius)
        {
            if (_flying.TryGetValue(id, out Flying f))
            {
                Destroy(f.Go);
                _flying.Remove(id);
            }
            if (radius > 0f) Flash(BuildDisc(point, radius), _explosionMaterial);
        }

        private void OnFrost(Vector3 origin, Vector3 forward, float range, float angle)
        {
            var go = new GameObject("FrostCone");
            go.transform.position = origin + Vector3.up * 0.06f;
            go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            go.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Sector(range, angle, 20);
            Flash(go, _frostMaterial);
        }

        private GameObject BuildDisc(Vector3 center, float radius)
        {
            var go = new GameObject("Explosion");
            go.transform.position = new Vector3(center.x, 0.06f, center.z);
            go.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Sector(radius, 360f, 32);
            return go;
        }

        private void Flash(GameObject go, Material material)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _flashes.Add((go, Time.time + _areaFlashSeconds));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _toRemove.Clear();
            _toRemove.AddRange(_flying.Keys);
            foreach (int id in _toRemove)
            {
                Flying f = _flying[id];
                float step = Mathf.Min(f.Speed * dt, f.Remaining);
                f.Go.transform.position += f.Direction * step;
                f.Remaining -= step;
                // Sem o RPC de fim (pacote perdido), some ao chegar no alcance.
                if (f.Remaining <= 0f)
                {
                    Destroy(f.Go);
                    _flying.Remove(id);
                }
                else
                {
                    _flying[id] = f;
                }
            }

            for (int i = _flashes.Count - 1; i >= 0; i--)
            {
                if (Time.time < _flashes[i].until) continue;
                Destroy(_flashes[i].go);
                _flashes.RemoveAt(i);
            }
        }
    }

    /// <summary>Malhas simples para os efeitos provisórios.</summary>
    public static class MeshUtil
    {
        private static readonly Dictionary<(float, float, int), Mesh> Cache = new();

        /// <summary>Setor plano no chão (XZ), apontando para +Z. 360° vira um disco.</summary>
        public static Mesh Sector(float radius, float angleDegrees, int segments)
        {
            if (Cache.TryGetValue((radius, angleDegrees, segments), out Mesh cached) && cached != null) return cached;

            float half = angleDegrees * 0.5f;
            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(-half, half, i / (float)segments);
                vertices[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            }
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            var mesh = new Mesh { name = "Sector", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Cache[(radius, angleDegrees, segments)] = mesh;
            return mesh;
        }
    }
}
