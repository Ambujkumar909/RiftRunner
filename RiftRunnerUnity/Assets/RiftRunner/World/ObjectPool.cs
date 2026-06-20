// ============================================================================
// RiftRunner — World / ObjectPool.cs
// A minimal generic pool for prefab Components. Avoids per-wave Instantiate/Destroy
// churn. Inactive instances are kept under a parent transform and reused.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace RiftRunner.World
{
    public sealed class ObjectPool<T> where T : Component
    {
        private readonly T _prefab;
        private readonly Transform _parent;
        private readonly Stack<T> _free = new Stack<T>();

        public ObjectPool(T prefab, Transform parent)
        {
            _prefab = prefab;
            _parent = parent;
        }

        /// <summary>Fetch a (re)activated instance — reused if available, else instantiated.</summary>
        public T Get()
        {
            T inst = _free.Count > 0 ? _free.Pop() : Object.Instantiate(_prefab, _parent);
            // Activation/positioning is the caller's job (WorldEntity.Activate).
            return inst;
        }

        /// <summary>Return an instance to the pool and deactivate it.</summary>
        public void Return(T instance)
        {
            if (instance == null) return;
            instance.gameObject.SetActive(false);
            if (instance.transform.parent != _parent) instance.transform.SetParent(_parent, false);
            _free.Push(instance);
        }
    }
}
