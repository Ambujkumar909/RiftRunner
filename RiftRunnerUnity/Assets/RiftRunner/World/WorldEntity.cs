// ============================================================================
// RiftRunner — World / WorldEntity.cs
// Base for every pooled track entity (obstacles, shards, powerups). Collision is
// LOGICAL: the world drives entities toward the player along -Z; when an entity's
// z crosses the player plane (z<=0) the world calls OnCrossPlayer exactly once.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.World
{
    public abstract class WorldEntity : MonoBehaviour
    {
        public Lane Lane { get; protected set; }
        public Dimension Dimension { get; protected set; }

        /// <summary>Set true once OnCrossPlayer has fired so we evaluate exactly once.</summary>
        public bool Resolved { get; set; }

        // Cached renderer for ghost (non-solid / other-dimension) visuals.
        private Renderer _renderer;
        private Color _solidColor;
        private bool _cachedColor;

        protected virtual void Awake()
        {
            CacheRenderer();
        }

        private void CacheRenderer()
        {
            if (_renderer != null) return;
            _renderer = GetComponentInChildren<Renderer>();
            if (_renderer != null && !_cachedColor)
            {
                _solidColor = _renderer.sharedMaterial != null ? _renderer.sharedMaterial.color : Color.white;
                _cachedColor = true;
            }
        }

        /// <summary>(Re)initialize a (possibly pooled) entity for a fresh spawn.</summary>
        public virtual void Activate(Lane lane, Dimension dimension, float startZ)
        {
            Lane = lane;
            Dimension = dimension;
            Resolved = false;

            // Position: lanes spread on X, entity starts ahead on Z. Y kept as prefab default.
            Vector3 p = transform.position;
            p.x = LaneToX(lane);
            p.z = startZ;
            transform.position = p;

            gameObject.SetActive(true);

            // Refresh ghost visuals against whatever dimension is currently active.
            var dim = Game.Get<IDimensionService>();
            OnDimensionChanged(dim != null ? dim.Current : Dimension);
        }

        /// <summary>Maps a lane to its world X using the shared lane width.</summary>
        protected static float LaneToX(Lane lane)
        {
            // Center lane at x=0; Left negative, Right positive.
            return ((int)lane - 1) * Constants.LaneWidth;
        }

        /// <summary>Called once when this entity's z passes the player plane (z<=0).</summary>
        public abstract void OnCrossPlayer(IPlayerService player);

        /// <summary>Update ghost visuals when the active dimension changes. When this
        /// entity is not solid (it lives in the other dimension) it renders faded.</summary>
        public virtual void OnDimensionChanged(Dimension current)
        {
            CacheRenderer();
            if (_renderer == null) return;

            bool solid = CollisionRules.IsSolid(Dimension, current);
            var mat = _renderer.material; // instance (not shared) so we can fade per-entity
            if (mat == null) return;

            Color c = _solidColor;
            c.a = solid ? 1f : 0.28f; // ghost = faded pass-through
            mat.color = c;
        }
    }
}
