using System.Collections.Generic;
using UnityEngine;

namespace Game.Billiards.Skills
{
    /// <summary>Hiệu ứng hình ảnh dùng chung cho Tuyệt Kỹ (đường sáng, vòng tròn, lưới băng gồ ghề).</summary>
    public static class SkillFx
    {
        private static readonly Dictionary<int, Material> unlitCache = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> alphaCache = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> smokeTintedCache = new Dictionary<int, Material>();
        private static readonly Dictionary<string, Mesh> sharedMeshCache = new Dictionary<string, Mesh>();

        /// <summary>
        /// Tự động giải phóng đối tượng Mesh sinh động (unmanaged VRAM/RAM) ngay khi GameObject hiệu ứng bị hủy,
        /// ngăn chặn rò rỉ bộ nhớ Mesh qua nhiều ván Đấu Tuyệt Kỹ liên tiếp.
        /// </summary>
        private sealed class ProceduralMeshOwner : MonoBehaviour
        {
            public Mesh OwnedMesh;

            private void OnDestroy()
            {
                if (OwnedMesh != null)
                {
                    Destroy(OwnedMesh);
                    OwnedMesh = null;
                }
            }
        }

        public static void AttachOwnedMesh(GameObject owner, Mesh dynamicMesh)
        {
            if (owner == null || dynamicMesh == null) return;
            var guard = owner.AddComponent<ProceduralMeshOwner>();
            guard.OwnedMesh = dynamicMesh;
        }
        private static Material crystalVertexColorMat;
        private static Material smokeCloudMat;
        private static Texture2D smokeCloudTex;
        private static Material brakeRotorMat;
        private static Texture2D brakeRotorTex;
        private static Material oracleEyeMat;
        private static Texture2D oracleEyeTex;
        private static Material oracleRuneMat;
        private static Texture2D oracleRuneTex;
        private static Material oracleScratchRuneMat;
        private static Texture2D oracleScratchRuneTex;
        private static Material oracleNearMissRuneMat;
        private static Texture2D oracleNearMissRuneTex;
        private static Material gwBaseNebulaMat;
        private static Material gwInnerSwirlMat;
        private static Material gwRunicRimMat;
        private static Material gwBallRippleMat;
        private static Material odRailgunHaloMat;
        private static Material odContactFlashMat;
        private static Material odSparkParticleMat;
        private static Texture2D odSparkParticleTex;
        private static Material snIonReactorBaseMat;
        private static Material snOrbitalReticleMat;
        private static Material snGeodesicDomeMat;
        private static Material snSolarWingMat;
        private static Material snShockwaveRingsMat;
        private static Material pcWraithRunicSealMat;
        private static Material pcEctoplasmSmokeMat;
        private static Material pcSpectralVortexRingMat;
        private static Material qsCyberHexMatrixMat;
        private static Material qsCyberDataCylinderMat;
        private static Material qsCyberCircuitConduitMat;
        private static Material agSacredRunicCircleMat;
        private static Material agHoneycombDomeMat;
        private static Material agKnightShieldCrestMat;
        private static Material agResurrectionSunburstMat;
        private static Material agHexShardTileMat;
        private static Material odFireVortexMat;
        private static Material odHollowChevronMat;

        public static Material UnlitMaterial(Color color, float emissive = 1.6f)
        {
            int key = color.GetHashCode() ^ emissive.GetHashCode();
            if (unlitCache.TryGetValue(key, out var m) && m != null) return m;

            Shader shader = Shader.Find("HDRP/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            m = new Material(shader);
            if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", color);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", color * emissive);
            if (m.HasProperty("_CullMode")) m.SetFloat("_CullMode", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            unlitCache[key] = m;
            return m;
        }

        /// <summary>
        /// Vật liệu bán trong suốt hỗ trợ Alpha-Blending &amp; Vertex Color (Sprites/Default),
        /// không bị cháy sáng trắng đục bởi HDRP Opaque Emissive.
        /// </summary>
        public static Material UnlitAlphaMaterial(Color tint)
        {
            int key = tint.GetHashCode();
            if (alphaCache.TryGetValue(key, out var m) && m != null) return m;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");
            if (shader == null) shader = Shader.Find("HDRP/Unlit");
            m = new Material(shader);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", tint);
            m.renderQueue = 3000;
            alphaCache[key] = m;
            return m;
        }

        /// <summary>
        /// Vật liệu Pha Lê Băng 4 Tầng Màu (dùng trực tiếp Vertex Color đã tính sẵn độ sáng tối theo mặt cắt tinh thể),
        /// tuyệt đối không bật Emissive đồng nhất để chống hiện tượng trắng xóa mất chi tiết.
        /// </summary>
        public static Material CrystalVertexColorMaterial()
        {
            if (crystalVertexColorMat != null) return crystalVertexColorMat;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");
            crystalVertexColorMat = new Material(shader)
            {
                name = "SkillCrystalVertexColorMat",
                color = Color.white
            };
            crystalVertexColorMat.SetInt("_ZWrite", 1);
            crystalVertexColorMat.renderQueue = 2450;
            return crystalVertexColorMat;
        }

        /// <summary>
        /// Texture2D Đám Mây Khói Sương Mù mềm (128x128) kết hợp nhiễu Perlin đa tầng và suy giảm bán kính mượt mà.
        /// </summary>
        public static Texture2D GetSoftSmokeCloudTexture()
        {
            if (smokeCloudTex != null) return smokeCloudTex;
            const int size = 128;
            smokeCloudTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "SoftSmokeCloudTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 1f)
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    // Suy giảm mượt từ tâm đám mây ra rìa
                    float radial = 1f - r * r;
                    radial = radial * radial;

                    // Nhiễu Perlin 3 tầng tạo kết cấu cuộn khói tự nhiên
                    float u = (x / (float)size);
                    float v = (y / (float)size);
                    float n1 = Mathf.PerlinNoise(u * 3.4f + 1.7f, v * 3.4f + 2.3f);
                    float n2 = Mathf.PerlinNoise(u * 7.2f + 5.1f, v * 7.2f + 4.8f);
                    float n3 = Mathf.PerlinNoise(u * 14.0f + 9.3f, v * 14.0f + 8.2f);
                    float cloudNoise = 0.55f * n1 + 0.30f * n2 + 0.15f * n3;

                    float alpha = Mathf.Clamp01(radial * Mathf.Lerp(0.45f, 1.15f, cloudNoise));
                    byte aByte = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }
            smokeCloudTex.SetPixels32(pixels);
            smokeCloudTex.Apply(false, false);
            return smokeCloudTex;
        }

        /// <summary>Vật liệu hiển thị Đám Mây Khói Sương Mù 3D bán trong suốt.</summary>
        public static Material GetSoftSmokeCloudMaterial()
        {
            if (smokeCloudMat != null) return smokeCloudMat;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            smokeCloudMat = new Material(shader)
            {
                name = "SoftSmokeCloudMat",
                mainTexture = GetSoftSmokeCloudTexture(),
                color = Color.white
            };
            if (smokeCloudMat.HasProperty("_MainTex")) smokeCloudMat.SetTexture("_MainTex", GetSoftSmokeCloudTexture());
            smokeCloudMat.SetInt("_ZWrite", 0);
            smokeCloudMat.renderQueue = 3010;
            return smokeCloudMat;
        }

        public static Material GetSoftSmokeCloudMaterial(Color tint)
        {
            int key = tint.GetHashCode();
            if (smokeTintedCache.TryGetValue(key, out var cached) && cached != null) return cached;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            var mat = new Material(shader)
            {
                name = "SoftSmokeCloudTintedMat",
                mainTexture = GetSoftSmokeCloudTexture(),
                color = tint
            };
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", GetSoftSmokeCloudTexture());
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3010;
            smokeTintedCache[key] = mat;
            return mat;
        }

        public static Material IceMaterial(Material template)
        {
            return CrystalVertexColorMaterial();
        }

        public static LineRenderer NewLine(string name, Transform parent, Color color, float width, bool loop, int count, bool worldSpace = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = UnlitMaterial(color);
            lr.useWorldSpace = worldSpace;
            lr.loop = loop;
            lr.positionCount = count;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = color;
            lr.endColor = color;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.TransformZ;
            return lr;
        }

        /// <summary>
        /// Tạo LineRenderer nằm ngang trên mặt bàn (xoay 90° quanh trục X để mặt phẳng Line hướng thẳng lên +Y),
        /// hỗ trợ đổi màu động (Vertex Color &amp; Alpha) thông qua Sprites/Default Material.
        /// </summary>
        public static LineRenderer NewFlatLine(string name, Transform parent, Color color, float width, bool loop, int count)
        {
            var lr = NewLine(name, parent, color, width, loop, count, false);
            lr.sharedMaterial = UnlitAlphaMaterial(Color.white);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lr.alignment = LineAlignment.TransformZ;
            return lr;
        }

        /// <summary>
        /// Tạo LineRenderer 3D luôn hướng mặt về phía Camera (LineAlignment.View) và hỗ trợ đổi màu/alpha động mỗi frame.
        /// Rất lý tưởng cho các tia sét 3D, hồ quang điện, và luồng năng lượng.
        /// </summary>
        public static LineRenderer NewViewLine(string name, Transform parent, Color color, float width, bool loop, int count)
        {
            var lr = NewLine(name, parent, color, width, loop, count, false);
            lr.sharedMaterial = UnlitAlphaMaterial(Color.white);
            lr.alignment = LineAlignment.View;
            return lr;
        }

        /// <summary>Vòng tròn nằm ngang (trong mặt phẳng XZ cục bộ, LineRenderer quay mặt lên trên).</summary>
        public static LineRenderer NewCircle(string name, Transform parent, Color color, float radius, float width, int segments = 48)
        {
            var lr = NewLine(name, parent, color, width, true, segments);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            return lr;
        }

        /// <summary>Đường xoắn ốc (nhiều nhánh) cho Bẫy Trọng Trường.</summary>
        public static LineRenderer NewSpiral(string name, Transform parent, Color color, float radius, float width, float phase, int points = 60)
        {
            var lr = NewLine(name, parent, color, width, false, points);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                float a = phase + t * Mathf.PI * 2.2f;
                float r = Mathf.Lerp(radius * 0.12f, radius, t);
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            return lr;
        }

        /// <summary>Nhánh xoắn ốc thiên hà/hố đen có độ dày và màu sắc chuyển sắc từ lõi ra rìa.</summary>
        public static LineRenderer NewAccretionSpiral(string name, Transform parent, Color innerColor, Color outerColor,
            float innerRadius, float outerRadius, float startWidth, float endWidth, float phase, float turns = 1.35f, int points = 64)
        {
            var lr = NewLine(name, parent, innerColor, startWidth, false, points);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lr.startWidth = startWidth;
            lr.endWidth = endWidth;
            lr.startColor = innerColor;
            lr.endColor = outerColor;
            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                float curvedT = Mathf.Pow(t, 1.15f);
                float a = phase - t * Mathf.PI * 2f * turns;
                float r = Mathf.Lerp(innerRadius, outerRadius, curvedT);
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            return lr;
        }

