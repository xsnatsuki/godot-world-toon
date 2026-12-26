using System.Collections.Generic;
using UnityEngine;

namespace Spellscape.World
{
    // Kerangka sistem CityCleft / CityCut / Destructible.
    // STATUS: stub. Pembelahan mesh (slicing) & pembangunan ulang belum diimplementasikan,
    // butuh data mesh kota dari build asli.
    public interface IDestructible
    {
        void ApplyDamage(float amount, Vector3 point);
        void Restore();
    }

    public class Destructible : MonoBehaviour, IDestructible
    {
        public float health = 100f;
        float _maxHealth;
        Vector3 _startPos;
        Quaternion _startRot;

        static readonly List<Destructible> All = new();

        void OnEnable() { All.Add(this); _maxHealth = health; _startPos = transform.position; _startRot = transform.rotation; }
        void OnDisable() => All.Remove(this);

        public void ApplyDamage(float amount, Vector3 point)
        {
            health -= amount;
            if (health <= 0f) gameObject.SetActive(false); // placeholder: nanti diganti pecahan
        }

        public void Restore()
        {
            health = _maxHealth;
            transform.SetPositionAndRotation(_startPos, _startRot);
            gameObject.SetActive(true);
        }

        public static void RestoreAll()
        {
            foreach (var d in All.ToArray()) d.Restore();
        }
    }

    public static class CityDestruction
    {
        // CityCleft: belah garis kota dari titik A ke B (TODO: slicing mesh).
        public static void Cleft(Vector3 a, Vector3 b) { /* TODO */ }

        // CityCut: potong area melingkar (TODO).
        public static void Cut(Vector3 center, float radius) { /* TODO */ }

        public static void RestoreAll() => Destructible.RestoreAll();
    }
}
