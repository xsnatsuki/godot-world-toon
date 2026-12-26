using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// ProceduralFactory -----------------------------------------------------------
// All geometry / materials / textures in Spellscape Android are generated at
// runtime from shared primitives and a handful of tiny canvas textures.
// This keeps the project asset-free (opens anywhere, no missing references),
// keeps draw calls low on mid-range phones, and avoids the heavy shader /
// VFX load of the original WebGL build.
public static class ProceduralFactory
{
    private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
    private static readonly List<Material> _allMaterials = new List<Material>();
    private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
    private static readonly Dictionary<PrimitiveType, Mesh> PrimMeshCache = new Dictionary<PrimitiveType, Mesh>();
    private static Font _builtinFont;
    private static Font _fontJa;
    private static Font _fontZh;
    private static Sprite _circleSprite;
    private static Mesh _coneMesh;
    private static Mesh _torusMesh;

    // ------------------------------------------------------------ shaders / materials
    private static Shader FindShader(string[] candidates)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            Shader s = Shader.Find(candidates[i]);
            if (s != null) return s;
        }
        return null;
    }

    private static void ApplyColor(Material m, Color c)
    {
        if (m.HasProperty("_Color")) m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_EmissionColor"))
        {
            // Kept dark by default; emissive materials opt in via Mat().
            m.SetColor("_EmissionColor", Color.black);
        }
    }

    public static Material Mat(Color c, bool unlit = false, float emissiveIntensity = 0f)
    {
        string key = "M|" + unlit + "|" + emissiveIntensity.ToString("F1") + "|" + ColKey(c);
        Material m;
        if (MatCache.TryGetValue(key, out m)) return m;

        Shader sh = unlit
            ? FindShader(new[] { "Unlit/Color", "Mobile/Unlit", "Sprites/Default", "Universal Render Pipeline/Unlit", "Standard" })
            : FindShader(new[] { "Universal Render Pipeline/Lit", "Standard", "Legacy Shaders/Diffuse", "Mobile/Diffuse", "VertexLit" });
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh);
        m.name = "Mat_" + key.GetHashCode();
        ApplyColor(m, c);
        if (emissiveIntensity > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(c.r * emissiveIntensity, c.g * emissiveIntensity, c.b * emissiveIntensity, 1f));
        }
        MatCache[key] = m;
        RegisterMaterial(m);
        return m;
    }

    public static Material MatAlpha(Color c, float alpha, bool unlit = false)
    {
        Color col = new Color(c.r, c.g, c.b, alpha);
        string key = "MA|" + unlit + "|" + ColKey(col);
        Material m;
        if (MatCache.TryGetValue(key, out m)) return m;

        Shader sh = unlit
            ? FindShader(new[] { "Unlit/Transparent", "Unlit/Color", "Mobile/Unlit", "Universal Render Pipeline/Unlit", "Standard" })
            : FindShader(new[] { "Universal Render Pipeline/Lit", "Standard", "Legacy Shaders/Diffuse", "Mobile/Diffuse" });
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh);
        m.name = "MatA_" + key.GetHashCode();
        ApplyColor(m, col);
        try
        {
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 3f); // Standard: Fade
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        catch (Exception) { /* shader variants without these properties still render opaque-ish */ }
        MatCache[key] = m;
        RegisterMaterial(m);
        return m;
    }

    /// A non-cached material suitable for per-instance fading (effects, pulses).
    public static Material UniqueMat(Color c, bool unlit = true)
    {
        Shader sh = FindShader(unlit
            ? new[] { "Unlit/Transparent", "Unlit/Color", "Mobile/Unlit", "Standard" }
            : new[] { "Standard", "Mobile/Diffuse" });
        if (sh == null) sh = Shader.Find("Standard");
        Material m = new Material(sh);
        ApplyColor(m, c);
        if (m.HasProperty("_Mode"))
        {
            try { m.SetFloat("_Mode", 3f); m.EnableKeyword("_ALPHABLEND_ON"); m.renderQueue = (int)RenderQueue.Transparent; }
            catch (Exception) { }
        }
        RegisterMaterial(m);
        return m;
    }

    /// A non-cached lit material (for things whose colour changes individually, e.g. the hero).
    public static Material UniqueLitMat(Color c)
    {
        Shader sh = FindShader(new[] { "Universal Render Pipeline/Lit", "Standard", "Mobile/Diffuse", "Legacy Shaders/Diffuse" });
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh);
        ApplyColor(m, c);
        RegisterMaterial(m);
        return m;
    }

    private static string ColKey(Color c)
    {
        return c.r.ToString("F2") + "," + c.g.ToString("F2") + "," + c.b.ToString("F2") + "," + c.a.ToString("F2");
    }

    // ------------------------------------------------------------ registry (shader warmup)
    private static void RegisterMaterial(Material m)
    {
        if (m != null) _allMaterials.Add(m);
    }

    /// Every material created so far (shared + unique). The loading screen
    /// renders each one once so shader programs compile up front, spread
    /// over frames with a real counter, instead of stalling first gameplay.
    public static List<Material> AllMaterialsSnapshot()
    {
        var copy = new List<Material>(_allMaterials.Count);
        for (int i = 0; i < _allMaterials.Count; i++)
            if (_allMaterials[i] != null) copy.Add(_allMaterials[i]);
        return copy;
    }

    /// Creates the cached shared assets (fonts, circle sprite, representative
    /// materials) during the loading data stage so nothing hitches later.
    public static void PrewarmData()
    {
        CircleSprite();
        FontFor(0);
        FontFor(1);
        FontFor(2);
        Mat(new Color(0.5f, 0.5f, 0.5f));
        Mat(new Color(0.5f, 0.5f, 0.5f), true);
        MatAlpha(new Color(1f, 1f, 1f), 0.5f);
        MatWithTexture(WindowTexture(1), Color.white);
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null) RegisterMaterial(new Material(skyShader));
    }

    // ------------------------------------------------------------ textures
    private static void FillRect(Texture2D tex, int x, int y, int w, int h, Color c)
    {
        for (int yy = y; yy < y + h; yy++)
        for (int xx = x; xx < x + w; xx++)
        {
            if (xx < 0 || yy < 0 || xx >= tex.width || yy >= tex.height) continue;
            tex.SetPixel(xx, yy, c);
        }
    }

    /// Near-white facade with dark / lit windows. Tint it via the material colour.
    public static Texture2D WindowTexture(int seed)
    {
        var rnd = new System.Random(seed);
        var tex = new Texture2D(128, 256, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        FillRect(tex, 0, 0, 128, 256, new Color(0.92f, 0.92f, 0.92f, 1f));
        for (int row = 0; row < 9; row++)
        for (int col = 0; col < 5; col++)
        {
            Color wc = rnd.NextDouble() < 0.22
                ? new Color(1f, 0.82f, 0.45f, 1f)
                : new Color(0.16f, 0.22f, 0.32f, 1f);
            FillRect(tex, 10 + col * 23, 12 + row * 26, 14, 17, wc);
        }
        tex.Apply(false);
        tex.name = "WindowTex_" + seed;
        return tex;
    }

    public static Texture2D GroundTexture(Color baseColor, int seed)
    {
        var rnd = new System.Random(seed);
        var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        FillRect(tex, 0, 0, 256, 256, baseColor);
        for (int i = 0; i < 1600; i++)
        {
            float f = 0.82f + (float)rnd.NextDouble() * 0.36f;
            Color c = new Color(Mathf.Clamp01(baseColor.r * f), Mathf.Clamp01(baseColor.g * f), Mathf.Clamp01(baseColor.b * f), 1f);
            FillRect(tex, rnd.Next(256), rnd.Next(256), 2, 2, c);
        }
        for (int i = 0; i < 26; i++)
        {
            Color c = new Color(baseColor.r * 0.65f, baseColor.g * 0.65f, baseColor.b * 0.65f, 1f);
            FillRect(tex, rnd.Next(250), rnd.Next(250), 5 + rnd.Next(10), 2, c);
        }
        tex.Apply(false);
        tex.name = "GroundTex_" + seed;
        return tex;
    }

    public static Texture2D StormTexture()
    {
        var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        FillRect(tex, 0, 0, 128, 128, new Color(1f, 1f, 1f, 0.55f));
        for (int i = 0; i < 8; i++)
            for (int y = 0; y < 128; y++)
                tex.SetPixel((i * 16 + y / 3) % 128, y, new Color(0.35f, 0.5f, 0.75f, 0.75f));
        tex.Apply(false);
        tex.name = "StormTex";
        return tex;
    }

    public static Material MatWithTexture(Texture2D tex, Color tint, float repeat = 1f)
    {
        string key = "MT|" + tex.GetInstanceID() + "|" + ColKey(tint) + "|" + repeat.ToString("F1");
        Material m;
        if (MatCache.TryGetValue(key, out m)) return m;
        Shader sh = FindShader(new[] { "Universal Render Pipeline/Lit", "Standard", "Mobile/Diffuse" });
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh) { name = "MatTex_" + tex.name };
        m.mainTexture = tex;
        if (repeat != 1f) m.mainTextureScale = new Vector2(repeat, repeat);
        ApplyColor(m, tint);
        MatCache[key] = m;
        RegisterMaterial(m);
        return m;
    }

    // ------------------------------------------------------------ fonts / sprites
    public static Font FontFor(int lang)
    {
        if (lang == 1)
        {
            if (_fontJa == null)
                _fontJa = Font.CreateDynamicFontFromOSFont(new[] { "Noto Sans CJK JP", "Noto Sans JP", "Yu Gothic", "Meiryo", "Hiragino Sans", "TakaoGothic" }, 16)
                          ?? BuiltinFont();
            return _fontJa;
        }
        if (lang == 2)
        {
            if (_fontZh == null)
                _fontZh = Font.CreateDynamicFontFromOSFont(new[] { "Noto Sans CJK SC", "Noto Sans SC", "Microsoft YaHei", "PingFang SC", "SimHei" }, 16)
                          ?? BuiltinFont();
            return _fontZh;
        }
        return BuiltinFont();
    }

    private static Font BuiltinFont()
    {
        if (_builtinFont != null) return _builtinFont;
        try { _builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { _builtinFont = null; }
        if (_builtinFont == null)
        {
            try { _builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception) { _builtinFont = null; }
        }
        if (_builtinFont == null)
            _builtinFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "DejaVu Sans" }, 16);
        return _builtinFont;
    }

    public static Sprite CircleSprite()
    {
        if (_circleSprite != null) return _circleSprite;
        var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        for (int y = 0; y < 128; y++)
        for (int x = 0; x < 128; x++)
        {
            float dx = x - 64f, dy = y - 64f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 64f;
            float a = d >= 1f ? 0f : Mathf.SmoothStep(1f, 0.85f, d);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply(false);
        _circleSprite = Sprite.Create(tex, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));
        return _circleSprite;
    }

    // ------------------------------------------------------------ primitive meshes
    public static Mesh PrimitiveMesh(PrimitiveType type)
    {
        Mesh m;
        if (PrimMeshCache.TryGetValue(type, out m)) return m;
        var go = GameObject.CreatePrimitive(type);
        m = go.GetComponent<MeshFilter>().sharedMesh;
        PrimMeshCache[type] = m;
#if UNITY_EDITOR
        UnityEngine.Object.DestroyImmediate(go);
#else
        UnityEngine.Object.Destroy(go);
#endif
        return m;
    }

    public static Mesh ConeMesh()
    {
        if (_coneMesh != null) return _coneMesh;
        const int seg = 14;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        verts.Add(new Vector3(0f, 0.5f, 0f)); // apex index 0
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
        }
        int centre = verts.Count;
        verts.Add(new Vector3(0f, -0.5f, 0f));
        for (int i = 0; i < seg; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % seg;
            tris.Add(0); tris.Add(b); tris.Add(a);
            tris.Add(centre); tris.Add(a); tris.Add(b);
        }
        var mesh = new Mesh { name = "ConeMesh" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        _coneMesh = mesh;
        return mesh;
    }

    public static Mesh TorusMesh(float radius = 1f, float tube = 0.12f)
    {
        string key = "torus|" + radius.ToString("F2") + "|" + tube.ToString("F2");
        Mesh cached;
        if (MeshCache.TryGetValue(key, out cached)) return cached;
        const int ringSeg = 28, tubeSeg = 10;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i <= ringSeg; i++)
        {
            float u = i * Mathf.PI * 2f / ringSeg;
            for (int j = 0; j <= tubeSeg; j++)
            {
                float v = j * Mathf.PI * 2f / tubeSeg;
                float cx = (radius + tube * Mathf.Cos(v)) * Mathf.Cos(u);
                float cy = (radius + tube * Mathf.Cos(v)) * Mathf.Sin(u);
                float cz = tube * Mathf.Sin(v);
                verts.Add(new Vector3(cx, cy, cz));
                normals.Add(new Vector3(Mathf.Cos(v) * Mathf.Cos(u), Mathf.Cos(v) * Mathf.Sin(u), Mathf.Sin(v)).normalized);
                uvs.Add(new Vector2(i / (float)ringSeg, j / (float)tubeSeg));
            }
        }
        for (int i = 0; i < ringSeg; i++)
        for (int j = 0; j < tubeSeg; j++)
        {
            int a = i * (tubeSeg + 1) + j;
            int b = a + tubeSeg + 1;
            tris.Add(a); tris.Add(b); tris.Add(a + 1);
            tris.Add(b); tris.Add(b + 1); tris.Add(a + 1);
        }
        var mesh = new Mesh { name = "TorusMesh" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        MeshCache[key] = mesh;
        return mesh;
    }

    /// One merged mesh of crossed grass blades (a whole GrassSea patch = 1 draw call).
    public static Mesh GrassFieldMesh(int bladeCount, float radius, float avoidRadius, Vector3 centre, int seed)
    {
        var rnd = new System.Random(seed);
        var verts = new List<Vector3>(bladeCount * 6);
        var tris = new List<int>(bladeCount * 6);
        var normals = new List<Vector3>(bladeCount * 6);
        int vi = 0;
        for (int i = 0; i < bladeCount; i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = Mathf.Sqrt((float)rnd.NextDouble()) * radius;
            if (r < avoidRadius) continue;
            var p = centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            float h = 0.45f + (float)rnd.NextDouble() * 0.55f;
            float yaw = (float)rnd.NextDouble() * Mathf.PI;
            var lean = new Vector3((float)rnd.NextDouble() - 0.5f, 0f, (float)rnd.NextDouble() - 0.5f);
            for (int k = 0; k < 2; k++)
            {
                float ay = yaw + k * Mathf.PI * 0.5f;
                var dir = new Vector3(Mathf.Cos(ay), 0f, Mathf.Sin(ay));
                var tip = p + lean * h * 0.4f + Vector3.up * h;
                verts.Add(p - dir * 0.05f); verts.Add(p + dir * 0.05f); verts.Add(tip);
                normals.Add(Vector3.up); normals.Add(Vector3.up); normals.Add(Vector3.up);
                tris.Add(vi); tris.Add(vi + 1); tris.Add(vi + 2);
                vi += 3;
            }
        }
        var mesh = new Mesh { name = "GrassField" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        return mesh;
    }

    // ------------------------------------------------------------ object builders
    private static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3 rot, bool collide, bool castShadow, bool isStatic)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = rot;
        go.transform.localScale = scale;
        var rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            rend.receiveShadow = true;
        }
        var col = go.GetComponent<Collider>();
        if (col != null) col.enabled = collide;
        if (isStatic) go.isStatic = true;
        return go;
    }

    public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 rot = default(Vector3), bool collide = true, bool castShadow = true, bool isStatic = false)
    {
        return Prim(parent, name, PrimitiveType.Cube, pos, size, mat, rot, collide, castShadow, isStatic);
    }

    public static GameObject Sphere(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collide = false, bool castShadow = true, bool isStatic = false)
    {
        return Prim(parent, name, PrimitiveType.Sphere, pos, size, mat, Vector3.zero, collide, castShadow, isStatic);
    }

    /// size = (diameter, height, diameter) — the cylinder primitive is 1 x 2 x 1.
    public static GameObject Cylinder(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 rot = default(Vector3), bool collide = true, bool castShadow = true, bool isStatic = false)
    {
        return Prim(parent, name, PrimitiveType.Cylinder, pos, new Vector3(size.x, size.y * 0.5f, size.z), mat, rot, collide, castShadow, isStatic);
    }

    /// size = (diameter, height, diameter). There is no cone PrimitiveType, so this uses a generated mesh.
    public static GameObject Cone(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 rot = default(Vector3), bool collide = true, bool castShadow = true, bool isStatic = false)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = rot;
        go.transform.localScale = size;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = ConeMesh();
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        rend.receiveShadow = true;
        if (collide)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = ConeMesh();
        }
        if (isStatic) go.isStatic = true;
        return go;
    }

    public static GameObject Torus(Transform parent, string name, Vector3 pos, float radius, float tube, Material mat, Vector3 rot = default(Vector3), bool collide = false, bool isStatic = false)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = rot;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = TorusMesh(radius, tube);
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadow = false;
        if (collide)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = TorusMesh(radius, tube);
        }
        if (isStatic) go.isStatic = true;
        return go;
    }

    public static GameObject MeshObject(Transform parent, string name, Vector3 pos, Material mat, Mesh mesh, bool collide = false, bool castShadow = false, bool isStatic = true)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        rend.receiveShadow = true;
        if (collide)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }
        if (isStatic) go.isStatic = true;
        return go;
    }

    public static void SetCollidersEnabled(GameObject root, bool enabled)
    {
        var cols = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = enabled;
    }

    public static void SetShadows(GameObject root, bool on)
    {
        var rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
            rends[i].shadowCastingMode = on && !(rends[i] is ParticleSystemRenderer) ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }
}
