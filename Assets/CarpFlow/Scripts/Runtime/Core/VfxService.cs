using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Core
{
    /// <summary>Pooled particle spawner driven by <see cref="VfxCatalog"/>.</summary>
    public class VfxService : MonoBehaviour
    {
        private sealed class PooledVfx
        {
            public GameObject Go;
            public ParticleSystem[] Systems;
            public Renderer[] Renderers;
            public int LastSortingOrder = int.MinValue;
        }

        private struct ActiveVfx
        {
            public VfxId Id;
            public PooledVfx Item;
            public float RecycleAt;
        }

        private VfxCatalog _catalog;
        private readonly Dictionary<VfxId, Queue<PooledVfx>> _pool = new();
        private readonly List<ActiveVfx> _active = new(16);

        public void Init(VfxCatalog catalog) => _catalog = catalog;

        public void Spawn(VfxId id, Vector3 position, float scaleMul = 1f)
        {
            var e = _catalog != null ? _catalog.Get(id) : null;
            if (e == null || e.prefab == null) return;

            if (!_pool.TryGetValue(id, out var q)) _pool[id] = q = new Queue<PooledVfx>();
            PooledVfx item = null;
            while (q.Count > 0 && item == null)
            {
                var candidate = q.Dequeue();
                if (candidate != null && candidate.Go != null) item = candidate;
            }
            if (item == null)
            {
                var go = Instantiate(e.prefab, transform);
                item = new PooledVfx
                {
                    Go = go,
                    Systems = go.GetComponentsInChildren<ParticleSystem>(true),
                    Renderers = go.GetComponentsInChildren<Renderer>(true),
                    LastSortingOrder = int.MinValue,
                };
            }

            if (item.LastSortingOrder != e.sortingOrder)
            {
                item.LastSortingOrder = e.sortingOrder;
                var renderers = item.Renderers;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) renderers[i].sortingOrder = e.sortingOrder;
                }
            }

            var tr = item.Go.transform;
            tr.position = new Vector3(position.x, position.y, Mathf.Min(position.z, -1.8f));
            tr.localScale = Vector3.one * (e.scale * scaleMul);
            item.Go.SetActive(true);

            var systems = item.Systems;
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null) continue;
                ps.Clear(true);
                ps.Play(true);
            }

            _active.Add(new ActiveVfx
            {
                Id = id,
                Item = item,
                RecycleAt = Time.time + e.lifetime,
            });
        }

        private void Update()
        {
            if (_active.Count == 0) return;
            float now = Time.time;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var active = _active[i];
                if (now < active.RecycleAt) continue;
                _active.RemoveAt(i);
                var item = active.Item;
                if (item == null || item.Go == null) continue;
                item.Go.SetActive(false);
                if (!_pool.TryGetValue(active.Id, out var q))
                    _pool[active.Id] = q = new Queue<PooledVfx>();
                q.Enqueue(item);
            }
        }
    }

    public static class Vfx
    {
        public static void Spawn(VfxId id, Vector3 pos, float scale = 1f) => Services.Get<VfxService>()?.Spawn(id, pos, scale);
    }
}
