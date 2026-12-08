using UnityEngine;

namespace FPS
{
    internal sealed class HelicopterInsertionRope
    {
        internal readonly struct Curve
        {
            private readonly Vector3 top, end, outward, sideways;
            private readonly float time, extension, load;

            public Curve(Vector3 top, Vector3 end, Quaternion orientation, float time, float extension, float load)
            {
                this.top = top;
                this.end = end;
                outward = Vector3.ProjectOnPlane(orientation * Vector3.forward, Vector3.up).normalized;
                sideways = Vector3.ProjectOnPlane(orientation * Vector3.right, Vector3.up).normalized;
                this.time = time;
                this.extension = extension;
                this.load = load;
            }

            public Vector3 Offset(float depth)
            {
                // The bend and the ripple both vanish at the cabin sill and the rope tip.
                float envelope = 4f * depth * (1f - depth) * extension;
                float ripple = Mathf.Sin(time * 8f - depth * 7f) * (.025f + .04f * load);
                float swing = Mathf.Sin(time * 3.4f - depth * 2f) * (.055f + .055f * load);
                return envelope * (outward * (.06f + .13f * load + ripple) + sideways * swing);
            }

            public Vector3 AtHeight(float height)
            {
                float depth = Mathf.InverseLerp(top.y, end.y, height);
                return Vector3.Lerp(top, end, depth) + Offset(depth);
            }
        }

        private readonly MeshFilter filter;
        private readonly Mesh original, mesh;
        private readonly Vector3[] rest, vertices;
        private readonly float[] depths;

        public HelicopterInsertionRope(Transform root)
        {
            filter = root.GetComponentInChildren<MeshFilter>(true);
            original = filter != null ? filter.sharedMesh : null;
            if (original == null || !original.isReadable) return;

            rest = original.vertices;
            vertices = new Vector3[rest.Length];
            depths = new float[rest.Length];
            Matrix4x4 meshToRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            float shortest = float.PositiveInfinity, longest = float.NegativeInfinity;
            for (int i = 0; i < rest.Length; i++)
            {
                float depth = -meshToRoot.MultiplyPoint3x4(rest[i]).y;
                depths[i] = depth;
                shortest = Mathf.Min(shortest, depth);
                longest = Mathf.Max(longest, depth);
            }
            for (int i = 0; i < depths.Length; i++)
                depths[i] = Mathf.InverseLerp(shortest, longest, depths[i]);

            mesh = Object.Instantiate(original);
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
        }

        public void Apply(Curve curve)
        {
            if (mesh == null || filter == null) return;
            Matrix4x4 worldToMesh = filter.transform.worldToLocalMatrix;
            for (int i = 0; i < rest.Length; i++)
                vertices[i] = rest[i] + worldToMesh.MultiplyVector(curve.Offset(depths[i]));
            mesh.vertices = vertices;
        }

        public void Release()
        {
            if (mesh == null) return;
            if (filter != null && filter.sharedMesh == mesh) filter.sharedMesh = original;
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
    }
}