        /// <summary>Đa giác đều nằm ngang (dùng cho Ngôi Sao Lục Giác 6 Cánh, Ấn Kim Cương, Vòng Cổ Ngữ).</summary>
        public static LineRenderer NewPolygon(string name, Transform parent, Color color, float radius, float width, int sides, float angleOffsetDeg = 0f)
        {
            int n = Mathf.Max(3, sides);
            var lr = NewLine(name, parent, color, width, true, n);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float offsetRad = angleOffsetDeg * Mathf.Deg2Rad;
            for (int i = 0; i < n; i++)
            {
                float a = offsetRad + i / (float)n * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            return lr;
        }

        /// <summary>Cung tròn nằm ngang (dùng cho quai Ổ Khóa Phong Ấn và cánh cung năng lượng).</summary>
        public static LineRenderer NewArc(string name, Transform parent, Color color, float radius, float width, float startDeg, float endDeg, int points = 24)
        {
            var lr = NewLine(name, parent, color, width, false, points);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                float a = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            return lr;
        }

        /// <summary>Tạo Mesh đĩa tròn hoặc vành khăn phẳng nằm ngang (2 mặt) cho Chân Trời Sự Kiện Hố Đen và Đáy Phong Ấn.</summary>
        public static Mesh BuildDiscMesh(float innerRadius, float outerRadius, int segments = 48, float innerY = 0f, float outerY = 0f)
        {
            int seg = Mathf.Max(12, segments);
            string cacheKey = $"disc:{innerRadius:F5}:{outerRadius:F5}:{seg}:{innerY:F5}:{outerY:F5}";
            if (sharedMeshCache.TryGetValue(cacheKey, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var tris = new List<int>();

            void AddTriBothSides(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                int j = verts.Count;
                verts.Add(a); verts.Add(c); verts.Add(b);
                tris.Add(j); tris.Add(j + 1); tris.Add(j + 2);
            }

            if (innerRadius <= 0.0005f)
            {
                Vector3 center = new Vector3(0f, innerY, 0f);
                for (int s = 0; s < seg; s++)
                {
                    float a0 = (s / (float)seg) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)seg) * Mathf.PI * 2f;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * outerRadius, outerY, Mathf.Sin(a0) * outerRadius);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * outerRadius, outerY, Mathf.Sin(a1) * outerRadius);
                    AddTriBothSides(center, p0, p1);
                }
            }
            else
            {
                for (int s = 0; s < seg; s++)
                {
                    float a0 = (s / (float)seg) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)seg) * Mathf.PI * 2f;
                    Vector3 i0 = new Vector3(Mathf.Cos(a0) * innerRadius, innerY, Mathf.Sin(a0) * innerRadius);
                    Vector3 i1 = new Vector3(Mathf.Cos(a1) * innerRadius, innerY, Mathf.Sin(a1) * innerRadius);
                    Vector3 o0 = new Vector3(Mathf.Cos(a0) * outerRadius, outerY, Mathf.Sin(a0) * outerRadius);
                    Vector3 o1 = new Vector3(Mathf.Cos(a1) * outerRadius, outerY, Mathf.Sin(a1) * outerRadius);
                    AddTriBothSides(i0, o0, o1);
                    AddTriBothSides(i0, o1, i1);
                }
            }

            var m = new Mesh { name = "SkillDiscMesh" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            sharedMeshCache[cacheKey] = m;
            return m;
        }

        /// <summary>Tạo Mesh Trụ Pha Lê Lục Giác 3D có chóp nhọn (Obelisk) cho cổng Phong Ấn Lỗ.</summary>
        public static Mesh BuildCrystalObeliskMesh(float baseRadius, float height)
        {
            string cacheKey = $"obelisk:{baseRadius:F5}:{height:F5}";
            if (sharedMeshCache.TryGetValue(cacheKey, out Mesh cached) && cached != null) return cached;

            const int sides = 6;
            float bodyH = height * 0.72f;
            float topRadius = baseRadius * 0.76f;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            void AddTriBoth(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                int j = verts.Count;
                verts.Add(a); verts.Add(c); verts.Add(b);
                tris.Add(j); tris.Add(j + 1); tris.Add(j + 2);
            }

            Vector3 apex = new Vector3(0f, height, 0f);
            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * baseRadius, 0f, Mathf.Sin(a0) * baseRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * baseRadius, 0f, Mathf.Sin(a1) * baseRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, bodyH, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, bodyH, Mathf.Sin(a1) * topRadius);
                AddTriBoth(b0, t0, t1);
                AddTriBoth(b0, t1, b1);
                AddTriBoth(t0, apex, t1);
            }

            var m = new Mesh { name = "CrystalObeliskMesh" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            sharedMeshCache[cacheKey] = m;
            return m;
        }

        /// <summary>Tạo Mesh tấm màn chắn năng lượng thẳng đứng (2 mặt) căng giữa 2 trụ Phong Ấn Lỗ.</summary>
        public static Mesh BuildVerticalBarrierMesh(float width, float height)
        {
            string cacheKey = $"barrier:{width:F5}:{height:F5}";
            if (sharedMeshCache.TryGetValue(cacheKey, out Mesh cached) && cached != null) return cached;

            float hx = width * 0.5f;
            Vector3 p0 = new Vector3(-hx, 0f, 0f);
            Vector3 p1 = new Vector3(hx, 0f, 0f);
            Vector3 p2 = new Vector3(hx, height, 0f);
            Vector3 p3 = new Vector3(-hx, height, 0f);
            var verts = new List<Vector3> { p0, p1, p2, p0, p2, p3, p0, p2, p1, p0, p3, p2 };
            var tris = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
            var m = new Mesh { name = "VerticalBarrierMesh" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            sharedMeshCache[cacheKey] = m;
            return m;
        }

        /// <summary>
        /// Sinh Cụm 34+ Trụ Gai Pha Lê Lục Giác Nhô Ra Chi Chít (Dense Hexagonal &amp; Pentagonal Crystal Spikes Cluster)
        /// kết hợp Cấu Tạo 4 Tầng Màu Đỉnh (4-Layer Glacial Vertex Colors + Facet Normal Lighting):
        ///   1. #062852 Xanh Lam Thẳm (Đáy &amp; Khe sâu giữa các gai băng)
        ///   2. #1A8CD8 Xanh Băng Ngọc (Thân pha lê — mỗi mặt cắt bắt sáng đậm/nhạt khác nhau để hiện rõ gờ cạnh)
        ///   3. #5CE6FF Lam Sáng (Phần trên &amp; mặt đón sáng)
        ///   4. #E8FFFF Viền Tuyết Sắc Nét (Đỉnh chóp &amp; gân sống cạnh)
        /// Trục dài theo X cục bộ, đáy nằm trên y = 0. Chỉ dùng hiển thị; va chạm do BoxCollider phẳng đảm nhiệm.
        /// </summary>
        public static Mesh BuildJaggedIceMesh(float length, float thickness, float height, int seed, List<Vector3[]> outRidgeEdges = null)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();

            // Bảng màu 4 tầng chống trắng xóa
            Color tier1AbyssBase    = new Color(0.024f, 0.157f, 0.322f, 0.98f); // #062852 Xanh Lam Thẳm (Base & Crevices)
            Color tier2CobaltShadow = new Color(0.065f, 0.345f, 0.640f, 0.96f); // #1058A3 Mặt khuất thân pha lê
            Color tier2GlacialBody  = new Color(0.102f, 0.549f, 0.847f, 0.95f); // #1A8CD8 Xanh Băng Ngọc (Facet Body)
            Color tier3SpecularCyan = new Color(0.361f, 0.902f, 1.000f, 0.96f); // #5CE6FF Lam Sáng (Specular Highlight)
            Color tier4FrostApex    = new Color(0.910f, 1.000f, 1.000f, 0.99f); // #E8FFFF Tuyết Sắc Nét (Crystal Tip)

            Vector3 lightDirA = new Vector3(-0.42f, 0.78f, -0.46f).normalized;
            Vector3 lightDirB = new Vector3(0.55f, 0.62f, 0.56f).normalized;

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();

            void AddFlatShadedTri(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                Vector3 faceNormal = Vector3.Cross(b - a, c - a).normalized;
                float dotA = Mathf.Max(0f, Vector3.Dot(faceNormal, lightDirA));
                float dotB = Mathf.Max(0f, Vector3.Dot(faceNormal, lightDirB));
                // Tính độ đón sáng riêng cho từng mặt phẳng (Facet) để 2 mặt kế bên nhau luôn có độ tương phản sắc nét
                float facetShade = Mathf.Clamp01(0.25f + dotA * 0.62f + dotB * 0.28f);

                Color AdjustFacet(Color baseCol)
                {
                    Color shaded;
                    if (facetShade < 0.48f)
                    {
                        float k = facetShade / 0.48f;
                        shaded = Color.Lerp(tier1AbyssBase, baseCol, 0.45f + 0.55f * k);
                    }
                    else
                    {
                        float k = (facetShade - 0.48f) / 0.52f;
                        shaded = Color.Lerp(baseCol, tier3SpecularCyan, k * 0.62f);
                    }
                    shaded.a = baseCol.a;
                    return shaded;
                }

                Color fa = AdjustFacet(ca);
                Color fb = AdjustFacet(cb);
                Color fc = AdjustFacet(cc);

                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                colors.Add(fa); colors.Add(fb); colors.Add(fc);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);

                int j = verts.Count;
                verts.Add(a); verts.Add(c); verts.Add(b);
                colors.Add(fa); colors.Add(fc); colors.Add(fb);
                tris.Add(j); tris.Add(j + 1); tris.Add(j + 2);
            }

            // Hàm dựng 1 Trụ Gai Pha Lê Lục Giác/Ngũ Giác 3D có thân vát và chóp nhọn sắc cạnh
            void AddCrystalPrism(Vector3 baseCenter, Vector3 axisDir, float radiusX, float radiusZ, float crystalLen, int sides, float twistDeg)
            {
                Vector3 up = axisDir.normalized;
                Vector3 right = Vector3.Cross(up, Mathf.Abs(up.z) < 0.9f ? Vector3.forward : Vector3.right).normalized;
                Vector3 fwd = Vector3.Cross(right, up).normalized;

                float shoulderRatio = 0.66f + 0.12f * R();
                float shoulderLen = crystalLen * shoulderRatio;
                float waistScale = 0.74f + 0.12f * R();

                var bottomRing = new Vector3[sides];
                var shoulderRing = new Vector3[sides];
                float twistRad = twistDeg * Mathf.Deg2Rad;

                for (int s = 0; s < sides; s++)
                {
                    float ang = twistRad + (s / (float)sides) * Mathf.PI * 2f + (R() - 0.5f) * 0.16f;
                    float rx = radiusX * (0.86f + 0.28f * R());
                    float rz = radiusZ * (0.86f + 0.28f * R());
                    Vector3 radialBottom = right * (Mathf.Cos(ang) * rx) + fwd * (Mathf.Sin(ang) * rz);
                    Vector3 radialShoulder = right * (Mathf.Cos(ang + 0.06f) * rx * waistScale) + fwd * (Mathf.Sin(ang + 0.06f) * rz * waistScale);

                    Vector3 bPt = baseCenter + radialBottom;
                    if (bPt.y < 0f) bPt.y = 0f;
                    bottomRing[s] = bPt;
                    shoulderRing[s] = baseCenter + up * shoulderLen + radialShoulder;
                }

                Vector3 apex = baseCenter + up * crystalLen + right * ((R() - 0.5f) * radiusX * 0.22f) + fwd * ((R() - 0.5f) * radiusZ * 0.22f);

                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides;
                    Color cBot = tier1AbyssBase;
                    Color cMid = (s % 2 == 0) ? tier2GlacialBody : tier2CobaltShadow;
                    Color cTop = tier4FrostApex;

                    // Thân lăng trụ pha lê (từ Тầng 1 Xanh Lam Thẳm -> Tầng 2/3 Xanh Băng Ngọc)
                    AddFlatShadedTri(bottomRing[s], shoulderRing[s], shoulderRing[next], cBot, cMid, cMid);
                    AddFlatShadedTri(bottomRing[s], shoulderRing[next], bottomRing[next], cBot, cMid, cBot);

                    // Chóp nhọn pha lê (từ Tầng 2/3 Xanh Băng Ngọc -> Tầng 4 Tuyết Sắc Nét ở đỉnh)
                    AddFlatShadedTri(shoulderRing[s], apex, shoulderRing[next], cMid, cTop, cMid);

                    // Lưu lại các đường sống cạnh sắc nhọn cho Lớp 4 (Razor Ridge Wireframe)
                    if (outRidgeEdges != null && (s % 2 == 0))
                    {
                        outRidgeEdges.Add(new[] { bottomRing[s], shoulderRing[s], apex });
                    }
                }

                if (outRidgeEdges != null)
                {
                    var crownLoop = new Vector3[sides + 1];
                    for (int s = 0; s < sides; s++) crownLoop[s] = shoulderRing[s];
                    crownLoop[sides] = shoulderRing[0];
                    outRidgeEdges.Add(crownLoop);
                }
            }

            // 1. Sống nền băng ngầm dưới chân (kết nối liền mạch chân các gai pha lê, màu Xanh Lam Thẳm #062852)
            AddCrystalPrism(new Vector3(-length * 0.46f, 0.002f, 0f), Vector3.right, thickness * 0.36f, 0.014f, length * 0.92f, 6, 15f);

            // 2. Hàng 13 Trụ Pha Lê Chính dọc sống lưng trung tâm (nhô cao so le, nghiêng tự nhiên)
            const int mainCount = 13;
            for (int i = 0; i < mainCount; i++)
            {
                float u = i / (float)(mainCount - 1);
                float x = Mathf.Lerp(-length * 0.45f, length * 0.45f, u) + (R() - 0.5f) * 0.008f;
                float endEnvelope = Mathf.Lerp(0.58f, 1.0f, Mathf.Sin(u * Mathf.PI));
                float spikeH = height * (0.85f + 0.55f * R()) * endEnvelope;
                float rx = thickness * (0.28f + 0.14f * R());
                float rz = thickness * (0.30f + 0.15f * R());

                float tiltX = (R() - 0.5f) * 0.28f + (u - 0.5f) * 0.20f;
                float tiltZ = ((i % 2 == 0) ? 1f : -1f) * (0.08f + 0.16f * R());
                Vector3 dir = new Vector3(tiltX, 1f, tiltZ).normalized;
                int sides = (i % 3 == 0) ? 5 : 6;
                AddCrystalPrism(new Vector3(x, 0f, (R() - 0.5f) * 0.006f), dir, rx, rz, spikeH, sides, i * 27f);
            }

            // 3. Hai hàng 22 Gai Pha Lê Nhọn đâm chéo chi chít ra 2 bên sườn trước & sau (11 gai mỗi bên)
            const int flankCountPerSide = 11;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < flankCountPerSide; i++)
                {
                    float u = (i + 0.5f) / flankCountPerSide;
                    float x = Mathf.Lerp(-length * 0.43f, length * 0.43f, u) + (R() - 0.5f) * 0.010f;
                    float zBase = side * thickness * (0.14f + 0.10f * R());
                    float endEnvelope = Mathf.Lerp(0.52f, 1.0f, Mathf.Sin(u * Mathf.PI));

                    // Gai sườn đâm chéo ra ngoài 25° - 46° tạo cụm gai pha lê tua tủa
                    float outTiltZ = side * (0.42f + 0.45f * R());
                    float outTiltX = (R() - 0.5f) * 0.35f;
                    Vector3 dir = new Vector3(outTiltX, 0.85f, outTiltZ).normalized;

                    float spikeLen = height * (0.52f + 0.46f * R()) * endEnvelope;
                    float rx = thickness * (0.19f + 0.10f * R());
                    float rz = thickness * (0.20f + 0.10f * R());
                    AddCrystalPrism(new Vector3(x, 0f, zBase), dir, rx, rz, spikeLen, 5, i * 41f + side * 19f);
                }
            }

            var mesh = new Mesh { name = "DenseCrystalClusterIceWall" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo Mesh Phễu Lốc Xoáy Từ Trường 3D (3D Tornado Funnel Mesh) có Vertex Color chuyển từ Xanh Chàm Tím sang Xanh Điện Từ &amp; Băng Lam
        /// cuốn từ vòng đai trên thành băng xuống hốc lỗ cho chiêu Lỗ Hút Từ Tính (MagneticPocket).
        /// </summary>
        public static Mesh BuildMagneticFunnelMesh(float bottomRadius, float topRadius, float height, int radialSegments = 36, int heightRings = 10)
        {
            int seg = Mathf.Max(16, radialSegments);
            int rings = Mathf.Max(4, heightRings);
            string cacheKey = $"funnel:{bottomRadius:F5}:{topRadius:F5}:{height:F5}:{seg}:{rings}";
            if (sharedMeshCache.TryGetValue(cacheKey, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();

            Color indigoPole = new Color(0.24f, 0.14f, 0.86f, 0.36f);   // #3D24DC (Indigo Violet)
            Color electricBlue = new Color(0.12f, 0.56f, 1.0f, 0.38f);  // #1E90FF (Electric Blue)
            Color iceCyan = new Color(0.45f, 0.96f, 1.0f, 0.38f);       // #73F5FF (Ice Cyan)

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float y = Mathf.Lerp(0.004f, height, v);
                // Đường sinh hình phễu loe rộng ở miệng trên
                float rad = Mathf.Lerp(bottomRadius, topRadius, Mathf.Pow(v, 0.72f));
                float alphaScale = Mathf.Sin(v * Mathf.PI) * 0.85f + 0.15f;
                float twist = v * Mathf.PI * 1.25f;

                for (int s = 0; s <= seg; s++)
                {
                    float u = s / (float)seg;
                    float a = u * Mathf.PI * 2f + twist;
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));

                    float poleBlend = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f);
                    Color baseCol = Color.Lerp(indigoPole, electricBlue, poleBlend);
                    Color c = Color.Lerp(iceCyan, baseCol, v * 0.82f);
                    c.a *= alphaScale;
                    colors.Add(c);
                }
            }

            int stride = seg + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < seg; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    // Hai mặt trong và ngoài phễu
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            var m = new Mesh { name = "MagneticFunnel3DMesh" };
            m.SetVertices(verts);
            m.SetColors(colors);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            sharedMeshCache[cacheKey] = m;
            return m;
        }

        /// <summary>Mũi tên chữ V (Chevron) nằm ngang trên mặt phẳng XZ, mũi nhọn hướng theo trục +Z cục bộ.</summary>
        public static LineRenderer NewChevron(string name, Transform parent, Color color, float halfSpanX, float lengthZ, float width)
        {
            var lr = NewLine(name, parent, color, width, false, 3);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lr.SetPosition(0, new Vector3(-halfSpanX, -lengthZ, 0f));
            lr.SetPosition(1, new Vector3(0f, 0f, 0f));
            lr.SetPosition(2, new Vector3(halfSpanX, -lengthZ, 0f));
            return lr;
        }

        /// <summary>Ngôi sao nhiều cánh (Starburst) nằm ngang trên mặt phẳng XZ (dùng cho Khiên Hồi Sinh 8 cánh, Nổ Siêu Thanh).</summary>
        public static LineRenderer NewStarBurst(string name, Transform parent, Color color, float outerRadius, float innerRadius, int points, float width, float angleOffsetDeg = 0f)
        {
            int n = Mathf.Max(3, points);
            int totalVerts = n * 2;
            var lr = NewLine(name, parent, color, width, true, totalVerts);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float offsetRad = angleOffsetDeg * Mathf.Deg2Rad;
            for (int i = 0; i < totalVerts; i++)
            {
                float r = (i % 2 == 0) ? outerRadius : innerRadius;
                float a = offsetRad + (i / (float)totalVerts) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            return lr;
        }

        /// <summary>
        /// Tạo Vòm Khiên Lục Giác 3D (3D Hexagonal Geodesic Dome) bao quanh nửa trên viên bi cái hoặc tâm vụ nổ.
        /// </summary>
        public static GameObject BuildAegisDomeWireframe(string name, Transform parent, Color cyanTech, Color goldBright, float radius)
        {
            var dome = new GameObject(name);
            dome.transform.SetParent(parent, false);

            // 3 tầng vĩ tuyến lục giác/đa giác từ chân vòm lên đỉnh vòm
            float[] latAngles = { 16f, 44f, 68f };
            int[] latSides = { 12, 8, 6 };
            for (int i = 0; i < latAngles.Length; i++)
            {
                float rad = latAngles[i] * Mathf.Deg2Rad;
                float r = Mathf.Cos(rad) * radius;
                float y = Mathf.Sin(rad) * radius;
                Color col = (i % 2 == 0) ? cyanTech : goldBright;
                var ring = NewPolygon($"DomeLat_{i}", dome.transform, col, r, 0.0028f, latSides[i], i * 15f);
                ring.transform.localPosition = new Vector3(0f, y, 0f);
            }

            // 6 sườn vòm kinh tuyến (Meridian Ribs) đan thành ô lục giác/ngũ giác công nghệ 3D trên đỉnh vòm
            const int ribs = 6;
            const int arcPts = 12;
            for (int r = 0; r < ribs; r++)
            {
                float yaw = (r / (float)ribs) * Mathf.PI * 2f;
                Vector3 dirXZ = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Color ribCol = (r % 2 == 0) ? cyanTech : Color.Lerp(cyanTech, Color.white, 0.55f);
                var rib = NewLine($"DomeRib_{r}", dome.transform, ribCol, 0.0024f, false, arcPts);
                rib.alignment = LineAlignment.View;
                for (int p = 0; p < arcPts; p++)
                {
                    float elev = Mathf.Lerp(10f, 88f, p / (float)(arcPts - 1)) * Mathf.Deg2Rad;
                    float horiz = Mathf.Cos(elev) * radius;
                    float vert = Mathf.Sin(elev) * radius;
                    rib.SetPosition(p, new Vector3(dirXZ.x * horiz, vert, dirXZ.z * horiz));
                }
            }

            // Ấn lục giác khóa đỉnh vòm
            var crown = NewPolygon("DomeApexHex", dome.transform, goldBright, radius * 0.34f, 0.0032f, 6, 30f);
            crown.transform.localPosition = new Vector3(0f, radius * 0.94f, 0f);
            return dome;
        }

        /// <summary>
        /// Tạo Biểu Tượng Mỏ Neo Hologram 3D (dựng đứng trên đầu bi cái cho Phanh Từ Trường):
        /// Khớp với hình mẫu: Mỏ neo Bạc-Lam sáng trong suốt viền đôi, khuyên tròn trên đỉnh, thanh ngang chữ thập,
        /// cánh cung đáy dày và 2 ngạnh mũi tên nhọn sắc sảo ở 2 đầu cánh cung.
        /// </summary>
        public static GameObject BuildHolographicAnchorEmblem(string name, Transform parent, Color crimsonRed, Color silverTitanium, float scale = 1f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;

            Color cyanIce = new Color(0.76f, 0.95f, 1.0f, 0.96f);
            Color whiteGlow = new Color(0.95f, 0.99f, 1.0f, 1.0f);

            // 1. Khuyên tròn kép trên đỉnh Mỏ Neo (dựng đứng trong mặt phẳng XY)
            var topRingOuter = NewCircle("AnchorTopEyeOuter", root.transform, whiteGlow, 0.0095f, 0.0028f, 24);
            topRingOuter.transform.localRotation = Quaternion.identity;
            topRingOuter.transform.localPosition = new Vector3(0f, 0.050f, 0f);

            var topRingInner = NewCircle("AnchorTopEyeInner", root.transform, cyanIce, 0.0055f, 0.0020f, 20);
            topRingInner.transform.localRotation = Quaternion.identity;
            topRingInner.transform.localPosition = new Vector3(0f, 0.050f, 0f);

            // 2. Trục dọc của Mỏ Neo (Shank) viền đôi tạo khối 3D
            var shankCenter = NewLine("AnchorShankCore", root.transform, whiteGlow, 0.0042f, false, 2);
            shankCenter.alignment = LineAlignment.View;
            shankCenter.SetPosition(0, new Vector3(0f, 0.041f, 0f));
            shankCenter.SetPosition(1, new Vector3(0f, 0.004f, 0f));

            // 3. Thanh ngang Chữ Thập (Crossbar)
            var crossBar = NewLine("AnchorCrossbar", root.transform, whiteGlow, 0.0038f, false, 2);
            crossBar.alignment = LineAlignment.View;
            crossBar.SetPosition(0, new Vector3(-0.017f, 0.032f, 0f));
            crossBar.SetPosition(1, new Vector3(0.017f, 0.032f, 0f));

            // 4. Cánh cung Mỏ Neo dưới đáy (Fluke Arc) + 2 mũi ngạnh tam giác nhọn 2 bên
            const int arcPts = 19;
            var flukeOuter = NewLine("AnchorFlukeOuter", root.transform, whiteGlow, 0.0044f, false, arcPts);
            flukeOuter.alignment = LineAlignment.View;
            var flukeInner = NewLine("AnchorFlukeInner", root.transform, cyanIce, 0.0026f, false, arcPts);
            flukeInner.alignment = LineAlignment.View;
            for (int i = 0; i < arcPts; i++)
            {
                float t = i / (float)(arcPts - 1);
                float a = Mathf.Lerp(200f, 340f, t) * Mathf.Deg2Rad;
                float rx = Mathf.Cos(a) * 0.027f;
                float ry = 0.023f + Mathf.Sin(a) * 0.021f;
                flukeOuter.SetPosition(i, new Vector3(rx, ry, 0f));
                flukeInner.SetPosition(i, new Vector3(rx * 0.86f, ry + 0.003f, 0f));
            }

            // Hai đầu ngạnh nhọn (Barbed Fluke Tips) ở 2 đầu cánh cung
            for (int side = -1; side <= 1; side += 2)
            {
                var barb = NewLine("AnchorBarb_" + side, root.transform, whiteGlow, 0.0034f, true, 3);
                barb.alignment = LineAlignment.View;
                float tipX = side * 0.027f;
                float tipY = 0.018f;
                barb.SetPosition(0, new Vector3(tipX, tipY + 0.006f, 0f));
                barb.SetPosition(1, new Vector3(tipX - side * 0.008f, tipY - 0.003f, 0f));
                barb.SetPosition(2, new Vector3(tipX + side * 0.003f, tipY - 0.006f, 0f));
            }

            return root;
        }

        /// <summary>
        /// Tạo Mesh hình quạt 2D trên mặt nỉ (BuildMagneticAoESectorMesh) cho Vùng Ảnh Hưởng Phạm Vi Hút 24cm của Lỗ Hút Từ Tính:
        /// Trục phân giác chính là +Z cục bộ, mở góc từ -halfAngleDeg đến +halfAngleDeg, bán kính từ innerRadius ra outerRadius.
        /// Đổ màu Vertex Color theo bảng màu Bão Sấm Điện Từ rực rỡ: Lõi Trắng Băng (#A8FBFF) gần họng lỗ -> Xanh Điện Từ (#1E90FF) -> Tím Chàm (#4A28E8) -> Viền Sáng Xanh Băng ở vành 24cm.
        /// </summary>
        public static Mesh BuildMagneticAoESectorMesh(float innerRadius, float outerRadius, float halfAngleDeg, int radialSegments = 36, int rings = 10)
        {
            int segs = Mathf.Max(12, radialSegments);
            int rCount = Mathf.Max(2, rings);
            string cacheKey = $"sector:{innerRadius:F5}:{outerRadius:F5}:{halfAngleDeg:F3}:{segs}:{rCount}";
            if (sharedMeshCache.TryGetValue(cacheKey, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>((segs + 1) * (rCount + 1));
            var cols = new List<Color>((segs + 1) * (rCount + 1));
            var tris = new List<int>(segs * rCount * 6);

            Color innerBrightCyan = new Color(0.55f, 0.98f, 1.0f, 0.56f);  // #8CFAFF (Rực sáng ở miệng lỗ)
            Color midElectricBlue = new Color(0.14f, 0.62f, 1.0f, 0.40f);  // #249EFF (Xanh điện từ)
            Color outerIndigo = new Color(0.32f, 0.18f, 0.95f, 0.36f);     // #522EF2 (Tím chàm điện từ)
            Color rimIceGlow = new Color(0.48f, 0.96f, 1.0f, 0.48f);       // Viền ngoài rực sáng

            for (int r = 0; r <= rCount; r++)
            {
                float v = r / (float)rCount; // 0 (inner) -> 1 (outer)
                float rad = Mathf.Lerp(innerRadius, outerRadius, v);
                Color ringCol = v < 0.45f
                    ? Color.Lerp(innerBrightCyan, midElectricBlue, v / 0.45f)
                    : (v < 0.88f
                        ? Color.Lerp(midElectricBlue, outerIndigo, (v - 0.45f) / 0.43f)
                        : Color.Lerp(outerIndigo, rimIceGlow, (v - 0.88f) / 0.12f));

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = Mathf.Lerp(-halfAngleDeg, halfAngleDeg, u) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(Mathf.Sin(ang) * rad, 0f, Mathf.Cos(ang) * rad));
                    cols.Add(ringCol);
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rCount; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;

                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "MagneticAoESectorMesh" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            sharedMeshCache[cacheKey] = mesh;
            return mesh;
        }

        /// <summary>
        /// Vật liệu &amp; Texture2D (256x256) Đĩa Phanh Cơ Khí Đục Lỗ Tản Nhiệt (Perforated Crimson-Titanium Brake Rotor)
        /// khớp với hình mẫu Phanh Từ Trường quanh bi cái.
        /// </summary>
        public static Material GetPerforatedBrakeRotorMaterial()
        {
            if (brakeRotorMat != null) return brakeRotorMat;
            const int size = 256;
            brakeRotorTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "PerforatedBrakeRotorTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            Color crimsonNeon = new Color(1.0f, 0.18f, 0.38f, 1f);
            Color pinkHot = new Color(1.0f, 0.56f, 0.72f, 1f);
            Color silverMetal = new Color(0.86f, 0.92f, 1.0f, 1f);
            Color darkHole = new Color(0.18f, 0.04f, 0.10f, 0.85f);

            // Danh sách các lỗ khoan tản nhiệt theo 12 cánh xoắn (mỗi cánh 3 lỗ ở bán kính khác nhau)
            const int arms = 12;
            const int holesPerArm = 3;
            Vector2[] holeCenters = new Vector2[arms * holesPerArm];
            for (int a = 0; a < arms; a++)
            {
                float baseAng = a * (Mathf.PI * 2f / arms);
                for (int h = 0; h < holesPerArm; h++)
                {
                    float r = 0.58f + h * 0.095f;
                    float ang = baseAng + h * 0.11f;
                    holeCenters[a * holesPerArm + h] = new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
                }
            }

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 0.98f || r < 0.42f)
                    {
                        // Hào quang mờ nhẹ ngoài rìa
                        if (r >= 0.90f && r <= 0.98f)
                        {
                            float glow = 1f - Mathf.Abs(r - 0.93f) / 0.05f;
                            Color c = crimsonNeon;
                            c.a = Mathf.Clamp01(glow * 0.75f);
                            pixels[y * size + x] = c;
                        }
                        else
                        {
                            pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    // Vành đĩa kim loại từ r = 0.46 đến r = 0.90
                    float angle = Mathf.Atan2(ny, nx);
                    float brushed = 0.88f + 0.12f * Mathf.Sin(r * 160f + angle * 4f);
                    Color col = Color.Lerp(silverMetal * brushed, pinkHot, 0.35f);
                    col.a = 0.88f;

                    // Vành laser Đỏ Neon ngoài (r ~ 0.88..0.92) và vành laser trong (r ~ 0.46..0.51)
                    if (r >= 0.85f || r <= 0.51f)
                    {
                        col = Color.Lerp(crimsonNeon, Color.white, 0.35f);
                        col.a = 0.96f;
                    }
                    else if (Mathf.Abs(r - 0.68f) < 0.014f)
                    {
                        col = crimsonNeon;
                        col.a = 0.92f;
                    }

                    // Kiểm tra lỗ khoan tản nhiệt (Drilled Cooling Holes)
                    Vector2 pt = new Vector2(nx, ny);
                    for (int i = 0; i < holeCenters.Length; i++)
                    {
                        float dHole = Vector2.Distance(pt, holeCenters[i]);
                        if (dHole < 0.026f)
                        {
                            col = darkHole;
                            break;
                        }
                        else if (dHole < 0.036f)
                        {
                            col = crimsonNeon;
                            col.a = 0.95f;
                            break;
                        }
                    }

                    pixels[y * size + x] = col;
                }
            }

            brakeRotorTex.SetPixels32(pixels);
            brakeRotorTex.Apply(false, false);

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            brakeRotorMat = new Material(shader)
            {
                name = "PerforatedBrakeRotorMat",
                mainTexture = brakeRotorTex,
                color = Color.white
            };
            if (brakeRotorMat.HasProperty("_MainTex")) brakeRotorMat.SetTexture("_MainTex", brakeRotorTex);
            brakeRotorMat.SetInt("_ZWrite", 0);
            brakeRotorMat.renderQueue = 3015;
            return brakeRotorMat;
        }

        // ---------------- Biểu tượng Mắt Thần Tiên Tri trên HUD (sprite vẽ bằng code, nền trong suốt) ----------------
        private static Sprite oracleEyeRaysSprite, oracleEyeFillSprite, oracleEyeOutlineSprite, oracleEyeIrisSprite, oracleEyePupilSprite, oracleEyeRingSprite;

        private static Texture2D NewHudTex(string name, int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }

        private static Sprite ToSprite(Texture2D tex, Color32[] px)
        {
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Tia sáng hình nan quạt (sunburst) phía sau con mắt.</summary>
        public static Sprite OracleEyeRaysSprite()
        {
            if (oracleEyeRaysSprite != null) return oracleEyeRaysSprite;
            const int s = 256;
            var tex = NewHudTex("OracleEyeRays", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = y / (float)(s - 1) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = x / (float)(s - 1) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    float ray = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 12f)), 10f);
                    float ray2 = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 12f + Mathf.PI)), 30f) * 0.45f;
                    float fall = Mathf.Clamp01((r - 0.30f) / 0.12f) * Mathf.Clamp01((1f - r) / 0.45f);
                    float core = Mathf.Exp(-r * r * 9f) * 0.55f;
                    float a = Mathf.Clamp01((ray + ray2) * fall + core);
                    px[y * s + x] = new Color32(255, (byte)(200 + 55 * core), (byte)(90 + 120 * core), (byte)(a * 255f));
                }
            }
            oracleEyeRaysSprite = ToSprite(tex, px);
            return oracleEyeRaysSprite;
        }

        private static float AlmondLimit(float nx) => Mathf.Pow(Mathf.Max(0f, 1f - nx * nx), 0.85f);

        /// <summary>Lòng mắt hình hạnh nhân (dùng làm Mask cắt mống mắt + nền tối bên trong).</summary>
        public static Sprite OracleEyeFillSprite()
        {
            if (oracleEyeFillSprite != null) return oracleEyeFillSprite;
            const int w = 256, h = 144;
            var tex = NewHudTex("OracleEyeFill", w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1) * 2f - 1f;
                    float lim = AlmondLimit(nx);
                    if (Mathf.Abs(ny) >= lim) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    float r = Mathf.Sqrt(nx * nx * 0.6f + ny * ny);
                    Color c = Color.Lerp(new Color(0.10f, 0.30f, 0.30f), new Color(0.02f, 0.05f, 0.10f), Mathf.Clamp01(r));
                    float edgeAa = Mathf.Clamp01((lim - Mathf.Abs(ny)) * h * 0.5f);
                    px[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(245f * edgeAa));
                }
            }
            oracleEyeFillSprite = ToSprite(tex, px);
            return oracleEyeFillSprite;
        }

        /// <summary>Viền mí mắt Hoàng Kim phát sáng + khóe mắt kéo dài.</summary>
        public static Sprite OracleEyeOutlineSprite()
        {
            if (oracleEyeOutlineSprite != null) return oracleEyeOutlineSprite;
            const int w = 288, h = 176; // rộng hơn lòng mắt để chứa hào quang
            var tex = NewHudTex("OracleEyeOutline", w, h);
            var px = new Color32[w * h];
            const float sx = 256f / 288f, sy = 144f / 176f;
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1) * 2f - 1f) / sy;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1) * 2f - 1f) / sx;
                    float lim = AlmondLimit(Mathf.Clamp(nx, -1f, 1f));
                    if (Mathf.Abs(nx) > 1f) lim = 0f;
                    float dPix = Mathf.Abs(Mathf.Abs(ny) - lim) * 72f; // khoảng cách tới mép (px)
                    float band = Mathf.Clamp01(1f - (dPix - 2.5f) / 1.5f);
                    float glow = Mathf.Exp(-dPix * dPix / 40f) * 0.55f;
                    // Khóe mắt kéo dài (đuôi mắt cách điệu)
                    float tail = 0f;
                    if (Mathf.Abs(nx) > 0.92f && Mathf.Abs(nx) < 1.10f)
                    {
                        float ty = (Mathf.Abs(nx) - 0.92f) * 0.9f * -1f;
                        tail = Mathf.Clamp01(1f - Mathf.Abs(ny - ty) * 72f / 3f) * Mathf.Clamp01((1.10f - Mathf.Abs(nx)) / 0.06f);
                    }
                    float a = Mathf.Clamp01(Mathf.Max(band, Mathf.Max(glow, tail)));
                    Color c = Color.Lerp(new Color(1f, 0.70f, 0.18f), new Color(1f, 0.96f, 0.70f), band);
                    px[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(a * 255f));
                }
            }
            oracleEyeOutlineSprite = ToSprite(tex, px);
            return oracleEyeOutlineSprite;
        }

        /// <summary>Mống mắt Ngọc Lục Bảo với vân tia, vòng Hoàng Kim và viền tối.</summary>
        public static Sprite OracleEyeIrisSprite()
        {
            if (oracleEyeIrisSprite != null) return oracleEyeIrisSprite;
            const int s = 128;
            var tex = NewHudTex("OracleEyeIris", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = y / (float)(s - 1) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = x / (float)(s - 1) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1f) { px[y * s + x] = new Color32(0, 0, 0, 0); continue; }
                    float ang = Mathf.Atan2(ny, nx);
                    float streak = 0.75f + 0.25f * Mathf.Sin(ang * 38f) * Mathf.Sin(ang * 7f + r * 9f);
                    Color c = Color.Lerp(new Color(0.55f, 1f, 0.85f), new Color(0.02f, 0.55f, 0.42f), r) * streak;
                    if (r > 0.86f) c = Color.Lerp(c, new Color(0.01f, 0.08f, 0.08f), (r - 0.86f) / 0.14f);
                    if (Mathf.Abs(r - 0.50f) < 0.035f) c = Color.Lerp(c, new Color(1f, 0.85f, 0.30f), 0.85f);
                    if (Mathf.Abs(r - 0.70f) < 0.018f) c = Color.Lerp(c, new Color(0.85f, 1f, 0.95f), 0.6f);
                    float aa = Mathf.Clamp01((1f - r) * s * 0.5f);
                    c.a = 1f;
                    px[y * s + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(aa * 255f));
                }
            }
            oracleEyeIrisSprite = ToSprite(tex, px);
            return oracleEyeIrisSprite;
        }

        /// <summary>Đồng tử dọc dạng khe sáng Trắng - Vàng Kim.</summary>
        public static Sprite OracleEyePupilSprite()
        {
            if (oracleEyePupilSprite != null) return oracleEyePupilSprite;
            const int w = 32, h = 96;
            var tex = NewHudTex("OracleEyePupil", w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1) * 2f - 1f;
                    float half = 0.55f * Mathf.Pow(Mathf.Max(0f, 1f - ny * ny), 0.7f);
                    float d = Mathf.Abs(nx) - half;
                    float core = Mathf.Clamp01(1f - d * 16f);
                    float glow = Mathf.Exp(-Mathf.Max(0f, d) * 7f) * 0.6f * Mathf.Max(0f, 1f - ny * ny);
                    float a = Mathf.Clamp01(Mathf.Max(core, glow));
                    Color c = Color.Lerp(new Color(1f, 0.82f, 0.30f), Color.white, core);
                    px[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(a * 255f));
                }
            }
            oracleEyePupilSprite = ToSprite(tex, px);
            return oracleEyePupilSprite;
        }

        /// <summary>Vòng cổ ngữ ngoài cùng (dùng lại texture Pháp Trận Cổ Ngữ 256x256).</summary>
        public static Sprite OracleEyeRingSprite()
        {
            if (oracleEyeRingSprite != null) return oracleEyeRingSprite;
            GetOracleRuneCircleMaterial();
            if (oracleRuneTex == null) return null;
            oracleEyeRingSprite = Sprite.Create(oracleRuneTex, new Rect(0, 0, oracleRuneTex.width, oracleRuneTex.height), new Vector2(0.5f, 0.5f), 100f);
            return oracleEyeRingSprite;
        }

        /// <summary>
        /// Vật liệu &amp; Texture2D (256x256) Vòng Pháp Trận Cổ Ngữ Tiên Tri (Oracle Sacred Rune Circle)
        /// xoay quanh bi cái trong chiêu Mắt Thần Tiên Tri.
        /// </summary>
        public static Material GetOracleRuneCircleMaterial()
        {
            if (oracleRuneMat != null) return oracleRuneMat;
            const int size = 256;
            oracleRuneTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "OracleRuneCircleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            Color emerald = new Color(0.12f, 0.98f, 0.44f, 1f);
            Color gold = new Color(1.0f, 0.85f, 0.24f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 0.98f || r < 0.48f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float ang = Mathf.Atan2(ny, nx);
                    if (ang < 0f) ang += Mathf.PI * 2f;

                    float alpha = 0f;
                    Color c = emerald;

                    // Vành tròn ngoài kép (r ~ 0.92 & r ~ 0.86) và vành trong (r ~ 0.66)
                    if (Mathf.Abs(r - 0.92f) < 0.022f || Mathf.Abs(r - 0.66f) < 0.022f)
                    {
                        alpha = 0.95f;
                        c = Color.Lerp(emerald, Color.white, 0.35f);
                    }
                    else if (Mathf.Abs(r - 0.86f) < 0.015f || Mathf.Abs(r - 0.72f) < 0.015f)
                    {
                        alpha = 0.88f;
                        c = gold;
                    }
                    // Dải ký tự cổ ngữ (r từ 0.73 đến 0.85) chia làm 24 ô cổ ngữ
                    else if (r > 0.73f && r < 0.85f)
                    {
                        float cell = (ang / (Mathf.PI * 2f)) * 24f;
                        int cellIdx = Mathf.FloorToInt(cell);
                        float uCell = cell - cellIdx;
                        float vCell = (r - 0.73f) / 0.12f;

                        // Vẽ các nét ký tự cổ ngữ hình học sắc nét trong từng ô
                        bool glyphStroke = false;
                        if (uCell > 0.18f && uCell < 0.82f && vCell > 0.15f && vCell < 0.85f)
                        {
                            bool vBar1 = Mathf.Abs(uCell - 0.32f) < 0.08f;
                            bool vBar2 = (cellIdx % 2 == 0) && Mathf.Abs(uCell - 0.68f) < 0.08f;
                            bool hBarTop = Mathf.Abs(vCell - 0.75f) < 0.10f;
                            bool hBarMid = (cellIdx % 3 != 0) && Mathf.Abs(vCell - 0.48f) < 0.09f;
                            bool diag = (cellIdx % 2 == 1) && Mathf.Abs((uCell - 0.25f) - (vCell - 0.20f) * 0.8f) < 0.09f;
                            glyphStroke = vBar1 || vBar2 || hBarTop || hBarMid || diag;
                        }

                        if (glyphStroke)
                        {
                            c = (cellIdx % 2 == 0) ? gold : emerald;
                            alpha = 0.92f;
                        }
                        else
                        {
                            c = emerald;
                            alpha = 0.16f;
                        }
                    }
                    // Cánh xoáy năng lượng bên trong (r từ 0.50 đến 0.65)
                    else if (r >= 0.50f && r < 0.65f)
                    {
                        float swirl = Mathf.Sin(ang * 6f - r * 18f);
                        if (swirl > 0.25f)
                        {
                            c = Color.Lerp(emerald, gold, (swirl - 0.25f) / 0.75f);
                            alpha = (swirl - 0.25f) * 0.65f;
                        }
                    }

                    c.a = Mathf.Clamp01(alpha);
                    pixels[y * size + x] = c;
                }
            }

            oracleRuneTex.SetPixels32(pixels);
            oracleRuneTex.Apply(false, false);

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            oracleRuneMat = new Material(shader)
            {
                name = "OracleRuneCircleMat",
                mainTexture = oracleRuneTex,
                color = Color.white
            };
            if (oracleRuneMat.HasProperty("_MainTex")) oracleRuneMat.SetTexture("_MainTex", oracleRuneTex);
            oracleRuneMat.SetInt("_ZWrite", 0);
            oracleRuneMat.renderQueue = 3015;
            return oracleRuneMat;
        }

        /// <summary>
        /// Vật liệu &amp; Texture2D (256x256) Vòng Pháp Trận Cổ Ngữ ĐỎ TƯƠI (Crimson Red Scratch Warning Rune Circle)
        /// hiển thị trên miệng lỗ khi bi cái có nguy cơ chết lỗ (Scratch), đảm bảo sắc đỏ rực rỡ tuyệt đối không bị ám hồng hay xanh.
        /// </summary>
        public static Material GetOracleScratchRuneCircleMaterial()
        {
            if (oracleScratchRuneMat != null) return oracleScratchRuneMat;
            const int size = 256;
            oracleScratchRuneTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "OracleScratchRuneCircleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            Color pureRed = new Color(1.0f, 0.06f, 0.04f, 1f);
            Color fieryRed = new Color(1.0f, 0.26f, 0.08f, 1f);
            Color hotCore = new Color(1.0f, 0.45f, 0.16f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 0.98f || r < 0.48f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float ang = Mathf.Atan2(ny, nx);
                    if (ang < 0f) ang += Mathf.PI * 2f;

                    float alpha = 0f;
                    Color c = pureRed;

                    if (Mathf.Abs(r - 0.92f) < 0.022f || Mathf.Abs(r - 0.66f) < 0.022f)
                    {
                        alpha = 0.98f;
                        c = pureRed;
                    }
                    else if (Mathf.Abs(r - 0.86f) < 0.015f || Mathf.Abs(r - 0.72f) < 0.015f)
                    {
                        alpha = 0.92f;
                        c = fieryRed;
                    }
                    else if (r > 0.73f && r < 0.85f)
                    {
                        float cell = (ang / (Mathf.PI * 2f)) * 24f;
                        int cellIdx = Mathf.FloorToInt(cell);
                        float uCell = cell - cellIdx;
                        float vCell = (r - 0.73f) / 0.12f;

                        bool glyphStroke = false;
                        if (uCell > 0.18f && uCell < 0.82f && vCell > 0.15f && vCell < 0.85f)
                        {
                            bool vBar1 = Mathf.Abs(uCell - 0.32f) < 0.08f;
                            bool vBar2 = (cellIdx % 2 == 0) && Mathf.Abs(uCell - 0.68f) < 0.08f;
                            bool hBarTop = Mathf.Abs(vCell - 0.75f) < 0.10f;
                            bool hBarMid = (cellIdx % 3 != 0) && Mathf.Abs(vCell - 0.48f) < 0.09f;
                            bool diag = (cellIdx % 2 == 1) && Mathf.Abs((uCell - 0.25f) - (vCell - 0.20f) * 0.8f) < 0.09f;
                            glyphStroke = vBar1 || vBar2 || hBarTop || hBarMid || diag;
                        }

                        if (glyphStroke)
                        {
                            c = (cellIdx % 2 == 0) ? hotCore : pureRed;
                            alpha = 0.95f;
                        }
                        else
                        {
                            c = pureRed;
                            alpha = 0.22f;
                        }
                    }
                    else if (r >= 0.50f && r < 0.65f)
                    {
                        float swirl = Mathf.Sin(ang * 6f - r * 18f);
                        if (swirl > 0.25f)
                        {
                            c = Color.Lerp(pureRed, fieryRed, (swirl - 0.25f) / 0.75f);
                            alpha = (swirl - 0.25f) * 0.72f;
                        }
                    }

                    c.a = Mathf.Clamp01(alpha);
                    pixels[y * size + x] = c;
                }
            }

            oracleScratchRuneTex.SetPixels32(pixels);
            oracleScratchRuneTex.Apply(false, false);

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            oracleScratchRuneMat = new Material(shader)
            {
                name = "OracleScratchRuneCircleMat",
                mainTexture = oracleScratchRuneTex,
                color = Color.white
            };
            if (oracleScratchRuneMat.HasProperty("_MainTex")) oracleScratchRuneMat.SetTexture("_MainTex", oracleScratchRuneTex);
            oracleScratchRuneMat.SetInt("_ZWrite", 0);
            oracleScratchRuneMat.renderQueue = 3015;
            return oracleScratchRuneMat;
        }

        /// <summary>
        /// Vật liệu &amp; Texture2D (256x256) Vòng Pháp Trận Cổ Ngữ CAM HỔ PHÁCH THUẦN (Pure Amber Near-Miss Rune Circle)
        /// hiển thị trên miệng lỗ khi bi mục tiêu có thể vào nhưng sát mép dễ trượt (Near-Miss / Risky),
        /// hoàn toàn không pha sắc xanh lục/xanh dương để phân biệt tức thì với trạng thái Khóa Lỗ Chắc Chắn (Xanh Lá – Vàng).
        /// </summary>
        public static Material GetOracleNearMissRuneCircleMaterial()
        {
            if (oracleNearMissRuneMat != null) return oracleNearMissRuneMat;
            const int size = 256;
            oracleNearMissRuneTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "OracleNearMissRuneCircleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            Color pureAmber = new Color(1.0f, 0.54f, 0.06f, 1f);
            Color warmGold = new Color(1.0f, 0.82f, 0.28f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 0.98f || r < 0.48f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float ang = Mathf.Atan2(ny, nx);
                    if (ang < 0f) ang += Mathf.PI * 2f;

                    float alpha = 0f;
                    Color c = pureAmber;

                    if (Mathf.Abs(r - 0.92f) < 0.022f || Mathf.Abs(r - 0.66f) < 0.022f)
                    {
                        alpha = 0.95f;
                        c = pureAmber;
                    }
                    else if (Mathf.Abs(r - 0.86f) < 0.015f || Mathf.Abs(r - 0.72f) < 0.015f)
                    {
                        alpha = 0.90f;
                        c = warmGold;
                    }
                    else if (r > 0.73f && r < 0.85f)
                    {
                        float cell = (ang / (Mathf.PI * 2f)) * 24f;
                        int cellIdx = Mathf.FloorToInt(cell);
                        float uCell = cell - cellIdx;
                        float vCell = (r - 0.73f) / 0.12f;

                        bool glyphStroke = false;
                        if (uCell > 0.18f && uCell < 0.82f && vCell > 0.15f && vCell < 0.85f)
                        {
                            bool vBar1 = Mathf.Abs(uCell - 0.32f) < 0.08f;
                            bool vBar2 = (cellIdx % 2 == 0) && Mathf.Abs(uCell - 0.68f) < 0.08f;
                            bool hBarTop = Mathf.Abs(vCell - 0.75f) < 0.10f;
                            bool hBarMid = (cellIdx % 3 != 0) && Mathf.Abs(vCell - 0.48f) < 0.09f;
                            bool diag = (cellIdx % 2 == 1) && Mathf.Abs((uCell - 0.25f) - (vCell - 0.20f) * 0.8f) < 0.09f;
                            glyphStroke = vBar1 || vBar2 || hBarTop || hBarMid || diag;
                        }

                        if (glyphStroke)
                        {
                            c = (cellIdx % 2 == 0) ? warmGold : pureAmber;
                            alpha = 0.92f;
                        }
                        else
                        {
                            c = pureAmber;
                            alpha = 0.18f;
                        }
                    }
                    else if (r >= 0.50f && r < 0.65f)
                    {
                        float swirl = Mathf.Sin(ang * 6f - r * 18f);
                        if (swirl > 0.25f)
                        {
                            c = Color.Lerp(pureAmber, warmGold, (swirl - 0.25f) / 0.75f);
                            alpha = (swirl - 0.25f) * 0.65f;
                        }
                    }

                    c.a = Mathf.Clamp01(alpha);
                    pixels[y * size + x] = c;
                }
            }

            oracleNearMissRuneTex.SetPixels32(pixels);
            oracleNearMissRuneTex.Apply(false, false);

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            oracleNearMissRuneMat = new Material(shader)
            {
                name = "OracleNearMissRuneCircleMat",
                mainTexture = oracleNearMissRuneTex,
                color = Color.white
            };
            if (oracleNearMissRuneMat.HasProperty("_MainTex")) oracleNearMissRuneMat.SetTexture("_MainTex", oracleNearMissRuneTex);
            oracleNearMissRuneMat.SetInt("_ZWrite", 0);
            oracleNearMissRuneMat.renderQueue = 3015;
            return oracleNearMissRuneMat;
        }

        /// <summary>
        /// Tạo Biểu Tượng Con Mắt Thần Horus 3D (Eye of Horus / All-Seeing Oracle Emblem)
        /// màu Vàng Hoàng Kim &amp; Xanh Ngọc Lục Bảo lơ lửng trên đầu bi cái đúng như hình mẫu Mắt Thần Tiên Tri.
        /// </summary>
        public static GameObject BuildHolographicOracleEye(string name, Transform parent, float scale = 1f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;

            Color goldBright = new Color(1.0f, 0.88f, 0.32f, 1f);
            Color emeraldNeon = new Color(0.14f, 1.0f, 0.68f, 1f);
            Color whiteCore = new Color(0.95f, 1.0f, 0.98f, 1f);

            // 1. Chân mày Thần Nhãn uốn lượn phía trên (Horus Eyebrow Crest)
            const int browPts = 17;
            var brow = NewLine("HorusEyebrow", root.transform, goldBright, 0.0038f, false, browPts);
            brow.alignment = LineAlignment.View;
            for (int i = 0; i < browPts; i++)
            {
                float t = i / (float)(browPts - 1); // 0 -> 1
                float x = Mathf.Lerp(-0.028f, 0.030f, t);
                float y = 0.036f + Mathf.Sin(t * Mathf.PI) * 0.011f + (t > 0.7f ? (t - 0.7f) * 0.012f : 0f);
                brow.SetPosition(i, new Vector3(x, y, 0f));
            }

            // 2. Viền mí mắt trên & mí mắt dưới hình hạnh nhân (Almond Eye Lid)
            const int lidPts = 19;
            var upperLid = NewLine("HorusUpperLid", root.transform, goldBright, 0.0040f, false, lidPts);
            upperLid.alignment = LineAlignment.View;
            var lowerLid = NewLine("HorusLowerLid", root.transform, emeraldNeon, 0.0036f, false, lidPts);
            lowerLid.alignment = LineAlignment.View;
            for (int i = 0; i < lidPts; i++)
            {
                float t = i / (float)(lidPts - 1);
                float x = Mathf.Lerp(-0.024f, 0.026f, t);
                float arch = Mathf.Sin(t * Mathf.PI);
                upperLid.SetPosition(i, new Vector3(x, 0.022f + arch * 0.011f, 0f));
                lowerLid.SetPosition(i, new Vector3(x, 0.022f - arch * 0.009f, 0f));
            }

            // 3. Con ngươi Ngọc Lục Bảo & Vàng Kim chính giữa (Iris & Pupil)
            var iris = NewCircle("HorusIris", root.transform, emeraldNeon, 0.0085f, 0.0032f, 24);
            iris.transform.localRotation = Quaternion.identity;
            iris.transform.localPosition = new Vector3(0f, 0.022f, 0f);

            var pupil = NewPolygon("HorusDiamondPupil", root.transform, whiteCore, 0.0045f, 0.0026f, 4, 45f);
            pupil.transform.localRotation = Quaternion.identity;
            pupil.transform.localPosition = new Vector3(0f, 0.022f, 0f);

            // 4. Đường xoắn ốc thần nhãn bên dưới mí mắt (Horus Spiral Curl & Teardrop Mark)
            const int curlPts = 16;
            var curl = NewLine("HorusSpiralCurl", root.transform, goldBright, 0.0034f, false, curlPts);
            curl.alignment = LineAlignment.View;
            for (int i = 0; i < curlPts; i++)
            {
                float t = i / (float)(curlPts - 1);
                float x = Mathf.Lerp(0.002f, -0.020f, t) + Mathf.Sin(t * Mathf.PI * 1.6f) * 0.005f;
                float y = Mathf.Lerp(0.013f, 0.002f, t) - Mathf.Sin(t * Mathf.PI) * 0.006f;
                curl.SetPosition(i, new Vector3(x, y, 0f));
            }

            var tearDrop = NewLine("HorusTearMark", root.transform, goldBright, 0.0034f, false, 3);
            tearDrop.alignment = LineAlignment.View;
            tearDrop.SetPosition(0, new Vector3(0.005f, 0.013f, 0f));
            tearDrop.SetPosition(1, new Vector3(0.009f, 0.001f, 0f));
            tearDrop.SetPosition(2, new Vector3(0.006f, -0.003f, 0f));

            return root;
        }

        private static Material CreateSpriteTexMaterial(string matName, string resourcePath, int renderQueue)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
            }
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            var mat = new Material(shader)
            {
                name = matName,
                mainTexture = tex,
                color = Color.white
            };
            if (tex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = renderQueue;
            return mat;
        }

        public static Material GetGravityWellBaseNebulaMaterial()
        {
            if (gwBaseNebulaMat == null)
                gwBaseNebulaMat = CreateSpriteTexMaterial("GravityWellBaseNebulaMat", "Textures/Skills/gw_base_abyss_and_nebula", 3010);
            return gwBaseNebulaMat;
        }

        public static Material GetGravityWellInnerSwirlMaterial()
        {
            if (gwInnerSwirlMat == null)
                gwInnerSwirlMat = CreateSpriteTexMaterial("GravityWellInnerSwirlMat", "Textures/Skills/gw_inner_photon_swirl", 3012);
            return gwInnerSwirlMat;
        }

        public static Material GetGravityWellRunicRimMaterial()
        {
            if (gwRunicRimMat == null)
                gwRunicRimMat = CreateSpriteTexMaterial("GravityWellRunicRimMat", "Textures/Skills/gw_runic_outer_rim", 3014);
            return gwRunicRimMat;
        }

        public static Material GetGravityWellBallRippleMaterial()
        {
            if (gwBallRippleMat == null)
                gwBallRippleMat = CreateSpriteTexMaterial("GravityWellBallRippleMat", "Textures/Skills/gw_ball_warp_ripple", 3016);
            return gwBallRippleMat;
        }

        public static Material GetOverdriveRailgunHaloMaterial()
        {
            if (odRailgunHaloMat == null)
                odRailgunHaloMat = CreateSpriteTexMaterial("OverdriveRailgunHaloMat", "Textures/Skills/od_railgun_plasma_halo", 3012);
            return odRailgunHaloMat;
        }

        public static Material GetOverdriveContactFlashMaterial()
        {
            if (odContactFlashMat == null)
                odContactFlashMat = CreateSpriteTexMaterial("OverdriveContactFlashMat", "Textures/Skills/od_contact_flash", 3022);
            return odContactFlashMat;
        }

        public static Material GetOverdriveSparkParticleMaterial()
        {
            if (odSparkParticleMat != null) return odSparkParticleMat;
            const int size = 64;
            odSparkParticleTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "OverdriveSparkParticleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 1f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float core = Mathf.Exp(-r * r * 10f);
                    float glow = Mathf.Exp(-r * r * 2.8f) * (1f - r);
                    float a = Mathf.Clamp01(core + glow * 0.85f);
                    Color c = Color.Lerp(new Color(1f, 0.72f, 0.28f, a), new Color(1f, 1f, 1f, a), core);
                    pixels[y * size + x] = c;
                }
            }
            odSparkParticleTex.SetPixels32(pixels);
            odSparkParticleTex.Apply(false, false);

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            odSparkParticleMat = new Material(shader)
            {
                name = "OverdriveSparkParticleMat",
                mainTexture = odSparkParticleTex,
                color = Color.white
            };
            if (odSparkParticleMat.HasProperty("_MainTex")) odSparkParticleMat.SetTexture("_MainTex", odSparkParticleTex);
            odSparkParticleMat.SetInt("_ZWrite", 0);
            odSparkParticleMat.renderQueue = 3025;
            return odSparkParticleMat;
        }

        public static Material GetSciFiIonReactorBaseMaterial()
        {
            if (snIonReactorBaseMat == null)
                snIonReactorBaseMat = CreateSpriteTexMaterial("SciFiIonReactorBaseMat", "Textures/Skills/sn_ion_reactor_base", 3014);
            return snIonReactorBaseMat;
        }

        public static Material GetSciFiOrbitalReticleMaterial()
        {
            if (snOrbitalReticleMat == null)
                snOrbitalReticleMat = CreateSpriteTexMaterial("SciFiOrbitalReticleMat", "Textures/Skills/sn_orbital_reticle_38cm", 3011);
            return snOrbitalReticleMat;
        }

        public static Material GetSciFiGeodesicDomeMaterial()
        {
            if (snGeodesicDomeMat == null)
            {
                snGeodesicDomeMat = CreateSpriteTexMaterial("SciFiGeodesicDomeMat", "Textures/Skills/sn_geodesic_hex_dome", 3016);
                if (snGeodesicDomeMat.mainTexture != null)
                {
                    snGeodesicDomeMat.mainTexture.wrapMode = TextureWrapMode.Repeat;
                }
                if (snGeodesicDomeMat.HasProperty("_Cull")) snGeodesicDomeMat.SetFloat("_Cull", 0f);
                if (snGeodesicDomeMat.HasProperty("_CullMode")) snGeodesicDomeMat.SetFloat("_CullMode", 0f);
            }
            return snGeodesicDomeMat;
        }

        public static Material GetSciFiSolarWingMaterial()
        {
            if (snSolarWingMat == null)
            {
                snSolarWingMat = CreateSpriteTexMaterial("SciFiSolarWingMat", "Textures/Skills/sn_solar_panel_wing", 3018);
                if (snSolarWingMat.HasProperty("_Cull")) snSolarWingMat.SetFloat("_Cull", 0f);
                if (snSolarWingMat.HasProperty("_CullMode")) snSolarWingMat.SetFloat("_CullMode", 0f);
            }
            return snSolarWingMat;
        }

        public static Material GetSciFiShockwaveRingsMaterial()
        {
            if (snShockwaveRingsMat == null)
                snShockwaveRingsMat = CreateSpriteTexMaterial("SciFiShockwaveRingsMat", "Textures/Skills/sn_felt_shockwave_rings", 3013);
            return snShockwaveRingsMat;
        }

        /// <summary>
        /// Tạo Mesh Vòm Bán Cầu Lưới Lục Giác / Đa Diện 3D (3D Geodesic Hexagonal Hemisphere Mesh):
        /// - Khi explosionGradient = false (dùng cho Lồng Năng Lượng Bi Cái Hình 1 &amp; Vòm Dự Đoán 38cm Hình 2):
        ///   Đổ màu Vertex Color Xanh Ion (#00D8FF) &amp; Băng Điện (#7AF8FF) bán trong suốt nhìn thấu rõ từng viên bi.
        /// - Khi explosionGradient = true (dùng cho Vòm Sóng Xung Kích 38cm khi phát nổ Hình 3):
        ///   Đổ màu chuyển sắc từ Xanh Ion (#00E5FF) trên đỉnh vòm sang Cam Nhiệt Hạch (#FF6B00) ở sườn vòm và sáng rực ở chân vòm!
        /// </summary>
        public static Mesh BuildSciFiGeodesicDomeMesh(float radius, float heightScale = 0.58f, bool explosionGradient = false, float alphaScale = 1f, int azimSegs = 40, int elevRings = 14)
        {
            int segs = Mathf.Max(16, azimSegs);
            int rings = Mathf.Max(6, elevRings);
            var verts = new List<Vector3>((segs + 1) * (rings + 1));
            var uvs = new List<Vector2>((segs + 1) * (rings + 1));
            var cols = new List<Color>((segs + 1) * (rings + 1));
            var tris = new List<int>(segs * rings * 6);

            Color ionCyan = new Color(0.0f, 0.86f, 1.0f, 1f);
            Color iceCyan = new Color(0.62f, 0.98f, 1.0f, 1f);
            Color hazardOrange = new Color(1.0f, 0.44f, 0.04f, 1f);
            Color whiteHot = new Color(0.95f, 1.0f, 1.0f, 1f);

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings; // 0 = base rim on cloth, 1 = top apex
                float elevRad = v * (Mathf.PI * 0.5f);
                float horizR = Mathf.Cos(elevRad) * radius;
                float vertY = Mathf.Sin(elevRad) * radius * heightScale;

                Color ringCol;
                float a;
                if (explosionGradient)
                {
                    // Hình 3: Chân vòm Cyan sáng -> Sườn vòm Cam Nhiệt Hạch (#FF6B00) -> Đỉnh vòm Xanh Ion & Trắng
                    if (v < 0.14f)
                        ringCol = Color.Lerp(iceCyan, hazardOrange, v / 0.14f);
                    else if (v < 0.58f)
                        ringCol = Color.Lerp(hazardOrange, ionCyan, (v - 0.14f) / 0.44f);
                    else
                        ringCol = Color.Lerp(ionCyan, whiteHot, (v - 0.58f) / 0.42f);

                    float rimBoost = (v < 0.10f) ? (1f - v / 0.10f) * 0.35f : 0f;
                    a = Mathf.Clamp01((0.58f + rimBoost) * alphaScale);
                }
                else
                {
                    // Hình 1 & Hình 2: Vòm Xanh Ion trong trẻo, sáng rõ ở chân vòm và đỉnh vòm
                    ringCol = Color.Lerp(ionCyan, iceCyan, v * 0.65f);
                    float edgeBoost = (v < 0.12f) ? (1f - v / 0.12f) * 0.32f : (v > 0.86f ? (v - 0.86f) / 0.14f * 0.25f : 0f);
                    a = Mathf.Clamp01((0.40f + edgeBoost) * alphaScale);
                }
                ringCol.a = a;

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float azimRad = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(azimRad) * horizR, vertY, Mathf.Sin(azimRad) * horizR));
                    uvs.Add(new Vector2(u * 6f, v * 2.5f));
                    cols.Add(ringCol);
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;

                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = explosionGradient ? "SciFiExplosionHexDomeMesh" : "SciFiPreviewHexDomeMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo GameObject Vòm Bán Cầu Lưới Lục Giác 3D hoàn chỉnh (kèm MeshFilter + MeshRenderer phủ sn_geodesic_hex_dome.png).
        /// </summary>
        public static GameObject BuildSciFiGeodesicDomeMesh(string name, Transform parent, float radius, float heightScale, int azimSegs, int elevRings, bool explosionGradient)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildSciFiGeodesicDomeMesh(radius, heightScale, explosionGradient, 1f, azimSegs, elevRings);
            AttachOwnedMesh(go, mf.sharedMesh);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetSciFiGeodesicDomeMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        public static GameObject BuildSciFiGeodesicWireframeOverlay(string name, Transform parent, float radius, float heightScale, Color primaryCyan, Color accentColor, Color apexColor)
        {
            return BuildSciFiGeodesicWireframeOverlay(name, parent, radius, heightScale, primaryCyan, accentColor, 0.0026f, 8);
        }

        public static GameObject NewSegmentedArcRing(string name, Transform parent, Color color, float radius, float width, int segments = 6, float fillRatio = 0.62f, int ptsPerArc = 8)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            int segCount = Mathf.Max(2, segments);
            int arcPts = Mathf.Max(3, ptsPerArc);
            float step = Mathf.PI * 2f / segCount;
            float arcSpan = step * Mathf.Clamp(fillRatio, 0.15f, 0.92f);
            for (int i = 0; i < segCount; i++)
            {
                float a0 = i * step - arcSpan * 0.5f;
                var lr = NewLine($"{name}_Arc_{i}", root.transform, color, width, false, arcPts);
                for (int p = 0; p < arcPts; p++)
                {
                    float a = a0 + (p / (float)(arcPts - 1)) * arcSpan;
                    lr.SetPosition(p, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }
            }
            return root;
        }

        public static GameObject NewCornerBrackets(string name, Transform parent, Color color, float radius, float wingRatio = 0.34f, float width = 0.0035f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            float leg = radius * Mathf.Clamp(wingRatio, 0.15f, 0.65f);
            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 tang = new Vector3(-radial.z, 0f, radial.x);
                Vector3 corner = radial * radius;
                Vector3 p0 = corner - radial * leg * 0.55f - tang * leg;
                Vector3 p2 = corner - radial * leg * 0.55f + tang * leg;
                var lr = NewLine($"{name}_Corner_{i}", root.transform, color, width, false, 3);
                lr.SetPosition(0, p0);
                lr.SetPosition(1, corner);
                lr.SetPosition(2, p2);
            }
            return root;
        }

        /// <summary>
        /// Tạo khung sườn đa diện Geodesic 3D (Sườn kinh tuyến + Vòng vĩ tuyến) ôm sát bên ngoài Vòm Bán Cầu Lục Giác
        /// giúp các đường gân năng lượng nổi bật sắc nét ở mọi góc nghiêng Camera (khớp Hình 1, Hình 2, Hình 3).
        /// </summary>
        public static GameObject BuildSciFiGeodesicWireframeOverlay(string name, Transform parent, float radius, float heightScale, Color primaryCyan, Color accentColor, float lineWidth = 0.0026f, int ribs = 8)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            // 3 vòng vĩ tuyến trên thân vòm (14°, 42°, 68°)
            float[] elevDegs = { 14f, 42f, 68f };
            for (int i = 0; i < elevDegs.Length; i++)
            {
                float rad = elevDegs[i] * Mathf.Deg2Rad;
                float r = Mathf.Cos(rad) * radius;
                float y = Mathf.Sin(rad) * radius * heightScale;
                Color col = (i == 1) ? accentColor : primaryCyan;
                var lat = NewCircle($"GeodesicLat_{i}", root.transform, col, r, lineWidth * (i == 0 ? 1.25f : 0.95f), 44);
                lat.sharedMaterial = UnlitAlphaMaterial(Color.white);
                lat.transform.localPosition = new Vector3(0f, y, 0f);
            }

            // Các sườn kinh tuyến uốn cong từ chân vòm lên đỉnh vòm
            const int arcPts = 14;
            for (int r = 0; r < ribs; r++)
            {
                float yaw = (r / (float)ribs) * Mathf.PI * 2f;
                Vector3 dirXZ = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Color ribCol = (r % 2 == 0) ? primaryCyan : Color.Lerp(primaryCyan, Color.white, 0.45f);
                var rib = NewViewLine($"GeodesicRib_{r}", root.transform, ribCol, lineWidth * 0.90f, false, arcPts);
                for (int p = 0; p < arcPts; p++)
                {
                    float elev = Mathf.Lerp(4f, 88f, p / (float)(arcPts - 1)) * Mathf.Deg2Rad;
                    float horiz = Mathf.Cos(elev) * radius;
                    float vert = Mathf.Sin(elev) * radius * heightScale;
                    rib.SetPosition(p, new Vector3(dirXZ.x * horiz, vert, dirXZ.z * horiz));
                }
            }

            // Vòng khóa đỉnh vòm (Apex Crown Ring)
            var apex = NewPolygon("GeodesicApexHex", root.transform, Color.Lerp(primaryCyan, Color.white, 0.55f), radius * 0.22f, lineWidth * 1.15f, 6, 30f);
            apex.sharedMaterial = UnlitAlphaMaterial(Color.white);
            apex.transform.localPosition = new Vector3(0f, radius * heightScale * 0.97f, 0f);

            return root;
        }

        /// <summary>
        /// Tạo Mô Hình Vệ Tinh Điều Hướng Pháo Ion Quỹ Đạo 3D Chân Thực (ORBITAL ION BEACON / VỆ TINH ĐIỀU HƯỚNG — Hình 1):
        /// - Thân trụ kim loại Bạc Titan 3D có đai cơ khí trên/dưới và khoang động cơ Ion.
        /// - Thấu kính hội tụ Pháo Ion chính giữa (Aperture Bezel + Lõi Cầu Plasma Trắng-Xanh rực sáng).
        /// - 4 Cánh Pin Năng Lượng Mặt Trời chữ X (X-Wing Photovoltaic Solar Arrays) phủ Texture lưới quang điện sắc nét
        ///   kèm ngàm cơ khí nối vào thân và viền laser Xanh Ion quanh mép từng cánh.
        /// - Tia Laser Khóa Tâm (Vertical Orbital Targeting Beam) phóng thẳng từ đáy vệ tinh cắm xuống đỉnh viên bi cái.
        /// </summary>
        public static GameObject BuildRealisticOrbitalIonSatellite(string name, Transform parent, float scale = 1f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;

            Color titaniumLight = new Color(0.84f, 0.92f, 0.98f, 1f);
            Color titaniumDark = new Color(0.32f, 0.44f, 0.56f, 1f);
            Color ionCyan = new Color(0.0f, 0.88f, 1.0f, 1f);
            Color iceCyan = new Color(0.75f, 0.99f, 1.0f, 1f);
            Color whiteCore = new Color(1.0f, 1.0f, 1.0f, 1f);
            Color hazardOrange = new Color(1.0f, 0.46f, 0.06f, 1f);

            // Trung tâm thân vệ tinh đặt ở y = 0.036m (cao hơn mặt cầu vòm chắn mini của bi cái)
            const float satCenterY = 0.036f;
            var chassis = new GameObject("SatelliteChassis3D");
            chassis.transform.SetParent(root.transform, false);
            chassis.transform.localPosition = new Vector3(0f, satCenterY, 0f);

            // 1. Thân trụ kim loại 3D của vệ tinh (3D Metallic Cylinder Hub + Đai cơ khí)
            var bodyCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bodyCyl.name = "TitaniumCentralHub";
            var cCol = bodyCyl.GetComponent<Collider>();
            if (cCol != null) Object.Destroy(cCol);
            bodyCyl.transform.SetParent(chassis.transform, false);
            bodyCyl.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // Hướng trục trụ về phía Camera
            bodyCyl.transform.localScale = new Vector3(0.0155f, 0.0065f, 0.0155f);
            var bodyMr = bodyCyl.GetComponent<MeshRenderer>();
            if (bodyMr != null)
            {
                bodyMr.sharedMaterial = UnlitMaterial(titaniumDark, 1.15f);
                bodyMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Vành đai cơ khí Bạc Titan bọc quanh thân trụ (dựng trong mặt phẳng XY hướng về Camera)
            var outerBezel = NewCircle("HubTitaniumBezel", chassis.transform, titaniumLight, 0.0086f, 0.0018f, 28);
            outerBezel.transform.localRotation = Quaternion.identity;
            outerBezel.transform.localPosition = new Vector3(0f, 0f, -0.004f);

            var octagonFrame = NewPolygon("HubOctagonArmor", chassis.transform, titaniumLight, 0.0102f, 0.0014f, 8, 22.5f);
            octagonFrame.transform.localRotation = Quaternion.identity;
            octagonFrame.transform.localPosition = new Vector3(0f, 0f, -0.002f);

            // 4 Vấu khóa cơ khí quanh vành thân vệ tinh
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                var lug = NewViewLine("MechanicalLug_" + i, chassis.transform, titaniumLight, 0.0020f, false, 2);
                lug.SetPosition(0, new Vector3(Mathf.Cos(a) * 0.0078f, Mathf.Sin(a) * 0.0078f, -0.003f));
                lug.SetPosition(1, new Vector3(Mathf.Cos(a) * 0.0112f, Mathf.Sin(a) * 0.0112f, -0.001f));
            }

            // 2. Thấu Kính Hội Tụ Pháo Ion ở chính giữa (Central Ion Focusing Lens Sphere + Glow Ring)
            var coreSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreSphere.name = "IonApertureLensCore";
            var sCol = coreSphere.GetComponent<Collider>();
            if (sCol != null) Object.Destroy(sCol);
            coreSphere.transform.SetParent(chassis.transform, false);
            coreSphere.transform.localPosition = new Vector3(0f, 0f, -0.0045f);
            coreSphere.transform.localScale = new Vector3(0.0095f, 0.0095f, 0.0065f);
            var coreMr = coreSphere.GetComponent<MeshRenderer>();
            if (coreMr != null)
            {
                coreMr.sharedMaterial = UnlitMaterial(whiteCore, 2.8f);
                coreMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var lensCyanRing = NewCircle("ApertureCyanRing", chassis.transform, ionCyan, 0.0064f, 0.0022f, 24);
            lensCyanRing.transform.localRotation = Quaternion.identity;
            lensCyanRing.transform.localPosition = new Vector3(0f, 0f, -0.0055f);

            var lensWhiteInner = NewCircle("ApertureWhiteRing", chassis.transform, whiteCore, 0.0042f, 0.0016f, 20);
            lensWhiteInner.transform.localRotation = Quaternion.identity;
            lensWhiteInner.transform.localPosition = new Vector3(0f, 0f, -0.0062f);

            // 3. Bốn Cánh Pin Năng Lượng Mặt Trời Chữ X (4 Solar Array Wings — đúng góc nghiêng chữ X như Hình 1)
            float[] wingAnglesDeg = { 30f, 150f, -30f, -150f };
            Material wingMat = GetSciFiSolarWingMaterial();
            for (int w = 0; w < 4; w++)
            {
                float angDeg = wingAnglesDeg[w];
                var wingPivot = new GameObject($"SolarArrayWing_{w}");
                wingPivot.transform.SetParent(chassis.transform, false);
                // Xoay cánh trong mặt phẳng XY theo góc chữ X và hơi nghiêng nhẹ 12° tạo chiều sâu 3D chân thực
                wingPivot.transform.localRotation = Quaternion.Euler(0f, (w % 2 == 0) ? 10f : -10f, angDeg - 90f);

                // Thanh đỡ cơ khí Bạc Titan nối từ thân trụ ra tấm pin mặt trời (Strut Arm)
                var strut = NewViewLine("TitaniumStrut", wingPivot.transform, titaniumLight, 0.0022f, false, 2);
                strut.SetPosition(0, new Vector3(0f, 0.0085f, 0f));
                strut.SetPosition(1, new Vector3(0f, 0.0145f, 0f));

                // Tấm Pin Quang Điện 3D (Quad phủ Texture lưới pin mặt trời 4x10 ô)
                const float panelW = 0.0125f;
                const float panelL = 0.0265f;
                const float panelCenterY = 0.0140f + panelL * 0.5f;

                var panelQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                panelQuad.name = "SolarCellsQuad";
                var pCol = panelQuad.GetComponent<Collider>();
                if (pCol != null) Object.Destroy(pCol);
                panelQuad.transform.SetParent(wingPivot.transform, false);
                panelQuad.transform.localPosition = new Vector3(0f, panelCenterY, 0f);
                panelQuad.transform.localRotation = Quaternion.identity;
                panelQuad.transform.localScale = new Vector3(panelW, panelL, 1f);
                var pMr = panelQuad.GetComponent<MeshRenderer>();
                if (pMr != null)
                {
                    pMr.sharedMaterial = wingMat;
                    pMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    pMr.receiveShadows = false;
                }

                // Khung viền kim loại & laser Xanh Ion sắc nét bao quanh mép tấm pin mặt trời
                float hw = panelW * 0.5f;
                float y0 = 0.0140f;
                float y1 = 0.0140f + panelL;
                var frame = NewViewLine("SolarWingFrame", wingPivot.transform, iceCyan, 0.0014f, true, 4);
                frame.SetPosition(0, new Vector3(-hw, y0, -0.0005f));
                frame.SetPosition(1, new Vector3(-hw, y1, -0.0005f));
                frame.SetPosition(2, new Vector3( hw, y1, -0.0005f));
                frame.SetPosition(3, new Vector3( hw, y0, -0.0005f));

                // Xà dọc chính giữa cánh pin
                var centerSpine = NewViewLine("SolarWingSpine", wingPivot.transform, titaniumLight, 0.0011f, false, 2);
                centerSpine.SetPosition(0, new Vector3(0f, y0, -0.0006f));
                centerSpine.SetPosition(1, new Vector3(0f, y1, -0.0006f));
            }

            // 4. Cụm Đầu Phát Tia Laser Khóa Tâm dưới đáy vệ tinh + Tia Laser chiếu thẳng xuống đỉnh bi cái (Hình 1)
            var emitterNozzle = NewViewLine("BottomLaserNozzle", chassis.transform, titaniumLight, 0.0032f, false, 2);
            emitterNozzle.SetPosition(0, new Vector3(0f, -0.0075f, 0f));
            emitterNozzle.SetPosition(1, new Vector3(0f, -0.0115f, 0f));

            // Tia Laser Khóa Tâm Kép (Vỏ Xanh Ion + Lõi Trắng Bạch Kim) nối từ đáy vệ tinh xuống đỉnh bi cái
            var beamGlow = NewViewLine("VerticalLockLaserGlow", chassis.transform, new Color(0f, 0.88f, 1f, 0.85f), 0.0046f, false, 2);
            beamGlow.SetPosition(0, new Vector3(0f, -0.0095f, 0f));
            beamGlow.SetPosition(1, new Vector3(0f, -satCenterY, 0f));

            var beamCore = NewViewLine("VerticalLockLaserCore", chassis.transform, whiteCore, 0.0018f, false, 2);
            beamCore.SetPosition(0, new Vector3(0f, -0.0095f, 0f));
            beamCore.SetPosition(1, new Vector3(0f, -satCenterY, 0f));

            // Đốm sáng hội tụ ngay điểm tia laser chạm đỉnh bi cái
            var contactRing = NewCircle("CueApexLaserSpot", root.transform, iceCyan, 0.0055f, 0.0018f, 20);
            contactRing.transform.localPosition = new Vector3(0f, 0.001f, 0f);

            var contactDot = NewCircle("CueApexLaserCore", root.transform, whiteCore, 0.0025f, 0.0022f, 16);
            contactDot.transform.localPosition = new Vector3(0f, 0.0015f, 0f);

            // Đèn tín hiệu Cam Chiến Thuật nhỏ trên đỉnh vệ tinh
            var topBeaconDot = NewCircle("TopTelemetryBeacon", chassis.transform, hazardOrange, 0.0020f, 0.0018f, 12);
            topBeaconDot.transform.localRotation = Quaternion.identity;
            topBeaconDot.transform.localPosition = new Vector3(0f, 0.0095f, -0.003f);

            return root;
        }

        public static void WarmupAllProceduralAssets()
        {
            CrystalVertexColorMaterial();
            GetSoftSmokeCloudMaterial();
            GetPerforatedBrakeRotorMaterial();
            GetOracleRuneCircleMaterial();
            GetOracleScratchRuneCircleMaterial();
            GetOracleNearMissRuneCircleMaterial();
            OracleEyeRaysSprite();
            OracleEyeFillSprite();
            OracleEyeOutlineSprite();
            OracleEyeIrisSprite();
            OracleEyePupilSprite();
            OracleEyeRingSprite();
            GetGravityWellBaseNebulaMaterial();
            GetGravityWellInnerSwirlMaterial();
            GetGravityWellRunicRimMaterial();
            GetGravityWellBallRippleMaterial();
            GetOverdriveRailgunHaloMaterial();
            GetOverdriveContactFlashMaterial();
            GetOverdriveSparkParticleMaterial();
            GetSciFiIonReactorBaseMaterial();
            GetSciFiOrbitalReticleMaterial();
            GetSciFiGeodesicDomeMaterial();
            GetSciFiSolarWingMaterial();
            GetSciFiShockwaveRingsMaterial();
            GetPhantomWraithRunicSealMaterial();
            GetPhantomEctoplasmSmokeMaterial();
            GetPhantomSpectralVortexMaterial();
            GetQuantumCyberHexMatrixMaterial();
            GetQuantumCyberDataCylinderMaterial();
            GetQuantumCyberCircuitConduitMaterial();
            GetAegisSacredRunicCircleMaterial();
            GetAegisHoneycombDomeMaterial();
            GetAegisKnightShieldCrestMaterial();
            GetAegisResurrectionSunburstMaterial();
            GetAegisHexShardTileMaterial();
            GetOverdriveFireVortexMaterial();
            GetOverdriveHollowChevronMaterial();

            SkillDefinitions.CardBackSprite();
            for (int i = 1; i <= SkillDefinitions.SkillCount; i++)
            {
                var id = (SkillId)i;
                SkillDefinitions.CardSprite(id);
                SkillDefinitions.IconSprite(id);
            }
        }

        // =========================================================================
        // TÀI NGUYÊN SKILL #05: BI CÁI BÓNG MA (U MINH LINH HỒN - SPECTRAL WRAITH)
        // =========================================================================

        public static Material GetPhantomWraithRunicSealMaterial()
        {
            if (pcWraithRunicSealMat == null)
            {
                pcWraithRunicSealMat = CreateSpriteTexMaterial("PhantomWraithRunicSealMat", "Textures/Skills/pc_wraith_runic_seal", 3014);
                if (pcWraithRunicSealMat.HasProperty("_Cull")) pcWraithRunicSealMat.SetFloat("_Cull", 0f);
                if (pcWraithRunicSealMat.HasProperty("_CullMode")) pcWraithRunicSealMat.SetFloat("_CullMode", 0f);
            }
            return pcWraithRunicSealMat;
        }

        public static Material GetPhantomEctoplasmSmokeMaterial()
        {
            if (pcEctoplasmSmokeMat == null)
            {
                pcEctoplasmSmokeMat = CreateSpriteTexMaterial("PhantomEctoplasmSmokeMat", "Textures/Skills/pc_ectoplasm_smoke_wisp", 3022);
                if (pcEctoplasmSmokeMat.HasProperty("_Cull")) pcEctoplasmSmokeMat.SetFloat("_Cull", 0f);
                if (pcEctoplasmSmokeMat.HasProperty("_CullMode")) pcEctoplasmSmokeMat.SetFloat("_CullMode", 0f);
            }
            return pcEctoplasmSmokeMat;
        }

        public static Material GetPhantomSpectralVortexMaterial()
        {
            if (pcSpectralVortexRingMat == null)
            {
                pcSpectralVortexRingMat = CreateSpriteTexMaterial("PhantomSpectralVortexMat", "Textures/Skills/pc_spectral_vortex_ring", 3019);
                if (pcSpectralVortexRingMat.HasProperty("_Cull")) pcSpectralVortexRingMat.SetFloat("_Cull", 0f);
                if (pcSpectralVortexRingMat.HasProperty("_CullMode")) pcSpectralVortexRingMat.SetFloat("_CullMode", 0f);
            }
            return pcSpectralVortexRingMat;
        }

        // =========================================================================
        // TÀI NGUYÊN SKILL #11: HOÁN VỊ KHÔNG GIAN (MA TRẬN SỐ HÓA VOXEL - CYBER MATRIX)
        // =========================================================================

        public static Material GetQuantumCyberHexMatrixMaterial()
        {
            if (qsCyberHexMatrixMat == null)
            {
                qsCyberHexMatrixMat = CreateSpriteTexMaterial("QuantumCyberHexMatrixMat", "Textures/Skills/qs_cyber_hex_matrix", 3014);
                if (qsCyberHexMatrixMat.HasProperty("_Cull")) qsCyberHexMatrixMat.SetFloat("_Cull", 0f);
                if (qsCyberHexMatrixMat.HasProperty("_CullMode")) qsCyberHexMatrixMat.SetFloat("_CullMode", 0f);
            }
            return qsCyberHexMatrixMat;
        }

        public static Material GetQuantumCyberDataCylinderMaterial()
        {
            if (qsCyberDataCylinderMat == null)
            {
                qsCyberDataCylinderMat = CreateSpriteTexMaterial("QuantumCyberDataCylinderMat", "Textures/Skills/qs_cyber_data_cylinder", 3018);
                if (qsCyberDataCylinderMat.mainTexture != null)
                {
                    qsCyberDataCylinderMat.mainTexture.wrapMode = TextureWrapMode.Repeat;
                }
                if (qsCyberDataCylinderMat.HasProperty("_Cull")) qsCyberDataCylinderMat.SetFloat("_Cull", 0f);
                if (qsCyberDataCylinderMat.HasProperty("_CullMode")) qsCyberDataCylinderMat.SetFloat("_CullMode", 0f);
            }
            return qsCyberDataCylinderMat;
        }

        public static Material GetQuantumCyberCircuitConduitMaterial()
        {
            if (qsCyberCircuitConduitMat == null)
            {
                qsCyberCircuitConduitMat = CreateSpriteTexMaterial("QuantumCyberCircuitConduitMat", "Textures/Skills/qs_cyber_circuit_conduit", 3013);
                if (qsCyberCircuitConduitMat.HasProperty("_Cull")) qsCyberCircuitConduitMat.SetFloat("_Cull", 0f);
                if (qsCyberCircuitConduitMat.HasProperty("_CullMode")) qsCyberCircuitConduitMat.SetFloat("_CullMode", 0f);
            }
            return qsCyberCircuitConduitMat;
        }

        /// <summary>
        /// Tạo Ống Trụ Công Nghệ Trong Suốt 3D (Translucent Holographic Tech Tube - Phương Án 3: Cyber-Matrix Voxel Teleport):
        /// - Thân ống kính công nghệ 2 lớp (Outer Data Glass Tube + Inner Counter-Spin Glass Tube) phủ qs_cyber_data_cylinder.png.
        /// - Hai đường thành ống thẳng đứng luôn bám theo 2 mép Silhouette trái/phải đối diện Camera (SkillCyberTechTubeSilhouette),
        ///   giúp người chơi luôn nhìn thấy rõ thành ống công nghệ trong suốt sắc nét ở mọi góc nghiêng Camera giống hệt 100% ảnh mẫu Panel 3!
        /// - Vành khóa miệng ống kép trên đỉnh + Vành chân ống + Vòng quét laser chạy dọc thân ống.
        /// </summary>
        public static GameObject BuildCyberDataCylinderMesh(string name, Transform parent, float radius, float height, Color bottomColor, Color topColor, int segs = 36, int vRings = 12)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);

            Color bCol = new Color(bottomColor.r, bottomColor.g, bottomColor.b, 1f);
            Color tCol = new Color(topColor.r, topColor.g, topColor.b, 1f);
            Color whiteHot = new Color(0.94f, 1.0f, 1.0f, 1f);

            // 1. Vỏ ống kính công nghệ ngoài (Outer Translucent Data Tube)
            var outerGo = new GameObject(name + "_OuterGlassWall");
            outerGo.transform.SetParent(go.transform, false);
            var mfOuter = outerGo.AddComponent<MeshFilter>();
            mfOuter.sharedMesh = CreateTechCylinderRawMesh(name + "_OuterMesh", radius, height, bCol, tCol, 0.92f, segs, vRings, 2f);
            AttachOwnedMesh(outerGo, mfOuter.sharedMesh);
            var mrOuter = outerGo.AddComponent<MeshRenderer>();
            mrOuter.sharedMaterial = GetQuantumCyberDataCylinderMaterial();
            mrOuter.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mrOuter.receiveShadows = false;
            mrOuter.sortingOrder = 6;

            // 2. Lõi ống kính công nghệ đồng tâm bên trong (Inner Translucent Data Core) tạo độ dày thành ống thủy tinh 3D
            var innerGo = new GameObject(name + "_InnerGlassWall");
            innerGo.transform.SetParent(go.transform, false);
            var mfInner = innerGo.AddComponent<MeshFilter>();
            mfInner.sharedMesh = CreateTechCylinderRawMesh(name + "_InnerMesh", radius * 0.88f, height * 0.98f, tCol, bCol, 0.58f, Mathf.Max(20, segs - 8), vRings, 1f);
            AttachOwnedMesh(innerGo, mfInner.sharedMesh);
            var mrInner = innerGo.AddComponent<MeshRenderer>();
            mrInner.sharedMaterial = GetQuantumCyberDataCylinderMaterial();
            mrInner.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mrInner.receiveShadows = false;
            mrInner.sortingOrder = 5;

            // 3. Vành khóa miệng ống kép trên đỉnh + Vành chân ống + 2 Thành ống thẳng đứng hướng Camera + Vòng quét
            var tubeEnhancer = go.AddComponent<SkillCyberTechTube3D>();
            tubeEnhancer.Init(radius, height, bCol, tCol, whiteHot, outerGo.transform, innerGo.transform, mfOuter, mfInner);

            return go;
        }

        internal static Mesh CreateTechCylinderRawMesh(string meshName, float radius, float height, Color bottomColor, Color topColor, float opacityScale, int segs, int vRings, float uTile)
        {
            int azim = Mathf.Max(16, segs);
            int rings = Mathf.Max(6, vRings);
            var verts = new List<Vector3>((azim + 1) * (rings + 1));
            var uvs = new List<Vector2>((azim + 1) * (rings + 1));
            var cols = new List<Color>((azim + 1) * (rings + 1));
            var tris = new List<int>(azim * rings * 6);

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float y = v * height;
                Color c = Color.Lerp(bottomColor, topColor, Mathf.SmoothStep(0f, 1f, v));
                // Giữ alpha cao (0.78..0.98) để không bị nhân kép làm mờ texture qs_cyber_data_cylinder.png
                float alphaCurve = Mathf.Lerp(0.96f, 0.76f, Mathf.Sin(v * Mathf.PI));
                if (v > 0.88f) alphaCurve = Mathf.Lerp(alphaCurve, 0.98f, (v - 0.88f) / 0.12f);
                c.a = Mathf.Clamp01(alphaCurve * opacityScale);

                for (int s = 0; s <= azim; s++)
                {
                    float u = s / (float)azim;
                    float ang = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * radius, y, Mathf.Sin(ang) * radius));
                    uvs.Add(new Vector2(u * uTile, v));
                    cols.Add(c);
                }
            }

            int stride = azim + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < azim; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo Khối Vuông Số Hóa Voxel 3D phát sáng (3D Glowing Cyber Voxel Cube)
        /// dùng cho hiệu ứng phân rã &amp; tái cấu trúc Voxel trong Phương Án 3 (Cyber-Matrix Voxel Teleport).
        /// </summary>
        public static GameObject CreateCyberVoxelCube(string name, Transform parent, float size, Color coreColor, Color rimColor)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = UnlitAlphaMaterial(new Color(coreColor.r, coreColor.g, coreColor.b, 0.84f));
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sortingOrder = 8;
            }

            // Viền sáng sắc nét quanh mặt trên & mặt dưới khối Voxel
            var topRim = NewPolygon("VoxelTopRim", go.transform, rimColor, 0.707f, size * 0.18f, 4, 45f);
            topRim.transform.localPosition = new Vector3(0f, 0.505f, 0f);
            var botRim = NewPolygon("VoxelBotRim", go.transform, rimColor, 0.707f, size * 0.18f, 4, 45f);
            botRim.transform.localPosition = new Vector3(0f, -0.505f, 0f);

            return go;
        }

        // =========================================================================
        // TÀI NGUYÊN SKILL #12: KHIÊN CHẮN PHẠT (VÒM THÁNH KHIÊN LỤC GIÁC 3D - SACRED AEGIS DOME)
        // =========================================================================

        public static Material GetAegisSacredRunicCircleMaterial()
        {
            if (agSacredRunicCircleMat == null)
            {
                agSacredRunicCircleMat = CreateSpriteTexMaterial("AegisSacredRunicCircleMat", "Textures/Skills/ag_sacred_runic_circle", 3014);
                if (agSacredRunicCircleMat.HasProperty("_Cull")) agSacredRunicCircleMat.SetFloat("_Cull", 0f);
                if (agSacredRunicCircleMat.HasProperty("_CullMode")) agSacredRunicCircleMat.SetFloat("_CullMode", 0f);
            }
            return agSacredRunicCircleMat;
        }

        public static Material GetAegisHoneycombDomeMaterial()
        {
            if (agHoneycombDomeMat == null)
            {
                agHoneycombDomeMat = CreateSpriteTexMaterial("AegisHoneycombDomeMat", "Textures/Skills/ag_honeycomb_dome", 3017);
                if (agHoneycombDomeMat.mainTexture != null)
                {
                    agHoneycombDomeMat.mainTexture.wrapMode = TextureWrapMode.Repeat;
                }
                if (agHoneycombDomeMat.HasProperty("_Cull")) agHoneycombDomeMat.SetFloat("_Cull", 0f);
                if (agHoneycombDomeMat.HasProperty("_CullMode")) agHoneycombDomeMat.SetFloat("_CullMode", 0f);
            }
            return agHoneycombDomeMat;
        }

        public static Material GetAegisKnightShieldCrestMaterial()
        {
            if (agKnightShieldCrestMat == null)
            {
                agKnightShieldCrestMat = CreateSpriteTexMaterial("AegisKnightShieldCrestMat", "Textures/Skills/ag_knight_shield_crest", 3020);
                if (agKnightShieldCrestMat.HasProperty("_Cull")) agKnightShieldCrestMat.SetFloat("_Cull", 0f);
                if (agKnightShieldCrestMat.HasProperty("_CullMode")) agKnightShieldCrestMat.SetFloat("_CullMode", 0f);
            }
            return agKnightShieldCrestMat;
        }

        public static Material GetAegisResurrectionSunburstMaterial()
        {
            if (agResurrectionSunburstMat == null)
            {
                agResurrectionSunburstMat = CreateSpriteTexMaterial("AegisResurrectionSunburstMat", "Textures/Skills/ag_resurrection_sunburst", 3015);
                if (agResurrectionSunburstMat.HasProperty("_Cull")) agResurrectionSunburstMat.SetFloat("_Cull", 0f);
                if (agResurrectionSunburstMat.HasProperty("_CullMode")) agResurrectionSunburstMat.SetFloat("_CullMode", 0f);
            }
            return agResurrectionSunburstMat;
        }

        public static Material GetAegisHexShardTileMaterial()
        {
            if (agHexShardTileMat == null)
            {
                agHexShardTileMat = CreateSpriteTexMaterial("AegisHexShardTileMat", "Textures/Skills/ag_hex_shard_tile", 3022);
                if (agHexShardTileMat.HasProperty("_Cull")) agHexShardTileMat.SetFloat("_Cull", 0f);
                if (agHexShardTileMat.HasProperty("_CullMode")) agHexShardTileMat.SetFloat("_CullMode", 0f);
            }
            return agHexShardTileMat;
        }

        // =========================================================================
        // TÀI NGUYÊN SKILL #04: CÚ ĐÁNH SIÊU THANH (MŨI TÊN NEON RỖNG & LỐC XOÁY LỬA - PHIÊN BẢN 1)
        // =========================================================================

        public static Material GetOverdriveFireVortexMaterial()
        {
            if (odFireVortexMat == null)
            {
                odFireVortexMat = CreateSpriteTexMaterial("OverdriveFireVortexMat", "Textures/Skills/od_fire_vortex_aura", 3013);
                if (odFireVortexMat.HasProperty("_Cull")) odFireVortexMat.SetFloat("_Cull", 0f);
                if (odFireVortexMat.HasProperty("_CullMode")) odFireVortexMat.SetFloat("_CullMode", 0f);
            }
            return odFireVortexMat;
        }

        public static Material GetOverdriveHollowChevronMaterial()
        {
            if (odHollowChevronMat == null)
            {
                odHollowChevronMat = CreateSpriteTexMaterial("OverdriveHollowChevronMat", "Textures/Skills/od_hollow_neon_chevron", 3018);
                if (odHollowChevronMat.HasProperty("_Cull")) odHollowChevronMat.SetFloat("_Cull", 0f);
                if (odHollowChevronMat.HasProperty("_CullMode")) odHollowChevronMat.SetFloat("_CullMode", 0f);
            }
            return odHollowChevronMat;
        }

        /// <summary>
        /// Tạo Vòm Thánh Khiên Lục Giác Tổ Ong 3D (BuildSacredAegisHoneycombDomeMesh - Phương Án 1: Sacred Aegis Dome):
        /// Bán cầu 3D phủ texture ag_honeycomb_dome.png với Vertex Color chuyển sắc từ Vàng Hoàng Gia (#FFD448) ở chân vòm
        /// sang Xanh Thánh Quang (#30F2FF) và Trắng Kim Cương trên đỉnh vòm, trong trẻo nhìn rõ bi cái bên trong.
        /// </summary>
        public static GameObject BuildSacredAegisHoneycombDomeMesh(string name, Transform parent, float radius, float heightScale = 1.02f, int azimSegs = 40, int elevRings = 16)
        {
            int segs = Mathf.Max(16, azimSegs);
            int rings = Mathf.Max(8, elevRings);
            var verts = new List<Vector3>((segs + 1) * (rings + 1));
            var uvs = new List<Vector2>((segs + 1) * (rings + 1));
            var cols = new List<Color>((segs + 1) * (rings + 1));
            var tris = new List<int>(segs * rings * 6);

            Color royalGold = new Color(1.00f, 0.84f, 0.28f, 1f);
            Color warmGold = new Color(1.00f, 0.92f, 0.52f, 1f);
            Color celestialCyan = new Color(0.22f, 0.94f, 1.00f, 1f);
            Color iceDiamond = new Color(0.82f, 0.99f, 1.00f, 1f);

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings; // 0 = base rim on felt, 1 = apex
                float elevRad = v * (Mathf.PI * 0.5f);
                float horizR = Mathf.Cos(elevRad) * radius;
                float vertY = Mathf.Sin(elevRad) * radius * heightScale;

                Color ringCol;
                if (v < 0.28f)
                    ringCol = Color.Lerp(royalGold, warmGold, v / 0.28f);
                else if (v < 0.68f)
                    ringCol = Color.Lerp(warmGold, celestialCyan, (v - 0.28f) / 0.40f);
                else
                    ringCol = Color.Lerp(celestialCyan, iceDiamond, (v - 0.68f) / 0.32f);

                // Giữ alpha cao (0.82..0.98) để các đường vân tổ ong sáng rõ rực rỡ, phần bên trong ô đã có alpha mềm trong PNG
                float rimBoost = (v < 0.18f) ? (1f - v / 0.18f) * 0.15f : 0f;
                ringCol.a = Mathf.Clamp01(0.84f + rimBoost);

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float azimRad = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(azimRad) * horizR, vertY, Mathf.Sin(azimRad) * horizR));
                    uvs.Add(new Vector2(u * 4f, v * 2.0f));
                    cols.Add(ringCol);
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "SacredAegisHoneycombDomeMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            AttachOwnedMesh(go, mesh);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetAegisHoneycombDomeMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 5;
            return go;
        }

        /// <summary>
        /// Tạo Mesh hình trụ/hình nón cụt rỗng 2 đầu (Open-Ended Volumetric Cylinder Mesh) có chuyển sắc và độ trong suốt mềm mại từ đáy lên đỉnh,
        /// dùng cho:
        /// 1. Cột Sáng Hồi Sinh Thánh Quang 3D (Divine Light Pillar) của Khiên Chắn Phạt (#12).
        /// 2. Quầng Lửa Bốc Cao Quanh Bi Mục Tiêu (Target Ball Rising Flame Crown) của Cú Đánh Siêu Thanh (#04 - Phiên Bản 1).
        /// </summary>
        public static GameObject BuildVolumetricOpenCylinder(string name, Transform parent, float radiusBottom, float radiusTop, float height, Color bottomColor, Color midColor, Color topColor, float bottomAlpha, float midAlpha, float topAlpha, int segs = 36, int vRings = 12, int sortingOrder = 5)
        {
            int azim = Mathf.Max(16, segs);
            int rings = Mathf.Max(4, vRings);
            var verts = new List<Vector3>((azim + 1) * (rings + 1));
            var uvs = new List<Vector2>((azim + 1) * (rings + 1));
            var cols = new List<Color>((azim + 1) * (rings + 1));
            var tris = new List<int>(azim * rings * 6);

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float y = v * height;
                float rad = Mathf.Lerp(radiusBottom, radiusTop, v);

                Color c = v < 0.45f
                    ? Color.Lerp(bottomColor, midColor, v / 0.45f)
                    : Color.Lerp(midColor, topColor, (v - 0.45f) / 0.55f);

                float a = v < 0.35f
                    ? Mathf.Lerp(bottomAlpha, midAlpha, v / 0.35f)
                    : Mathf.Lerp(midAlpha, topAlpha, (v - 0.35f) / 0.65f);
                c.a = Mathf.Clamp01(a);

                for (int s = 0; s <= azim; s++)
                {
                    float u = s / (float)azim;
                    float ang = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad));
                    uvs.Add(new Vector2(u, v));
                    cols.Add(c);
                }
            }

            int stride = azim + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < azim; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    // Vẽ cả 2 mặt trong/ngoài
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            AttachOwnedMesh(go, mesh);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = UnlitAlphaMaterial(Color.white);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = sortingOrder;
            return go;
        }

        /// <summary>
        /// Tạo Mũi Tên Neon Rỗng Viền Kép (Double-Outlined Hollow Neon Chevron - Phiên Bản 1 của Cú Đánh Siêu Thanh #04):
        /// Vẽ một hình chữ V khép kín có độ dày cánh (hollow polygon 6 đỉnh), bên trong rỗng hoàn toàn giống hệt 100% ảnh mẫu Phiên Bản 1!
        /// Mũi nhọn hướng về trục +Z cục bộ.
        /// </summary>
        public static LineRenderer NewHollowChevronOutline(string name, Transform parent, Color color, float halfSpanX, float lengthZ, float ribbonThicknessZ, float lineWidth)
        {
            var lr = NewLine(name, parent, color, lineWidth, true, 6, false);
            lr.sharedMaterial = UnlitAlphaMaterial(Color.white);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lr.alignment = LineAlignment.TransformZ;
            lr.numCornerVertices = 3;

            // Trong hệ trục của NewLine xoay Euler(90, 0, 0): trục +Y local tương ứng với +Z của parent!
            float tipY = lengthZ * 0.5f;
            float tailOuterY = -lengthZ * 0.5f;
            float innerTipY = tipY - ribbonThicknessZ;
            float tailInnerY = tailOuterY - ribbonThicknessZ * 0.85f;
            float innerSpanX = Mathf.Max(0.004f, halfSpanX * 0.86f);

            // 6 đỉnh tạo thành đường viền khép kín của Mũi Tên Neon Rỗng (>)
            lr.SetPosition(0, new Vector3(-halfSpanX, tailOuterY, 0f)); // Đỉnh cánh trái ngoài
            lr.SetPosition(1, new Vector3(0f, tipY, 0f));               // Mũi nhọn ngoài (+Z)
            lr.SetPosition(2, new Vector3(halfSpanX, tailOuterY, 0f));  // Đỉnh cánh phải ngoài
            lr.SetPosition(3, new Vector3(innerSpanX, tailInnerY, 0f)); // Đỉnh cánh phải trong
            lr.SetPosition(4, new Vector3(0f, innerTipY, 0f));          // Hõm mũi nhọn trong
            lr.SetPosition(5, new Vector3(-innerSpanX, tailInnerY, 0f));// Đỉnh cánh trái trong
            return lr;
        }
    }

    /// <summary>
    /// Component điều khiển Ống Trụ Công Nghệ Trong Suốt 3D (SkillCyberTechTube3D):
    /// - Duy trì 2 đường thành ống thẳng đứng (Left/Right Silhouette Glass Edges) luôn hướng vuông góc Camera
    ///   để nhìn từ bất kỳ góc độ nào cũng thấy rõ thành ống công nghệ trong suốt giống hệt ảnh mẫu Panel 3.
    /// - Xoay ngược chiều 2 lớp vỏ ống dữ liệu và di chuyển vòng quét laser (ScanRing) dọc thân ống.
    /// </summary>
    public class SkillCyberTechTube3D : MonoBehaviour
    {
        private float radius;
        private float height;
        private Color bottomCol;
        private Color topCol;
        private Color whiteCol;
        private Transform outerWall;
        private Transform innerWall;
        private MeshFilter outerMf;
        private MeshFilter innerMf;
        private LineRenderer leftEdgeGlow;
        private LineRenderer leftEdgeCore;
        private LineRenderer rightEdgeGlow;
        private LineRenderer rightEdgeCore;
        private LineRenderer topRimOuter;
        private LineRenderer topRimCore;
        private LineRenderer topRimSub;
        private LineRenderer botRim;
        private LineRenderer scanRing;

        public void Init(float r, float h, Color bCol, Color tCol, Color wCol, Transform outerT, Transform innerT, MeshFilter mfO, MeshFilter mfI)
        {
            radius = r;
            height = h;
            bottomCol = bCol;
            topCol = tCol;
            whiteCol = wCol;
            outerWall = outerT;
            innerWall = innerT;
            outerMf = mfO;
            innerMf = mfI;

            float edgeGlowW = Mathf.Clamp(r * 0.14f, 0.0032f, 0.0068f);
            float edgeCoreW = Mathf.Clamp(r * 0.055f, 0.0014f, 0.0028f);

            // Hai đường thành ống thẳng đứng (Silhouette Glass Walls) bên trái & bên phải
            leftEdgeGlow = SkillFx.NewLine("TubeLeftWallGlow", transform, new Color(bCol.r, bCol.g, bCol.b, 0.55f), edgeGlowW, false, 2, true);
            leftEdgeGlow.alignment = LineAlignment.View;
            leftEdgeCore = SkillFx.NewLine("TubeLeftWallCore", transform, wCol, edgeCoreW, false, 2, true);
            leftEdgeCore.alignment = LineAlignment.View;

            rightEdgeGlow = SkillFx.NewLine("TubeRightWallGlow", transform, new Color(bCol.r, bCol.g, bCol.b, 0.55f), edgeGlowW, false, 2, true);
            rightEdgeGlow.alignment = LineAlignment.View;
            rightEdgeCore = SkillFx.NewLine("TubeRightWallCore", transform, wCol, edgeCoreW, false, 2, true);
            rightEdgeCore.alignment = LineAlignment.View;

            // Vành miệng ống kép trên đỉnh (Top Double Glowing Rim)
            topRimOuter = SkillFx.NewCircle("TubeTopOuterRim", transform, tCol, r, edgeGlowW * 0.72f, 36);
            topRimOuter.transform.localPosition = new Vector3(0f, h, 0f);

            topRimCore = SkillFx.NewCircle("TubeTopCoreRim", transform, wCol, r, edgeCoreW * 0.85f, 36);
            topRimCore.transform.localPosition = new Vector3(0f, h, 0f);

            topRimSub = SkillFx.NewCircle("TubeTopSubRim", transform, Color.Lerp(bCol, tCol, 0.65f), r * 0.99f, edgeCoreW * 0.95f, 36);
            topRimSub.transform.localPosition = new Vector3(0f, h * 0.92f, 0f);

            // Vành chân ống (Bottom Tube Base Rim)
            botRim = SkillFx.NewCircle("TubeBottomRim", transform, bCol, r, edgeGlowW * 0.68f, 36);
            botRim.transform.localPosition = new Vector3(0f, 0.002f, 0f);

            // Vòng quét Hologram trượt dọc thân ống (Animated Scan Ring)
            scanRing = SkillFx.NewCircle("TubeScanRing", transform, Color.Lerp(bCol, wCol, 0.5f), r * 1.005f, edgeCoreW * 0.90f, 36);
            scanRing.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);

            ApplyGradientToVerticalLines();
            UpdateSilhouetteWalls();
        }

        public void SetColors(Color newBottom, Color newTop)
        {
            bottomCol = new Color(newBottom.r, newBottom.g, newBottom.b, 1f);
            topCol = new Color(newTop.r, newTop.g, newTop.b, 1f);

            if (outerMf != null && outerMf.sharedMesh != null)
            {
                RecolorCylinderMesh(outerMf.sharedMesh, bottomCol, topCol, 0.92f);
            }
            if (innerMf != null && innerMf.sharedMesh != null)
            {
                RecolorCylinderMesh(innerMf.sharedMesh, topCol, bottomCol, 0.58f);
            }

            ApplyGradientToVerticalLines();
        }

        private static void RecolorCylinderMesh(Mesh m, Color bCol, Color tCol, float opacityScale)
        {
            var verts = m.vertices;
            var cols = new Color[verts.Length];
            float maxH = 0.001f;
            for (int i = 0; i < verts.Length; i++)
                if (verts[i].y > maxH) maxH = verts[i].y;

            for (int i = 0; i < verts.Length; i++)
            {
                float v = Mathf.Clamp01(verts[i].y / maxH);
                Color c = Color.Lerp(bCol, tCol, Mathf.SmoothStep(0f, 1f, v));
                float alphaCurve = Mathf.Lerp(0.96f, 0.76f, Mathf.Sin(v * Mathf.PI));
                if (v > 0.88f) alphaCurve = Mathf.Lerp(alphaCurve, 0.98f, (v - 0.88f) / 0.12f);
                c.a = Mathf.Clamp01(alphaCurve * opacityScale);
                cols[i] = c;
            }
            m.colors = cols;
        }

        private void ApplyGradientToVerticalLines()
        {
            Color bGlow = new Color(bottomCol.r, bottomCol.g, bottomCol.b, 0.65f);
            Color tGlow = new Color(topCol.r, topCol.g, topCol.b, 0.55f);
            Color bCore = Color.Lerp(bottomCol, whiteCol, 0.65f);
            Color tCore = Color.Lerp(topCol, whiteCol, 0.50f);

            if (leftEdgeGlow != null) { leftEdgeGlow.startColor = bGlow; leftEdgeGlow.endColor = tGlow; }
            if (rightEdgeGlow != null) { rightEdgeGlow.startColor = bGlow; rightEdgeGlow.endColor = tGlow; }
            if (leftEdgeCore != null) { leftEdgeCore.startColor = bCore; leftEdgeCore.endColor = tCore; }
            if (rightEdgeCore != null) { rightEdgeCore.startColor = bCore; rightEdgeCore.endColor = tCore; }

            if (topRimOuter != null) { topRimOuter.startColor = topCol; topRimOuter.endColor = topCol; }
            if (topRimSub != null)
            {
                Color sub = Color.Lerp(bottomCol, topCol, 0.65f);
                topRimSub.startColor = sub;
                topRimSub.endColor = sub;
            }
            if (botRim != null) { botRim.startColor = bottomCol; botRim.endColor = bottomCol; }
            if (scanRing != null)
            {
                Color sc = Color.Lerp(bottomCol, whiteCol, 0.55f);
                scanRing.startColor = sc;
                scanRing.endColor = sc;
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (outerWall != null) outerWall.Rotate(0f, 28f * dt, 0f, Space.Self);
            if (innerWall != null) innerWall.Rotate(0f, -42f * dt, 0f, Space.Self);

            if (scanRing != null)
            {
                float scanPhase = Mathf.Repeat(Time.time * 0.72f, 1f);
                float scanY = Mathf.Lerp(0.008f, height * 0.94f, scanPhase);
                scanRing.transform.localPosition = new Vector3(0f, scanY, 0f);
            }

            UpdateSilhouetteWalls();
        }

        private void UpdateSilhouetteWalls()
        {
            var cam = UnityEngine.Camera.main;
            Vector3 worldPos = transform.position;
            Vector3 toCam = cam != null ? (cam.transform.position - worldPos) : new Vector3(0f, 1f, -1f);
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 0.0001f) toCam = Vector3.back;
            toCam.Normalize();

            // Vector tiếp tuyến ngang vuông góc với hướng nhìn Camera trong không gian local của ống trụ
            Vector3 worldSide = new Vector3(-toCam.z, 0f, toCam.x);
            Vector3 localSide = transform.InverseTransformDirection(worldSide);
            localSide.y = 0f;
            if (localSide.sqrMagnitude < 0.0001f) localSide = Vector3.right;
            localSide.Normalize();

            Vector3 leftBot = localSide * radius;
            Vector3 leftTop = leftBot + new Vector3(0f, height, 0f);
            Vector3 rightBot = -localSide * radius;
            Vector3 rightTop = rightBot + new Vector3(0f, height, 0f);

            if (leftEdgeGlow != null)
            {
                leftEdgeGlow.SetPosition(0, leftBot);
                leftEdgeGlow.SetPosition(1, leftTop);
            }
            if (leftEdgeCore != null)
            {
                leftEdgeCore.SetPosition(0, leftBot);
                leftEdgeCore.SetPosition(1, leftTop);
            }
            if (rightEdgeGlow != null)
            {
                rightEdgeGlow.SetPosition(0, rightBot);
                rightEdgeGlow.SetPosition(1, rightTop);
            }
            if (rightEdgeCore != null)
            {
                rightEdgeCore.SetPosition(0, rightBot);
                rightEdgeCore.SetPosition(1, rightTop);
            }
        }
    }
}
