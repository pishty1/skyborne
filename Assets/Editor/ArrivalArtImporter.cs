using UnityEditor;
using UnityEngine;

internal sealed class ArrivalArtImporter : AssetPostprocessor
{
    void OnPostprocessModel(GameObject model)
    {
        if (assetPath != "Assets/Resources/Arrival/Quay.fbx") return;
        // Project floor UVs in assembly metres. This also handles imported child
        // transforms when an artist re-exports the Blender geometry.
        foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.name != "Quay structure") continue;
            var mesh = filter.sharedMesh;
            var points = mesh.vertices;
            var uv = new Vector2[points.Length];
            var local = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int i = 0; i < uv.Length; ++i)
            {
                var p = local.MultiplyPoint3x4(points[i]);
                uv[i] = new Vector2((p.x + 7)/18, (p.z + 4)/11);
            }
            mesh.uv = uv;
        }
    }

    void OnPreprocessTexture()
    {
        bool ao = assetPath == "Assets/Resources/Arrival/DeckOcclusion.png";
        bool grain = assetPath == "Assets/Resources/Arrival/OakGrain.png";
        bool poster = assetPath == "Assets/Resources/Arrival/UpperLinePrint.jpg";
        if (!ao && !grain && !poster) return;
        var importer = (TextureImporter)assetImporter;
        importer.sRGBTexture = poster;
        importer.wrapMode = grain ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = grain ? 4 : 2;
    }
}
