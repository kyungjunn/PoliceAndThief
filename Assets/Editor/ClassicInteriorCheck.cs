using System;
using System.Linq;
using CatchMe;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ClassicInteriorCheck
{
    [MenuItem("Tools/ThiefTag/Check classic interior")]
    public static void Verify()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        CheckScene("InGame", scene =>
        {
            var game = scene.GetRootGameObjects().Single().GetComponent<InGame>();
            Require(game && game.chaseCamera && game.mainCanvas && game.mainCanvas.GetComponent<MatchScreen>(), "match presentation");
            Require(game.GetComponentsInChildren<Collider>().Length == 0, "geometry in InGame");
        });
        CheckScene("Classic_Blockout", scene =>
        {
            var arena = scene.GetRootGameObjects().Single().GetComponent<ClassicArena>();
            Require(arena && arena.interiorBounds && !arena.GetComponentInChildren<Camera>() &&
                !arena.GetComponentInChildren<Canvas>(), "map ownership");
            var targets = arena.Targets;
            Require(targets.Length == 4 && targets.Count(t => t is NetworkDoor) == 2, "two doors and two spots");
            Physics.SyncTransforms();
            foreach (var target in targets)
            {
                var net = target.GetComponent<NetworkObject>();
                Require(net && target.interactPoint && target.mechanism && target.mechanism.clip, target.name);
                if (target is NetworkDoor door)
                {
                    Require(door.hinge && door.leaf && door.leaf.transform.IsChildOf(door.hinge), door.name + " leaf");
                    continue;
                }
                var spot = (HideSpot)target;
                Require(spot.cameraAnchor && (spot.underDesk || spot.hinge && spot.panel), spot.name + " presentation");
                foreach (var marker in new[] { spot.hideAnchor, spot.exitAnchor, spot.alternateExit })
                {
                    Require(marker, spot.name + " marker");
                    float height = spot.underDesk && marker == spot.hideAnchor ? .88f : 1.8f;
                    var feet = marker.position;
                    Require(!Physics.CheckCapsule(feet + Vector3.up * .375f, feet + Vector3.up * (height - .36f),
                        .36f, 1, QueryTriggerInteraction.Ignore), spot.name + "/" + marker.name + " blocked");
                }
                var eye = spot.transform.TransformPoint(new Vector3(0, 1, -1.5f));
                var body = spot.hideAnchor.position + Vector3.up * (spot.underDesk ? .48f : 1);
                Require(ClassicArena.Visible(eye, body) == spot.underDesk, spot.name + " arrest sightline");
            }
        });
        Debug.Log("Classic interior scene ownership, references, capsules and sightlines passed.");
    }

    static void CheckScene(string name, Action<Scene> check)
    {
        var scene = SceneManager.GetSceneByName(name);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Additive);
        try { check(scene); }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }

    static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Classic interior check failed: " + label);
    }
}
