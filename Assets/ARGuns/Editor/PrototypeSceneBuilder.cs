using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;

namespace ARGuns.Editor
{
    /// <summary>Menu "AR Guns > Crea scena prototipo": genera scena, prefab del giocatore e impostazioni di build.</summary>
    public static class PrototypeSceneBuilder
    {
        const string Root = "Assets/ARGuns";
        const string ScenePath = Root + "/Scenes/ARGuns1v1.unity";
        const string PlayerPrefabPath = Root + "/Prefabs/PlayerAvatar.prefab";

        [MenuItem("AR Guns/Crea scena prototipo")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            ProjectSetup.ConfigureAll();
            Debug.Log("[AR Guns] Scena creata: " + ScenePath + ". Ora puoi fare Build And Run su Android o iOS.");
        }

        public static string Build()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Prefabs");
            AssetDatabase.Refresh();

            WeaponAssets.Build(); // prefab delle armi (modelli low poly)
            var playerPrefab = BuildPlayerPrefab();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- AR
            new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));
            var origin = BuildXrOrigin();

            // --- Rete
            var netGo = new GameObject("Network");
            var nm = netGo.AddComponent<NetworkManager>();
            var transport = netGo.AddComponent<UnityTransport>();
            nm.NetworkConfig ??= new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.PlayerPrefab = playerPrefab;
            nm.NetworkConfig.ConnectionApproval = true;
            netGo.AddComponent<LanDiscovery>();
            netGo.AddComponent<NetworkBootstrap>();

            // --- Gioco
            var game = new GameObject("Game");
            var space = game.AddComponent<SharedSpace>();
            var so = new SerializedObject(space);
            so.FindProperty("imageManager").objectReferenceValue = origin.GetComponent<ARTrackedImageManager>();
            so.FindProperty("planeManager").objectReferenceValue = origin.GetComponent<ARPlaneManager>();
            so.ApplyModifiedPropertiesWithoutUndo();
            var detector = game.AddComponent<PersonDetector>();
            var dso = new SerializedObject(detector);
            dso.FindProperty("cameraManager").objectReferenceValue = origin.GetComponentInChildren<ARCameraManager>();
            dso.ApplyModifiedPropertiesWithoutUndo();
            game.AddComponent<WeaponController>();
            game.AddComponent<CombatEffects>();
            game.AddComponent<HudController>();
            game.AddComponent<AudioFx>();
            game.AddComponent<WeaponViewModel>();
            game.AddComponent<ScopeZoom>();
            game.AddComponent<SoloGame>();

            var light = new GameObject("Directional Light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            return ScenePath;
        }

        static GameObject BuildPlayerPrefab()
        {
            var go = new GameObject("PlayerAvatar");
            go.AddComponent<NetworkObject>();
            go.AddComponent<PlayerNet>();
            PrefabUtility.SaveAsPrefabAsset(go, PlayerPrefabPath);
            Object.DestroyImmediate(go);
            // Secondo salvataggio: NetworkObject calcola il proprio id globale quando l'asset ha un percorso.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            EditorUtility.SetDirty(prefab.GetComponent<NetworkObject>());
            PrefabUtility.SavePrefabAsset(prefab);
            return prefab;
        }

        static GameObject BuildXrOrigin()
        {
            var originGo = new GameObject("XR Origin");
            var xrOrigin = originGo.AddComponent<XROrigin>();
            var images = originGo.AddComponent<ARTrackedImageManager>();
            var imgSo = new SerializedObject(images);
            imgSo.FindProperty("m_SerializedLibrary").objectReferenceValue = MarkerLibrary.GetOrCreate();
            imgSo.FindProperty("m_MaxNumberOfMovingImages").intValue = 1;
            imgSo.ApplyModifiedPropertiesWithoutUndo();
            var planes = originGo.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal;

            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>();

            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            var pos = new InputAction("Position", InputActionType.Value, expectedControlType: "Vector3");
            pos.AddBinding("<XRHMD>/centerEyePosition");
            pos.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rot = new InputAction("Rotation", InputActionType.Value, expectedControlType: "Quaternion");
            rot.AddBinding("<XRHMD>/centerEyeRotation");
            rot.AddBinding("<HandheldARInputDevice>/deviceRotation");
            tpd.positionInput = new InputActionProperty(pos);
            tpd.rotationInput = new InputActionProperty(rot);

            xrOrigin.Camera = cam;
            xrOrigin.CameraFloorOffsetObject = offset;
            xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            return originGo;
        }
    }
}
