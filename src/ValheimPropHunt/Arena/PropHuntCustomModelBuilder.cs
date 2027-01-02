using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValheimPropHunt.Arena
{
    /// <summary>
    /// Pure-C# parsed OBJ geometry container in Unity Left-Handed coordinate space verbatim
    /// (NO X-negation, NO triangle winding reversal).
    /// </summary>
    public sealed class ParsedPropHuntObjMeshData
    {
        public readonly float[] VerticesX;
        public readonly float[] VerticesY;
        public readonly float[] VerticesZ;
        public readonly float[] UvsX;
        public readonly float[] UvsY;
        public readonly float[] NormalsX;
        public readonly float[] NormalsY;
        public readonly float[] NormalsZ;
        public readonly int[] Triangles;
        public readonly bool HasUvs;
        public readonly bool HasNormals;
        public readonly float MinX;
        public readonly float MaxX;
        public readonly float MinY;
        public readonly float MaxY;
        public readonly float MinZ;
        public readonly float MaxZ;

        public int VertexCount => VerticesX.Length;
        public int TriangleCount => Triangles.Length / 3;

        public ParsedPropHuntObjMeshData(
            float[] verticesX,
            float[] verticesY,
            float[] verticesZ,
            float[] uvsX,
            float[] uvsY,
            float[] normalsX,
            float[] normalsY,
            float[] normalsZ,
            int[] triangles,
            bool hasUvs,
            bool hasNormals,
            float minX,
            float maxX,
            float minY,
            float maxY,
            float minZ,
            float maxZ)
        {
            VerticesX = verticesX;
            VerticesY = verticesY;
            VerticesZ = verticesZ;
            UvsX = uvsX;
            UvsY = uvsY;
            NormalsX = normalsX;
            NormalsY = normalsY;
            NormalsZ = normalsZ;
            Triangles = triangles;
            HasUvs = hasUvs;
            HasNormals = hasNormals;
            MinX = minX;
            MaxX = maxX;
            MinY = minY;
            MaxY = maxY;
            MinZ = minZ;
            MaxZ = maxZ;
        }
    }

    /// <summary>
    /// Zero-ZDO embedded custom 3D model loader for Valheim Prop Hunt architectural centerpieces
    /// (ph_iron_chandelier, ph_feast_table_set, ph_mead_barrel_rack).
    /// All GPU/Unity asset creation is strictly gated behind <see cref="GUIManager.IsHeadless"/> and
    /// marked <see cref="HideFlags.HideAndDontSave"/> so nothing ever leaks into world saves.
    /// </summary>
    public static class PropHuntCustomModelBuilder
    {
        public const string EmbeddedResourcePrefix = "ValheimPropHunt.Assets.CustomModels.";
        public const string IronChandelierModelId = "ph_iron_chandelier";
        public const string FeastTableSetModelId = "ph_feast_table_set";
        public const string MeadBarrelRackModelId = "ph_mead_barrel_rack";
        public const int IronChandelierCandleCount = 8;
        public const float IronChandelierLightIntensity = 2.4f;
        public const float IronChandelierLightRange = 13f;
        public static readonly Color IronChandelierLightColor = new Color(1.0f, 0.6431373f, 0.26666668f, 1f); // #FFA444
        private const float IronChandelierCandleRingRadius = 0.74f;
        private const float IronChandelierCandleTipLocalY = -1.24f;
        private const float IronChandelierLightLocalY = -1.55f;

        private sealed class ChandelierCandleFlicker : MonoBehaviour
        {
            public Light TargetLight;
            public float BaseIntensity = IronChandelierLightIntensity;
            public float PhaseOffset;

            private void Update()
            {
                if (TargetLight == null)
                {
                    return;
                }

                float t = Time.time;
                float wave = Mathf.Sin(t * 5.9f + PhaseOffset) * 0.14f
                           + Mathf.Sin(t * 11.7f + PhaseOffset * 1.6f) * 0.07f;
                TargetLight.intensity = Mathf.Max(BaseIntensity * 0.85f, BaseIntensity + wave);
            }
        }

        public static readonly string[] RequiredEmbeddedAssetFiles =
        {
            "ph_iron_chandelier.obj",
            "ph_iron_chandelier_albedo.png",
            "ph_iron_chandelier_normal.png",
            "ph_iron_chandelier_emission.png",
            "ph_feast_table_set.obj",
            "ph_feast_table_set_albedo.png",
            "ph_feast_table_set_normal.png",
            "ph_feast_table_set_emission.png",
            "ph_mead_barrel_rack.obj",
            "ph_mead_barrel_rack_albedo.png",
            "ph_mead_barrel_rack_normal.png",
            "ph_mead_barrel_rack_emission.png"
        };

        private sealed class CachedModelAssets
        {
            public Mesh Mesh;
            public Texture2D Albedo;
            public Texture2D Normal;
            public Texture2D Emission;
            public Material Material;
        }

        private static readonly Dictionary<string, CachedModelAssets> ModelCache =
            new Dictionary<string, CachedModelAssets>(StringComparer.OrdinalIgnoreCase);
        private static Texture2D _candleGlowTexture;
        private static Material _candleGlowMaterial;

        public static byte[] ReadEmbeddedAssetBytes(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            Assembly asm = typeof(PropHuntCustomModelBuilder).Assembly;
            string fullName = EmbeddedResourcePrefix + fileName.Trim();
            using (Stream stream = asm.GetManifestResourceStream(fullName))
            {
                if (stream == null)
                {
                    return null;
                }

                using (var ms = new MemoryStream((int)Math.Max(256L, stream.Length)))
                {
                    stream.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        public static string ReadEmbeddedAssetText(string fileName)
        {
            byte[] bytes = ReadEmbeddedAssetBytes(fileName);
            if (bytes == null || bytes.Length == 0)
            {
                return null;
            }

            return Encoding.UTF8.GetString(bytes);
        }

        /// <summary>
        /// Parses a Wavefront OBJ file verbatim in Unity Left-Handed coordinate space:
        /// preserves exact (x, y, z) coordinates (NO X-negation) and exact (i0, i1, i2) triangle winding
        /// (NO vertex reversal), welding identical (v, vt, vn) corner tuples.
        /// </summary>
        public static ParsedPropHuntObjMeshData ParseObjText(string objText)
        {
            if (string.IsNullOrWhiteSpace(objText))
            {
                throw new ArgumentException("OBJ text is empty.", nameof(objText));
            }

            var rawVx = new List<float>(512);
            var rawVy = new List<float>(512);
            var rawVz = new List<float>(512);
            var rawU = new List<float>(256);
            var rawV = new List<float>(256);
            var rawNx = new List<float>(512);
            var rawNy = new List<float>(512);
            var rawNz = new List<float>(512);

            var weldedVx = new List<float>(512);
            var weldedVy = new List<float>(512);
            var weldedVz = new List<float>(512);
            var weldedU = new List<float>(512);
            var weldedV = new List<float>(512);
            var weldedNx = new List<float>(512);
            var weldedNy = new List<float>(512);
            var weldedNz = new List<float>(512);
            var triangles = new List<int>(2560);

            var cornerMap = new Dictionary<(int v, int vt, int vn), int>(1024);
            var faceCornerIndices = new List<int>(8);
            bool anyUv = false;
            bool anyNormal = false;
            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;
            float minZ = float.PositiveInfinity;
            float maxZ = float.NegativeInfinity;

            using (var reader = new StringReader(objText))
            {
                string rawLine;
                while ((rawLine = reader.ReadLine()) != null)
                {
                    string line = rawLine.Trim();
                    if (line.Length < 2 || line[0] == '#')
                    {
                        continue;
                    }

                    if (line.StartsWith("v ", StringComparison.Ordinal))
                    {
                        string[] parts = SplitWhitespace(line);
                        if (parts.Length >= 4 &&
                            TryParseFloat(parts[1], out float x) &&
                            TryParseFloat(parts[2], out float y) &&
                            TryParseFloat(parts[3], out float z))
                        {
                            // Unity Left-Handed verbatim: do NOT negate X.
                            rawVx.Add(x);
                            rawVy.Add(y);
                            rawVz.Add(z);
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                            if (z < minZ) minZ = z;
                            if (z > maxZ) maxZ = z;
                        }
                    }
                    else if (line.StartsWith("vt ", StringComparison.Ordinal))
                    {
                        string[] parts = SplitWhitespace(line);
                        if (parts.Length >= 3 &&
                            TryParseFloat(parts[1], out float u) &&
                            TryParseFloat(parts[2], out float v))
                        {
                            rawU.Add(u);
                            rawV.Add(v);
                        }
                    }
                    else if (line.StartsWith("vn ", StringComparison.Ordinal))
                    {
                        string[] parts = SplitWhitespace(line);
                        if (parts.Length >= 4 &&
                            TryParseFloat(parts[1], out float nx) &&
                            TryParseFloat(parts[2], out float ny) &&
                            TryParseFloat(parts[3], out float nz))
                        {
                            rawNx.Add(nx);
                            rawNy.Add(ny);
                            rawNz.Add(nz);
                        }
                    }
                    else if (line.StartsWith("f ", StringComparison.Ordinal))
                    {
                        string[] parts = SplitWhitespace(line);
                        if (parts.Length < 4)
                        {
                            continue;
                        }

                        faceCornerIndices.Clear();
                        for (int p = 1; p < parts.Length; p++)
                        {
                            if (!TryParseObjCorner(
                                    parts[p],
                                    rawVx.Count,
                                    rawU.Count,
                                    rawNx.Count,
                                    out int vi,
                                    out int vti,
                                    out int vni))
                            {
                                continue;
                            }

                            var key = (vi, vti, vni);
                            if (!cornerMap.TryGetValue(key, out int weldedIndex))
                            {
                                weldedIndex = weldedVx.Count;
                                cornerMap[key] = weldedIndex;

                                weldedVx.Add(rawVx[vi]);
                                weldedVy.Add(rawVy[vi]);
                                weldedVz.Add(rawVz[vi]);

                                if (vti >= 0)
                                {
                                    anyUv = true;
                                    weldedU.Add(rawU[vti]);
                                    weldedV.Add(rawV[vti]);
                                }
                                else
                                {
                                    weldedU.Add(0f);
                                    weldedV.Add(0f);
                                }

                                if (vni >= 0)
                                {
                                    anyNormal = true;
                                    weldedNx.Add(rawNx[vni]);
                                    weldedNy.Add(rawNy[vni]);
                                    weldedNz.Add(rawNz[vni]);
                                }
                                else
                                {
                                    weldedNx.Add(0f);
                                    weldedNy.Add(1f);
                                    weldedNz.Add(0f);
                                }
                            }

                            faceCornerIndices.Add(weldedIndex);
                        }

                        // Preserve exact Unity LH clockwise winding verbatim (NO reversal).
                        for (int k = 1; k + 1 < faceCornerIndices.Count; k++)
                        {
                            triangles.Add(faceCornerIndices[0]);
                            triangles.Add(faceCornerIndices[k]);
                            triangles.Add(faceCornerIndices[k + 1]);
                        }
                    }
                }
            }

            if (float.IsInfinity(minX)) minX = 0f;
            if (float.IsInfinity(maxX)) maxX = 0f;
            if (float.IsInfinity(minY)) minY = 0f;
            if (float.IsInfinity(maxY)) maxY = 0f;
            if (float.IsInfinity(minZ)) minZ = 0f;
            if (float.IsInfinity(maxZ)) maxZ = 0f;

            return new ParsedPropHuntObjMeshData(
                weldedVx.ToArray(),
                weldedVy.ToArray(),
                weldedVz.ToArray(),
                weldedU.ToArray(),
                weldedV.ToArray(),
                weldedNx.ToArray(),
                weldedNy.ToArray(),
                weldedNz.ToArray(),
                triangles.ToArray(),
                anyUv,
                anyNormal,
                minX,
                maxX,
                minY,
                maxY,
                minZ,
                maxZ);
        }

        /// <summary>
        /// Creates a zero-ZDO visual (and optionally BoxCollider-backed) instance of an embedded custom 3D model.
        /// Returns null on headless servers or if embedded assets fail to load.
        /// </summary>
        public static GameObject CreateModelInstance(
            string modelId,
            string instanceName,
            Vector3 worldPos,
            Quaternion worldRot,
            Transform parent = null,
            bool addBoxCollider = false)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(modelId))
            {
                return null;
            }

            CachedModelAssets assets = GetOrBuildModelAssets(modelId.Trim());
            if (assets == null || assets.Mesh == null || assets.Material == null)
            {
                return null;
            }

            var go = new GameObject(string.IsNullOrWhiteSpace(instanceName) ? $"PH_{modelId}" : instanceName);
            go.hideFlags = HideFlags.HideAndDontSave;
            if (parent != null)
            {
                go.transform.SetParent(parent, worldPositionStays: false);
            }

            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.transform.localScale = Vector3.one;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = assets.Mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = assets.Material;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            if (addBoxCollider)
            {
                BoxCollider col = go.AddComponent<BoxCollider>();
                Bounds bounds = assets.Mesh.bounds;
                col.center = bounds.center;
                col.size = new Vector3(
                    Mathf.Max(0.1f, bounds.size.x),
                    Mathf.Max(0.1f, bounds.size.y),
                    Mathf.Max(0.1f, bounds.size.z));
            }

            if (string.Equals(modelId.Trim(), IronChandelierModelId, StringComparison.OrdinalIgnoreCase))
            {
                AttachIronChandelierCandleFlamesAndLight(go, worldPos);
            }

            return go;
        }

        private static void AttachIronChandelierCandleFlamesAndLight(GameObject chandelier, Vector3 worldPos)
        {
            if (GUIManager.IsHeadless() || chandelier == null)
            {
                return;
            }

            Material flameMat = GetOrCreateCandleGlowMaterial();

            // Consolidated single ParticleSystem emitting 8 distinct flickering candle flames around the wrought-iron ring
            // (cuts chandelier particle draw calls 8x: from 32 down to 4 across the 4 Great Hall chandeliers).
            var candleObj = new GameObject("CandleFlamesRing");
            candleObj.hideFlags = HideFlags.HideAndDontSave;
            candleObj.transform.SetParent(chandelier.transform, worldPositionStays: false);
            candleObj.transform.localPosition = new Vector3(0f, IronChandelierCandleTipLocalY, 0f);
            candleObj.transform.localRotation = Quaternion.identity;

            ParticleSystem ps = candleObj.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.135f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.86f, 0.42f, 0.96f),
                new Color(1.0f, 0.52f, 0.14f, 0.92f));
            main.maxParticles = 14 * IronChandelierCandleCount;
            main.gravityModifier = -0.05f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 12f * IronChandelierCandleCount;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = IronChandelierCandleRingRadius;
            shape.radiusThickness = 0f;
            shape.arc = 360f;
            shape.arcMode = ParticleSystemShapeMultiModeValue.Loop;
            shape.arcSpread = 1f / IronChandelierCandleCount;
            shape.rotation = new Vector3(90f, 0f, 0f);

            ParticleSystem.VelocityOverLifetimeModule velOverLife = ps.velocityOverLifetime;
            velOverLife.enabled = true;
            velOverLife.space = ParticleSystemSimulationSpace.Local;
            velOverLife.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velOverLife.y = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            velOverLife.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.94f, 0.65f), 0f),
                    new GradientColorKey(new Color(1.0f, 0.62f, 0.18f), 0.55f),
                    new GradientColorKey(new Color(0.95f, 0.28f, 0.04f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.82f, 0.55f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.0f, 1f, 0.25f));

            ParticleSystemRenderer psr = candleObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                if (flameMat != null)
                {
                    psr.sharedMaterial = flameMat;
                }
            }

            // Warm amber downward point light illuminating vaulted ceiling, rafters, and banquet tables below
            var lightObj = new GameObject("ChandelierWarmLight");
            lightObj.hideFlags = HideFlags.HideAndDontSave;
            lightObj.transform.SetParent(chandelier.transform, worldPositionStays: false);
            lightObj.transform.localPosition = new Vector3(0f, IronChandelierLightLocalY, 0f);
            lightObj.transform.localRotation = Quaternion.identity;

            Light warmLight = lightObj.AddComponent<Light>();
            warmLight.type = LightType.Point;
            warmLight.color = IronChandelierLightColor;
            warmLight.range = IronChandelierLightRange;
            warmLight.intensity = IronChandelierLightIntensity;
            warmLight.shadows = LightShadows.None;

            ChandelierCandleFlicker flicker = lightObj.AddComponent<ChandelierCandleFlicker>();
            flicker.TargetLight = warmLight;
            flicker.BaseIntensity = IronChandelierLightIntensity;
            flicker.PhaseOffset = (worldPos.x * 0.37f) + (worldPos.z * 0.23f);
        }

        private static Material GetOrCreateCandleGlowMaterial()
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            if (_candleGlowMaterial != null && _candleGlowTexture != null)
            {
                return _candleGlowMaterial;
            }

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PH_ChandelierCandleGlowTex",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - dist);
                    float alpha = falloff * falloff * falloff;
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _candleGlowTexture = tex;

            Shader shader =
                Shader.Find("Legacy Shaders/Particles/Additive") ??
                Shader.Find("Particles/Standard Unlit") ??
                Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader)
            {
                name = "PH_ChandelierCandleGlowMat",
                hideFlags = HideFlags.HideAndDontSave,
                mainTexture = _candleGlowTexture
            };
            if (mat.HasProperty("_TintColor"))
            {
                mat.SetColor("_TintColor", new Color(1.0f, 0.72f, 0.28f, 0.9f));
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", new Color(1.0f, 0.76f, 0.32f, 0.95f));
            }

            _candleGlowMaterial = mat;
            return _candleGlowMaterial;
        }

        public static void DisposeAll()
        {
            if (GUIManager.IsHeadless())
            {
                ModelCache.Clear();
                return;
            }

            foreach (KeyValuePair<string, CachedModelAssets> kv in ModelCache)
            {
                CachedModelAssets assets = kv.Value;
                if (assets == null)
                {
                    continue;
                }

                if (assets.Material != null)
                {
                    UnityEngine.Object.Destroy(assets.Material);
                    assets.Material = null;
                }

                if (assets.Albedo != null)
                {
                    UnityEngine.Object.Destroy(assets.Albedo);
                    assets.Albedo = null;
                }

                if (assets.Normal != null)
                {
                    UnityEngine.Object.Destroy(assets.Normal);
                    assets.Normal = null;
                }

                if (assets.Emission != null)
                {
                    UnityEngine.Object.Destroy(assets.Emission);
                    assets.Emission = null;
                }

                if (assets.Mesh != null)
                {
                    UnityEngine.Object.Destroy(assets.Mesh);
                    assets.Mesh = null;
                }
            }

            ModelCache.Clear();

            if (_candleGlowMaterial != null)
            {
                UnityEngine.Object.Destroy(_candleGlowMaterial);
                _candleGlowMaterial = null;
            }

            if (_candleGlowTexture != null)
            {
                UnityEngine.Object.Destroy(_candleGlowTexture);
                _candleGlowTexture = null;
            }
        }

        private static CachedModelAssets GetOrBuildModelAssets(string modelId)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            if (ModelCache.TryGetValue(modelId, out CachedModelAssets cached) &&
                cached != null &&
                cached.Mesh != null &&
                cached.Material != null)
            {
                return cached;
            }

            Mesh mesh = BuildMesh(modelId);
            if (mesh == null)
            {
                return null;
            }

            Texture2D albedo = LoadEmbeddedPngTexture(
                modelId + "_albedo.png",
                $"PH_{modelId}_Albedo",
                linear: false);
            Texture2D normal = LoadEmbeddedPngTexture(
                modelId + "_normal.png",
                $"PH_{modelId}_Normal",
                linear: true);
            Texture2D emission = HasEmissiveTexture(modelId)
                ? LoadEmbeddedPngTexture(
                    modelId + "_emission.png",
                    $"PH_{modelId}_Emission",
                    linear: false)
                : null;

            Material mat = BuildMaterial(modelId, albedo, normal, emission);
            if (mat == null)
            {
                UnityEngine.Object.Destroy(mesh);
                if (albedo != null) UnityEngine.Object.Destroy(albedo);
                if (normal != null) UnityEngine.Object.Destroy(normal);
                if (emission != null) UnityEngine.Object.Destroy(emission);
                return null;
            }

            var built = new CachedModelAssets
            {
                Mesh = mesh,
                Albedo = albedo,
                Normal = normal,
                Emission = emission,
                Material = mat
            };
            ModelCache[modelId] = built;
            return built;
        }

        private static Mesh BuildMesh(string modelId)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            string objFile = modelId + ".obj";
            string objText = ReadEmbeddedAssetText(objFile);
            if (string.IsNullOrWhiteSpace(objText))
            {
                Jotunn.Logger.LogWarning($"[ValheimPropHunt] Missing embedded custom model '{objFile}'.");
                return null;
            }

            ParsedPropHuntObjMeshData parsed = ParseObjText(objText);
            if (parsed.VertexCount == 0 || parsed.Triangles.Length == 0)
            {
                Jotunn.Logger.LogWarning($"[ValheimPropHunt] Parsed empty mesh for '{objFile}'.");
                return null;
            }

            int vCount = parsed.VertexCount;
            var vertices = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var normals = new Vector3[vCount];

            for (int i = 0; i < vCount; i++)
            {
                vertices[i] = new Vector3(parsed.VerticesX[i], parsed.VerticesY[i], parsed.VerticesZ[i]);
                uvs[i] = new Vector2(parsed.UvsX[i], parsed.UvsY[i]);
                normals[i] = new Vector3(parsed.NormalsX[i], parsed.NormalsY[i], parsed.NormalsZ[i]);
            }

            var mesh = new Mesh
            {
                name = $"PH_{modelId}_Mesh",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = vertices
            };

            if (parsed.HasUvs)
            {
                mesh.uv = uvs;
            }

            if (parsed.HasNormals)
            {
                mesh.normals = normals;
            }

            mesh.triangles = parsed.Triangles;

            if (!parsed.HasNormals)
            {
                mesh.RecalculateNormals();
            }

            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static bool HasEmissiveTexture(string modelId)
        {
            return string.Equals(modelId, IronChandelierModelId, StringComparison.OrdinalIgnoreCase);
        }

        private static Texture2D LoadEmbeddedPngTexture(string fileName, string texName, bool linear)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            byte[] pngBytes = ReadEmbeddedAssetBytes(fileName);
            if (pngBytes == null || pngBytes.Length == 0)
            {
                Jotunn.Logger.LogWarning($"[ValheimPropHunt] Missing embedded custom texture '{fileName}'.");
                return null;
            }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear: linear)
            {
                name = texName,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Repeat
            };

            if (!ImageConversion.LoadImage(tex, pngBytes, markNonReadable: false))
            {
                UnityEngine.Object.Destroy(tex);
                Jotunn.Logger.LogWarning($"[ValheimPropHunt] ImageConversion.LoadImage failed for '{fileName}'.");
                return null;
            }

            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        private static Material BuildMaterial(
            string modelId,
            Texture2D albedo,
            Texture2D normal,
            Texture2D emission)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            Material mat = CloneValheimPieceMaterial();
            if (mat == null)
            {
                return null;
            }

            mat.name = $"PH_{modelId}_Mat";
            mat.hideFlags = HideFlags.HideAndDontSave;

            if (albedo != null && mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", albedo);
                mat.SetTextureScale("_MainTex", Vector2.one);
                mat.SetTextureOffset("_MainTex", Vector2.zero);
            }

            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", Color.white);
            }

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", Vector2.one);
                mat.SetTextureOffset("_BumpMap", Vector2.zero);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (mat.HasProperty("_BumpScale"))
            {
                mat.SetFloat("_BumpScale", 1.35f);
            }

            if (mat.HasProperty("_RippleDistance"))
            {
                mat.SetFloat("_RippleDistance", 0f);
            }

            if (mat.HasProperty("_ValueNoise"))
            {
                mat.SetFloat("_ValueNoise", 0f);
            }

            if (emission != null)
            {
                if (mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", emission);
                    mat.SetTextureScale("_EmissionMap", Vector2.one);
                    mat.SetTextureOffset("_EmissionMap", Vector2.zero);
                }

                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", new Color(1.0f, 0.56f, 0.18f, 1.0f) * 1.9f);
                    mat.EnableKeyword("_EMISSION");
                }
            }
            else
            {
                if (mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", null);
                }

                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", Color.black);
                }

                mat.DisableKeyword("_EMISSION");
            }

            return mat;
        }

        private static Material CloneValheimPieceMaterial()
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            Material template = TryFindPieceMaterialFromPrefab("wood_pole_log_4")
                ?? TryFindPieceMaterialFromPrefab("piece_table_oak");

            if (template != null)
            {
                return new Material(template);
            }

            Shader shader = Shader.Find("Custom/Piece") ?? Shader.Find("Standard");
            if (shader == null)
            {
                return null;
            }

            return new Material(shader);
        }

        private static Material TryFindPieceMaterialFromPrefab(string prefabName)
        {
            if (ZNetScene.instance == null || string.IsNullOrEmpty(prefabName))
            {
                return null;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabName);
            if (prefab == null)
            {
                return null;
            }

            MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Material fallback = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material candidate = mats[m];
                    if (candidate == null || candidate.shader == null)
                    {
                        continue;
                    }

                    if (string.Equals(candidate.shader.name, "Custom/Piece", StringComparison.Ordinal))
                    {
                        return candidate;
                    }

                    if (fallback == null)
                    {
                        fallback = candidate;
                    }
                }
            }

            return fallback;
        }

        private static string[] SplitWhitespace(string line)
        {
            return line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool TryParseFloat(string raw, out float value)
        {
            return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryParseObjCorner(
            string token,
            int vCount,
            int vtCount,
            int vnCount,
            out int vi,
            out int vti,
            out int vni)
        {
            vi = -1;
            vti = -1;
            vni = -1;

            if (string.IsNullOrEmpty(token))
            {
                return false;
            }

            string[] segs = token.Split('/');
            if (segs.Length == 0 || !TryResolveObjIndex(segs[0], vCount, out vi))
            {
                return false;
            }

            if (segs.Length >= 2 && segs[1].Length > 0)
            {
                TryResolveObjIndex(segs[1], vtCount, out vti);
            }

            if (segs.Length >= 3 && segs[2].Length > 0)
            {
                TryResolveObjIndex(segs[2], vnCount, out vni);
            }

            return true;
        }

        private static bool TryResolveObjIndex(string raw, int count, out int resolved)
        {
            resolved = -1;
            if (count <= 0 || !int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) || idx == 0)
            {
                return false;
            }

            int zeroBased = idx > 0 ? idx - 1 : count + idx;
            if (zeroBased < 0 || zeroBased >= count)
            {
                return false;
            }

            resolved = zeroBased;
            return true;
        }
    }
}
