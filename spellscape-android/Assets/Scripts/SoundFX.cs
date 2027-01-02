using System;
using System.Collections.Generic;
using UnityEngine;

// SoundFX ----------------------------------------------------------------------
// Tiny synthesised sound effects — no audio files shipped in the APK.
// A handful of short sine/noise clips are generated once at boot and played
// through a small AudioSource pool. Cheap, and it gives every spell, blink,
// scan ping and boss death its own voice.
public class SoundFX : MonoBehaviour
{
    private static SoundFX _instance;
    public static SoundFX Instance { get { return _instance; } }

    public float Volume = 0.8f;

    private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    private readonly List<AudioSource> _pool = new List<AudioSource>();
    private float _lastHitSound = -1f;

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
        Volume = PlayerPrefs.GetFloat("spellscape_vol", 0.8f);
        for (int i = 0; i < 8; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            _pool.Add(src);
        }
        BuildClips();
    }

    public void SetVolume(float v)
    {
        Volume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat("spellscape_vol", Volume);
    }

    private AudioClip Tone(string name, float duration, float f0, float f1, float vol, bool square = false)
    {
        int rate = 22050;
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * rate));
        var data = new float[n];
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float frac = i / (float)n;
            float freq = Mathf.Lerp(f0, f1, frac);
            phase += freq / rate;
            double s = square ? (phase % 1.0 < 0.5 ? 1.0 : -1.0) * 0.6 : Math.Sin(phase * Math.PI * 2.0);
            float env = Mathf.Exp(-3.2f * frac) * (1f - frac * 0.25f);
            data[i] = (float)(s * vol * env);
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private AudioClip Noise(string name, float duration, float vol, float smooth)
    {
        int rate = 22050;
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * rate));
        var data = new float[n];
        var rnd = new System.Random(name.GetHashCode());
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float frac = i / (float)n;
            float white = (float)(rnd.NextDouble() * 2.0 - 1.0);
            prev = prev * smooth + white * (1f - smooth);
            float env = Mathf.Exp(-3.5f * frac);
            data[i] = prev * vol * env;
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void BuildClips()
    {
        _clips["cast_bolt"] = Tone("cast_bolt", 0.16f, 880f, 430f, 0.5f);
        _clips["cast_orb"] = Tone("cast_orb", 0.34f, 230f, 85f, 0.85f);
        _clips["cast_fan"] = Noise("cast_fan", 0.14f, 0.5f, 0.45f);
        _clips["cast_beam"] = Tone("cast_beam", 0.24f, 1400f, 320f, 0.55f, true);
        _clips["cast_wave"] = Tone("cast_wave", 0.4f, 170f, 60f, 0.9f, true);
        _clips["cast_bloom"] = Tone("cast_bloom", 0.36f, 520f, 990f, 0.6f);
        _clips["cast_frost"] = Noise("cast_frost", 0.5f, 0.8f, 0.15f);
        _clips["scan"] = Tone("scan", 0.34f, 1320f, 1320f, 0.55f);
        _clips["hit"] = Noise("hit", 0.12f, 0.65f, 0.55f);
        _clips["boom"] = Noise("boom", 0.42f, 1f, 0.75f);
        _clips["blink"] = Tone("blink", 0.18f, 1750f, 2450f, 0.5f);
        _clips["takeoff"] = Tone("takeoff", 0.3f, 330f, 880f, 0.5f);
        _clips["click"] = Tone("click", 0.06f, 920f, 700f, 0.35f);
        _clips["die"] = Tone("die", 0.8f, 420f, 42f, 0.8f, true);
        _clips["boss"] = Tone("boss", 0.3f, 190f, 115f, 0.55f, true);
        _clips["restore"] = Tone("restore", 0.5f, 440f, 880f, 0.6f);
        _clips["heal"] = Tone("heal", 0.4f, 660f, 1180f, 0.55f);
        _clips["waygate"] = Tone("waygate", 0.42f, 290f, 1520f, 0.6f);
    }

    public static void Play(string kind)
    {
        if (_instance == null) return;
        _instance.PlayInternal(kind);
    }

    public static void PlayCast(SpellKind kind)
    {
        if (_instance == null) return;
        string clip;
        switch (kind)
        {
            case SpellKind.Bolt: clip = "cast_bolt"; break;
            case SpellKind.Orb: clip = "cast_orb"; break;
            case SpellKind.ShurikenFan: clip = "cast_fan"; break;
            case SpellKind.PierceBeam: clip = "cast_beam"; break;
            case SpellKind.SwordWave: clip = "cast_wave"; break;
            case SpellKind.BloomArc: clip = "cast_bloom"; break;
            case SpellKind.Scan: clip = "scan"; break;
            case SpellKind.FrostNova: clip = "cast_frost"; break;
            case SpellKind.GenesisTide: clip = "restore"; break;
            case SpellKind.Waygate: clip = "waygate"; break;
            case SpellKind.EarthInvert: clip = "boom"; break;
            default: clip = "cast_bolt"; break;
        }
        _instance.PlayInternal(clip);
    }

    private void PlayInternal(string kind)
    {
        if (kind == "hit")
        {
            if (Time.time - _lastHitSound < 0.05f) return;
            _lastHitSound = Time.time;
        }
        AudioClip clip;
        if (!_clips.TryGetValue(kind, out clip)) return;
        AudioSource src = null;
        for (int i = 0; i < _pool.Count; i++)
        {
            if (!_pool[i].isPlaying) { src = _pool[i]; break; }
        }
        if (src == null) src = _pool[0];
        src.clip = clip;
        src.volume = Volume;
        src.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
        src.Play();
    }
}
