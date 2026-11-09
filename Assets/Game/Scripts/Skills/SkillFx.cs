using System.Collections.Generic;
using UnityEngine;

namespace Game.Billiards.Skills
{
    /// <summary>Hiệu ứng hình ảnh dùng chung cho Tuyệt Kỹ (đường sáng, vòng tròn, lưới băng gồ ghề).</summary>
    public static class SkillFx
    {
        private static readonly Dictionary<int, Material> unlitCache = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> alphaCache = new Dictionary<int, Material>();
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
        private static Material gwBaseNebulaMat;
        private static Material gwInnerSwirlMat;
        private static Material gwRunicRimMat;
        private static Material gwBallRippleMat;
        private static Material odRailgunHaloMat;
        private static Material odContactFlashMat;
        private static Material odSparkParticleMat;
        private static Texture2D odSparkParticleTex;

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
            return m;
        }

        /// <summary>Tạo Mesh Trụ Pha Lê Lục Giác 3D có chóp nhọn (Obelisk) cho cổng Phong Ấn Lỗ.</summary>
        public static Mesh BuildCrystalObeliskMesh(float baseRadius, float height)
        {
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
            return m;
        }

        /// <summary>Tạo Mesh tấm màn chắn năng lượng thẳng đứng (2 mặt) căng giữa 2 trụ Phong Ấn Lỗ.</summary>
        public static Mesh BuildVerticalBarrierMesh(float width, float height)
        {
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
            Color emerald = new Color(0.14f, 1.0f, 0.66f, 1f);
            Color gold = new Color(1.0f, 0.85f, 0.30f, 1f);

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
    }
}
