using UnityEditor;

// The terrain renderer batches triangles from Kenney's compact source FBX at runtime.
internal sealed class DungeonRedesignModelImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Contains("/DungeonRedesign/Models/")) return;
        var model = (ModelImporter)assetImporter;
        model.isReadable = true;
        model.materialImportMode = ModelImporterMaterialImportMode.None;
        model.importCameras = false;
        model.importLights = false;
        model.importAnimation = false;
    }
}
