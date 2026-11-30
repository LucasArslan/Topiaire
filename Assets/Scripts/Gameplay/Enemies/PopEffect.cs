using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Effet greybox de destruction : quelques cubes qui jaillissent puis rétrécissent (0,6 s). Sans asset ;
    /// à remplacer par des particules quand les assets seront choisis (CdC §9).
    /// </summary>
    public sealed class PopEffect : MonoBehaviour
    {
        private const float Life = 0.6f;
        private Transform[] _bits;
        private Vector3[] _velocity;
        private float _age;

        public static void Spawn(Vector3 position, Color color, int count = 8)
        {
            var root = new GameObject("Pop");
            root.transform.position = position + new Vector3(0, 0, -0.4f);
            var fx = root.AddComponent<PopEffect>();
            fx._bits = new Transform[count];
            fx._velocity = new Vector3[count];
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            for (int i = 0; i < count; i++)
            {
                GameObject bit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bit.GetComponent<Collider>());
                bit.transform.SetParent(root.transform, false);
                bit.transform.localScale = Vector3.one * 0.15f;
                bit.GetComponent<MeshRenderer>().SetPropertyBlock(block);
                fx._bits[i] = bit.transform;
                float a = (i + Random.value * 0.5f) * Mathf.PI * 2f / count;
                fx._velocity[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Random.Range(2.5f, 4.5f);
            }
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float k = 1f - _age / Life;
            if (k <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            for (int i = 0; i < _bits.Length; i++)
            {
                _bits[i].localPosition += _velocity[i] * Time.deltaTime;
                _bits[i].Rotate(0f, 0f, 540f * Time.deltaTime);
                _bits[i].localScale = Vector3.one * (0.15f * k);
            }
        }
    }
}
