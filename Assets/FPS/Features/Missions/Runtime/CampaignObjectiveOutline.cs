using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Outline = QuickOutline.Outline;

namespace FPS
{
    /// <summary>
    /// FB-06: the objective's own props get a thin outline in the objective colour while the objective is marked (V).
    /// Static batching swaps the props' meshes for the scene's combined mesh, so the original meshes are authored
    /// here and outlined through a single-submesh proxy under each prop; QuickOutline needs them Read/Write.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampaignObjectiveOutline : MonoBehaviour
    {
        [Serializable]
        public struct Part
        {
            public Transform visual;
            public Mesh mesh;
        }

        public const float Width = 3f;

        [Tooltip("The props this objective is made of: each transform with the (unbatched, Read/Write) mesh it renders.")]
        [SerializeField] private Part[] parts = Array.Empty<Part>();

        private readonly List<(GameObject proxy, Outline outline, Mesh mesh)> built = new();
        private bool builtOnce;

        public IReadOnlyList<Part> Parts => parts;

        public void SetParts(Part[] value) => parts = value ?? Array.Empty<Part>();

        public void SetMarked(bool marked, Color color)
        {
            if (marked && !builtOnce) Build();
            foreach (var (proxy, outline, _) in built)
            {
                if (proxy == null || outline == null) continue;
                outline.OutlineColor = color;
                proxy.SetActive(marked);
                outline.enabled = marked;
            }
        }

        private void Build()
        {
            builtOnce = true;
            foreach (Part part in parts)
            {
                if (part.visual == null || part.mesh == null) continue;
                if (!part.mesh.isReadable)
                {
                    Debug.LogWarning($"[CampaignObjectiveOutline] {name}: mesh {part.mesh.name} needs Read/Write for the outline.", this);
                    continue;
                }
                var proxy = new GameObject("Objective outline");
                proxy.layer = part.visual.gameObject.layer;
                proxy.transform.SetParent(part.visual, false);
                Mesh mesh = SingleSubmesh(part.mesh);
                proxy.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = proxy.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = Array.Empty<Material>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var outline = proxy.AddComponent<Outline>();
                outline.OutlineMode = Outline.Mode.OutlineVisible;
                outline.OutlineWidth = Width;
                outline.enabled = false;
                proxy.SetActive(false);
                built.Add((proxy, outline, mesh));
            }
        }

        /// <summary>All of the prop's triangles in one submesh, so QuickOutline's mask and fill cover the whole prop.</summary>
        private static Mesh SingleSubmesh(Mesh source)
        {
            var mesh = new Mesh { name = source.name + " (objective outline)", indexFormat = source.indexFormat };
            mesh.SetVertices(source.vertices);
            mesh.SetNormals(source.normals);
            var triangles = new List<int>();
            for (int i = 0; i < source.subMeshCount; i++) triangles.AddRange(source.GetTriangles(i));
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = source.bounds;
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (var (proxy, _, mesh) in built)
            {
                if (proxy != null) Destroy(proxy);
                if (mesh != null) Destroy(mesh);
            }
            built.Clear();
        }
    }
}
