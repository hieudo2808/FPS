using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPS.EditorTools
{
    /// <summary>
    /// Authoring tool: builds the outline shell children of a pickup from its own meshes (no new geometry) and
    /// stores them in SurvivalPickupPresentation.outlineRenderers. Run it from the component's context menu.
    /// </summary>
    public static class PickupOutlineBaker
    {
        private const string ShellName = "InteractionOutline";

        [MenuItem("CONTEXT/SurvivalPickupPresentation/Bake Outline Shells")]
        private static void BakeFromContext(MenuCommand command) => Bake((SurvivalPickupPresentation)command.context);

        public static int Bake(SurvivalPickupPresentation presentation)
        {
            var serialized = new SerializedObject(presentation);
            var material = serialized.FindProperty("outlineMaterial").objectReferenceValue as Material;
            if (material == null)
            {
                Debug.LogWarning("Assign the outline material before baking.", presentation);
                return 0;
            }
            var visual = serialized.FindProperty("visual").objectReferenceValue as Transform;
            Transform root = visual != null ? visual : presentation.transform;
            var owner = presentation.GetComponentInParent<IInteractable>(true);

            foreach (var old in root.GetComponentsInChildren<Transform>(true))
                if (old != null && old != root && old.name == ShellName)
                    Undo.DestroyObjectImmediate(old.gameObject);

            var shells = new List<Renderer>();
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.sharedMesh == null || mesh.GetComponentInParent<IInteractable>(true) != owner) continue;
                var shell = new GameObject(ShellName, typeof(MeshFilter), typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(shell, "Bake Outline Shells");
                shell.transform.SetParent(mesh.transform, false);
                shell.layer = mesh.gameObject.layer;
                shell.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var renderer = shell.GetComponent<MeshRenderer>();
                var materials = new Material[mesh.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.forceRenderingOff = true;
                shells.Add(renderer);
            }

            var array = serialized.FindProperty("outlineRenderers");
            array.arraySize = shells.Count;
            for (int i = 0; i < shells.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = shells[i];
            serialized.ApplyModifiedProperties();
            return shells.Count;
        }
    }
}
