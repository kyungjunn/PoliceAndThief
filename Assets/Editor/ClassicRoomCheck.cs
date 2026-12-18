using System;
using System.Collections.Generic;
using System.Linq;
using CatchMe;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class ClassicRoomCheck
{
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    [MenuItem("Tools/ThiefTag/Check classic rooms")]
    public static void Verify()
    {
        int valid = 0;
        for (int n = 0; n <= 9; n++)
            for (int police = -1; police <= 9; police++)
            {
                bool allowed = ClassicRules.Valid(n, police);
                Check(allowed == (n >= 4 && n <= 8 && police >= 1 && police * 2 < n), $"rules {n}/{police}");
                if (allowed) valid++;
                if (n >= 1 && n < 4)
                    Check(ClassicRules.Valid(n, police, true) == (police == 1), "reserved police");
            }
        Check(valid == 11, "combination count");
        var rules = AssetDatabase.LoadAssetAtPath<RoundConfig>("Assets/Data/Classic.asset");
        Check(rules.ArrestCooldownFor(1) == 4 && rules.ArrestCooldownFor(2) == 6 &&
              rules.ArrestCooldownFor(3) == 8, "arrest cooldown by police count");
        foreach (int width in new[] { 1280, 1920 }) CheckCanvas(width);
        Debug.Log("[RoomCheck] rules, lobby, modal and HUD passed");
    }

    static void CheckCanvas(int width)
    {
        const string folder = "Assets/Prefabs/UI/Canvases/";
        foreach (string name in new[] { "TeamLobbyCanvas", "MainCanvas" })
        {
            var root = PrefabUtility.LoadPrefabContents(folder + name + ".prefab");
            try
            {
                var canvas = root.GetComponent<Canvas>();
                var scaler = root.GetComponent<CanvasScaler>();
                Check(scaler.referenceResolution == new Vector2(1920, 1080), "reference resolution");
                scaler.enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = scaler.referenceResolution;
                rect.localScale = Vector3.one * (width / 1920f);
                rect.pivot = Vector2.one * .5f;
                rect.position = Vector3.zero;
                var m = root.GetComponent<MatchScreen>();
                if (m.hud)
                {
                    Check(m.thiefNames.Length == 7 && m.thiefStates.Length == 7, "HUD references");
                    CheckRects(m.thiefNames.Select(t => (RectTransform)t.transform.parent), width);
                    continue;
                }
                var panel = root.GetComponent<RoomSettingsPanel>();
                Check(panel && panel.maps.Length == 3 && m.seats.Length == 8 && m.seatStates.Length == 8, "lobby references");
                Check(m.mapButton.onClick.GetPersistentMethodName(0) == nameof(MatchScreen.OpenSettings), "settings listener");
                for (int n = 4; n <= 8; n++)
                {
                    for (int i = 0; i < 8; i++) m.seats[i].GetComponentInParent<LobbySeat>(true).Layout(i, n > 4);
                    int shown = n > 4 ? 8 : 4;
                    var seats = root.GetComponentsInChildren<LobbySeat>();
                    Check(seats.Length == shown, $"seat count {n}");
                    var areas = seats.Select(s => (RectTransform)s.transform.Find("InteractionArea"));
                    var buttons = m.costumes.Append(m.startButton).Append(m.mapButton).Select(b => (RectTransform)b.transform);
                    CheckRects(areas.Concat(buttons).Append(panel.summary.rectTransform)
                        .Append(panel.message.rectTransform).Append(m.heading.rectTransform), width);
                }
                CheckRects(panel.overlay.GetComponentsInChildren<Button>(true).Select(b => (RectTransform)b.transform), width);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    static void CheckRects(IEnumerable<RectTransform> items, int width)
    {
        var previous = new List<(Rect rect, string name)>();
        var corners = new Vector3[4];
        foreach (var item in items)
        {
            item.GetWorldCorners(corners);
            var bounds = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            Check(bounds.width > 0 && bounds.height > 0 && Mathf.Abs(bounds.center.x) + bounds.width / 2 <= width / 2f + .1f &&
                Mathf.Abs(bounds.center.y) + bounds.height / 2 <= width * 9 / 32f + .1f, $"{width} {item.name} {bounds}");
            bounds.min += Vector2.one * .25f;
            bounds.max -= Vector2.one * .25f;
            foreach (var other in previous)
                Check(!bounds.Overlaps(other.rect), $"{width} {item.name} overlaps {other.name}");
            previous.Add((bounds, item.name));
        }
    }

    public static void CheckArena(ClassicArena arena)
    {
        Check(arena.SpawnError(3, 7) == null, "spawn matrix " + arena.name);
        var prisoners = new List<ChasePlayer>();
        try
        {
            for (int i = 0; i < 15; i++)
            {
                if (!arena.TryPrisonerPosition(prisoners.ToArray(), null, out var spot)) break;
                var prisoner = new GameObject("RoomCheck prisoner").AddComponent<ChasePlayer>();
                prisoner.transform.position = spot;
                prisoners.Add(prisoner);
            }
            Check(prisoners.Count >= 7 && !arena.TryPrisonerPosition(prisoners.ToArray(), null, out _),
                "jail capacity or occupied fallback");
        }
        finally
        {
            foreach (var p in prisoners) Object.DestroyImmediate(p.gameObject);
        }
    }
}
