using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// Tiling surface textures (Tools/make_textures.py) on the building's materials. Boxes with one of these materials
    /// get texture coordinates in metres, so a brick is as big on a long wall as on a short one.
    /// </summary>
    public static class Surfaces
    {
        private const string TEX = "Assets/Art/Textures/";

        /// <summary>material -> texture, metres one tile of it covers, tint, smoothness</summary>
        private static readonly (string Mat, string Tex, float Metres, Color Tint, float Smooth)[] Table =
        {
            ("EF_HallFloor", "EF_T_Terrazzo", 1.6f, Color.white, 0.55f),
            ("EF_StairTread", "EF_T_Terrazzo", 1.6f, new Color(0.9f, 0.9f, 0.9f), 0.35f),
            ("EF_LabFloor", "EF_T_Vinyl", 2.4f, Color.white, 0.45f),
            ("EF_HallWall", "EF_T_Plaster", 3f, new Color(0.95f, 0.92f, 0.85f), 0.1f),
            ("EF_LabWall", "EF_T_Plaster", 3f, new Color(0.93f, 0.95f, 0.96f), 0.1f),
            ("EF_Concrete", "EF_T_Plaster", 3f, new Color(0.9f, 0.89f, 0.85f), 0.1f),
            ("EF_Facade", "EF_T_Plaster", 4f, new Color(0.93f, 0.87f, 0.74f), 0.1f),
            ("EF_FacadeBrick", "EF_T_Brick", 1.5f, Color.white, 0.1f),
            ("EF_Grass", "EF_T_Grass", 7f, new Color(0.92f, 0.95f, 0.88f), 0f),
            ("EF_Path", "EF_T_Paving", 2.4f, Color.white, 0.1f),
            ("EF_Asphalt", "EF_T_Asphalt", 4f, Color.white, 0.1f),
            ("EF_Bench", "EF_T_Wood", 1f, Color.white, 0.3f),
            ("EF_BlockCream", "EF_T_WindowsCream", 14f, Color.white, 0.15f),
            ("EF_BlockGrey", "EF_T_WindowsGrey", 14f, Color.white, 0.15f),
            ("EF_BlockBrick", "EF_T_WindowsBrick", 14f, Color.white, 0.15f),
        };

        private static readonly Dictionary<string, float> Metres = new Dictionary<string, float>();
        private static readonly Dictionary<Vector3, Mesh> Cubes = new Dictionary<Vector3, Mesh>();

        public static void Apply()
        {
            Cubes.Clear();
            Metres.Clear();
            foreach (var s in Table)
            {
                Metres[s.Mat] = s.Metres;
                var m = BuildingBuilder.Mat(s.Mat, s.Tint, s.Smooth);
                m.SetColor("_BaseColor", s.Tint);
                m.SetFloat("_Smoothness", s.Smooth);
                m.SetTexture("_BaseMap", Load(s.Tex, false));
                var n = Load(s.Tex + "_N", true);
                m.SetTexture("_BumpMap", n);
                if (n != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(m);
            }
            // full metal without anything to reflect is black: rails, lift doors and door frames
            foreach (var n in new[] { "EF_Rail", "EF_ElevatorSteel", "EF_DoorFrame", "EF_WindowFrame", "EF_FenceRail" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/" + n + ".mat");
                if (m == null) continue;
                m.SetFloat("_Metallic", 0.15f);
                m.SetFloat("_Smoothness", 0.5f);
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>A material showing one of the textures as it is.</summary>
        public static Material Textured(string material, string texture, float smooth)
        {
            var m = BuildingBuilder.Mat(material, Color.white, smooth);
            m.SetTexture("_BaseMap", Load(texture, false));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D Load(string name, bool normal)
        {
            string path = TEX + name + ".png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return null;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.anisoLevel != 6 || ti.wrapMode != TextureWrapMode.Repeat)
            {
                ti.textureType = type;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.anisoLevel = 6;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A unit cube of <paramref name="size"/> metres with one of the surface materials: UVs in metres.</summary>
        public static void MetreUvs(GameObject cube, Vector3 size, Material mat)
        {
            if (mat == null || !Metres.TryGetValue(mat.name, out float metres)) return;
            var key = size / metres;
            if (!Cubes.TryGetValue(key, out var mesh) || mesh == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mesh = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
                Object.DestroyImmediate(temp);
                mesh.name = $"Cube_{size.x:F2}_{size.y:F2}_{size.z:F2}";
                var v = mesh.vertices;
                var n = mesh.normals;
                var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = Vector3.Scale(v[i] + Vector3.one * 0.5f, key);
                    Vector3 a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
                    uv[i] = a.y > 0.5f ? new Vector2(p.x, p.z) : a.x > 0.5f ? new Vector2(-n[i].x * p.z, p.y) : new Vector2(n[i].z * p.x, p.y);
                }
                mesh.uv = uv;
                mesh.RecalculateTangents();
                Cubes[key] = mesh;
            }
            cube.GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>Gives a box that was already in the scene one of the surface materials.</summary>
        public static void Repaint(string objectName, string material)
        {
            var go = GameObject.Find(objectName);
            if (go == null || !go.TryGetComponent<MeshRenderer>(out var r)) return;
            var m = BuildingBuilder.Mat(material, Color.white);
            r.sharedMaterial = m;
            MetreUvs(go, go.transform.lossyScale, m);
            EditorUtility.SetDirty(go);
        }
    }
}
