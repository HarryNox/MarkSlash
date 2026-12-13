using System;
using UnityEngine;

namespace MarkSlash.Effects
{
    public class EffectPlayer : MonoBehaviour
    {
        [SerializeField] EffectSet effects;

        public event Action<EffectCue, GameObject> Spawned;

        public EffectSet Effects
        {
            get => effects;
            set => effects = value;
        }

        public GameObject Spawn(EffectCue cue, Vector3 position)
        {
            float lifetime = 0f;
            var prefab = effects != null ? effects.Get(cue, out lifetime) : null;
            if (prefab == null)
                return null;
            var instance = Instantiate(prefab, position, Quaternion.identity, transform);
            Destroy(instance, lifetime);
            Spawned?.Invoke(cue, instance);
            return instance;
        }

        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);
        }
    }
}
