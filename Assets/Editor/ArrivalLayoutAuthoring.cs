using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ArrivalLayoutAuthoring
{
    const string Folder = "Assets/Resources/Arrival/";
    const string LayoutPath = Folder + "SpindleQuay.prefab";
    static readonly int[] LightProperties =
    {
        Shader.PropertyToID("_SkySun"), Shader.PropertyToID("_SkyCycle"), Shader.PropertyToID("_ValleyAmbient"),
        Shader.PropertyToID("_ValleySunlight"), Shader.PropertyToID("_ValleyHaze")
    };
    static readonly Vector4[] PreviewLight =
    {
        new(-.48f,.63f,-.61f,0), new(.25f,.1f,0,0), new(.67f,.72f,.75f,1),
        new(.90f,.82f,.70f,1), new(.66f,.73f,.76f,1)
    };
    static readonly Vector4[] savedLight = new Vector4[LightProperties.Length];
    static Camera previewCamera;

    // The valley supplies these globals in play mode. A prefab stage has no valley.
    // Set them for its Scene View camera only and restore them after that render.
    [InitializeOnLoadMethod]
    static void RegisterPreview()
    {
        Camera.onPreRender += BeginPreview;
        Camera.onPostRender += EndPreview;
    }

    static void BeginPreview(Camera camera)
    {
        if (camera.cameraType != CameraType.SceneView || Application.isPlaying ||
            PrefabStageUtility.GetCurrentPrefabStage()?.assetPath != LayoutPath) return;
        previewCamera = camera;
        for (int i = 0; i < LightProperties.Length; i++)
        {
            savedLight[i] = Shader.GetGlobalVector(LightProperties[i]);
            Shader.SetGlobalVector(LightProperties[i], PreviewLight[i]);
        }
    }

    static void EndPreview(Camera camera)
    {
        if (camera != previewCamera) return;
        for (int i = 0; i < LightProperties.Length; i++)
            Shader.SetGlobalVector(LightProperties[i], savedLight[i]);
        previewCamera = null;
    }

    [DrawGizmo(GizmoType.Selected | GizmoType.InSelectionHierarchy)]
    static void ShowSightlines(ArrivalLayout layout, GizmoType unused)
    {
        if (!layout.groundEye || !layout.birdEye || !layout.witnessTarget) return;
        var previousColor = Gizmos.color;
        Gizmos.color = new Color(.92f,.75f,.49f);
        Gizmos.DrawWireSphere(layout.groundEye.position, .07f);
        Gizmos.DrawRay(layout.groundEye.position, layout.groundEye.forward * .65f);
        Gizmos.color = new Color(.47f,.82f,.86f);
        Gizmos.DrawWireSphere(layout.birdEye.position, .07f);
        Gizmos.DrawLine(layout.birdEye.position, layout.witnessTarget.position);
        Gizmos.DrawWireSphere(layout.witnessTarget.position, .06f);
        Gizmos.color = previousColor;
    }

    [MenuItem("Skyborne/Open Arrival Set")]
    public static void Open()
    {
        Create();
        PrefabStageUtility.OpenPrefab(LayoutPath);
    }

    // Bootstrap a new checkout only. Once present, the prefab is the source of staging.
    public static void Create()
    {
        if (File.Exists(LayoutPath))
        {
            var existing = Asset<GameObject>(LayoutPath);
            if (!existing.GetComponent<ArrivalLayout>())
                throw new InvalidOperationException("The existing SpindleQuay prefab has no ArrivalLayout component.");
            return;
        }

        var stage = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("SpindleQuay");
            SceneManager.MoveGameObjectToScene(root, stage);
            var layout = root.AddComponent<ArrivalLayout>();
            Populate(layout);
            PrefabUtility.SaveAsPrefabAsset(root, LayoutPath, out var saved);
            if (!saved) throw new IOException("Could not save " + LayoutPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(stage);
        }
    }

    static void Populate(ArrivalLayout layout)
    {
        var root = layout.transform;
        var company = layout.company = Marker(root, "Waiting at the first crossing", Vector3.zero);
        var paint = Shared("PlatformPaint", "Assets/Resources/FlightLandscape/PaintedLand.shader");
        var paper = Shared("StationPaper", Folder + "Print.shader", Asset<Texture2D>(Folder + "UpperLinePrint.jpg"));
        var mist = Shared("CabinCondensation", Folder + "WindowMist.shader");
        var shadow = Shared("PlatformShadows", Folder + "ContactShadow.shader");
        AddFerry(layout, paint);
        var quay = Model(root, "Quay", Vector3.zero, 0, paint);
        var deck = Part(quay, "Quay structure").GetComponent<MeshRenderer>();
        Paint(deck, DeckMaterial());
        PrefabUtility.RecordPrefabInstancePropertyModifications(deck);
        Card(root, "Upper Line lithograph", new(2.26f,1.54f,2.928f), new(.76f,1.14f,1), Quaternion.identity, paper);
        layout.foggedSash = Card(root, "Fogged rear sash", new(-3.60f,1.627f,4.91f), new(2.10f,1.155f,1), Quaternion.Euler(0,180,0), mist);

        var porter = Model(company, "Porter", new(.76f,0,1.45f), 192, paint);
        var trolley = Model(company, "BirthdayCake", new(.055f,0,.97f), 180, paint);
        var suitcase = Model(company, "Case", new(.94f,0,-.15f), 153, paint);
        layout.passenger = Model(company, "Passenger", new(-.76f,0,3.63f), 164, paint);
        layout.leftShin = Part(layout.passenger, "LeftLeg");
        layout.rightShin = Part(layout.passenger, "RightLeg");
        layout.carrier = Part(trolley, "Carrier");
        layout.shearwater = Model(company, "QuayBird", new(-1.17f,1.69f,2.48f), 133, paint);

        Vector3 cabinFloor = new(-3.73f,.292f,4.53f);
        Vector3 socket = new(.18f,1.28f,-.012f);
        Vector3 rag = new(.398f,1.558f,.366f);
        Model(company, "WindowWitness", cabinFloor, 0, paint);
        layout.shoulder = Marker(company, "Shoulder inside rear sash", cabinFloor + socket);
        Model(layout.shoulder, "WipingSleeve", -socket, 0, paint);
        layout.clothTarget = Marker(layout.shoulder, "Centre of cloth", rag - socket);
        layout.witnessTarget = Marker(root, "Witness sightline", cabinFloor + rag);
        layout.groundEye = Marker(root, "Detective's eye", new(0,1.58f,-1.50f));
        layout.birdEye = Marker(root, "Shearwater's eye", new(-2.78f,2.75f,7.32f));
        layout.birdEye.LookAt(layout.witnessTarget);

        Contact(porter, .68f,.43f, shadow);
        Contact(trolley, .83f,.61f, shadow);
        Contact(suitcase, .55f,.28f, shadow);
        Contact(layout.passenger, 1.17f,.67f, shadow);

        layout.platformBell = Marker(root, "Platform signal", new(1.64f,2.74f,3.13f)).gameObject.AddComponent<AudioSource>();
        layout.platformBell.playOnAwake = false;
        layout.platformBell.spatialBlend = 1;
        layout.platformBell.minDistance = 2.8f;
        layout.platformBell.maxDistance = 30;
        layout.platformBell.volume = .44f;
        layout.platformBell.clip = Asset<AudioClip>(Folder + "PlatformBell.wav");
    }

    internal static void AddFerry(ArrivalLayout layout, Material paint)
    {
        // The sill meets the front edge of the platform. Leave the sightline
        // through the saloon towards the station lettering and the porter.
        layout.ferry = Model(layout.transform, "InboundFerry", new(-.47f,0,-3.44f), 0, paint);
        layout.ferryEye = Marker(layout.ferry, "Detective aboard the ferry", new(0,1.60f,-2.18f));
        layout.portGate = Part(layout.ferry, "PortGate");
        layout.starboardGate = Part(layout.ferry, "StarboardGate");
    }

    static T Asset<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing arrival asset", path);

    static Material Shared(string name, string shaderPath, Texture2D texture = null)
    {
        var path = Folder + name + ".mat";
        if (File.Exists(path)) return Asset<Material>(path);
        var material = new Material(Asset<Shader>(shaderPath)) { name = name };
        if (texture) material.mainTexture = texture;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Material DeckMaterial()
    {
        const string path = Folder + "QuayOak.mat";
        if (File.Exists(path)) return Asset<Material>(path);
        var material = new Material(Asset<Shader>(Folder + "OakDeck.shader")) { name = "QuayOak" };
        material.SetTexture("_Grain", Resources.Load<Texture2D>("Arrival/OakGrain") ??
            throw new FileNotFoundException("Missing Arrival/OakGrain"));
        material.SetTexture("_Occlusion", Resources.Load<Texture2D>("Arrival/DeckOcclusion") ??
            throw new FileNotFoundException("Missing Arrival/DeckOcclusion"));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Transform Marker(Transform parent, string name, Vector3 position)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        child.localPosition = position;
        return child;
    }

    static void Paint(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static Transform Model(Transform parent, string name, Vector3 position, float yaw, Material paint)
    {
        var model = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(Folder + name + ".fbx"), parent);
        model.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0,yaw,0));
        PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            Paint(renderer, paint);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        return model.transform;
    }

    static Transform Part(Transform model, string name)
    {
        foreach (var node in model.GetComponentsInChildren<Transform>(true))
            if (node.name == name) return node;
        throw new InvalidOperationException($"Missing {name} in {model.name}");
    }

    static MeshRenderer Card(Transform parent, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
    {
        var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(card.GetComponent<Collider>());
        card.name = name;
        card.transform.SetParent(parent, false);
        card.transform.SetLocalPositionAndRotation(position, rotation);
        card.transform.localScale = scale;
        var renderer = card.GetComponent<MeshRenderer>();
        Paint(renderer, material);
        return renderer;
    }

    static void Contact(Transform actor, float width, float depth, Material shadow)
    {
        // Parent to the linked actor so changing its staging also moves its footprint.
        var faceUp = Quaternion.Inverse(actor.localRotation) * Quaternion.Euler(90,0,0);
        Card(actor, "Contact shadow", new(0,.007f,0), new(width,depth,1), faceUp, shadow);
    }
}
