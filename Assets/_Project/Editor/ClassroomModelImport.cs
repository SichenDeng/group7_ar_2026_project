using UnityEditor;
using UnityEngine;

namespace ARFunctionLab
{
    internal sealed class ClassroomModelImport : AssetPostprocessor
    {
        private const string ModelPath = "Assets/_Project/Resources/Classroom.fbx";

        private void OnPreprocessModel()
        {
            if (assetPath != ModelPath || !(assetImporter is ModelImporter importer)) return;
            importer.isReadable = true;
            importer.preserveHierarchy = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (assetPath != ModelPath) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            Color color = material.color;
            material.shader = lit;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.28f);
            if (material.name == "Warm light diffuser")
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 0.65f);
            }
        }
    }
}
