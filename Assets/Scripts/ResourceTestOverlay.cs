#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEditor;

namespace DeerWolfSim
{
    // Editor Play mode only. Uses renderer bounds so grass needs no physics collider.
    // Input handlers also check BlocksPointer so slider drags never place animals.
    [DefaultExecutionOrder(-200)]
    public sealed class ResourceTestOverlay : MonoBehaviour
    {
        private HabitatResource selected;
        private bool visible = false;
        private GUIStyle labelStyle;
        private GUIStyle panelStyle;
        private gameController controller;
        private bool changedSpeed;
        private bool pointerCaptured;
        private static ResourceTestOverlay current;
        private static readonly Rect PanelRect = new Rect(12, 58, 370, 210);

        public static bool BlocksPointer => current != null && current.isActiveAndEnabled
            && (current.pointerCaptured || (current.visible && PanelRect.Contains(
                new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y))));

        private void OnEnable() => current = this;

        public void SetSimulationSpeed(float speed)
        {
            if (!Application.isPlaying || float.IsNaN(speed) || float.IsInfinity(speed)) return;
            if (controller == null) controller = FindAnyObjectByType<gameController>();
            if (controller == null) return;
            controller.gameSpeed = Mathf.Round(Mathf.Clamp(speed, 1, 180) * 10) / 10;
            // gameController.Update remains responsible for assigning Time.timeScale.
            changedSpeed = true;
        }

        private void OnDisable()
        {
            if (current == this) current = null;
            pointerCaptured = false;
            if (!changedSpeed) return;
            if (controller != null) controller.gameSpeed = 1;
            Time.timeScale = 1;
            changedSpeed = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindAnyObjectByType<DayNightCycle>() == null || FindAnyObjectByType<ResourceTestOverlay>() != null) return;
            new GameObject("Resource tester (Editor only)", typeof(ResourceTestOverlay))
                .hideFlags = HideFlags.DontSaveInEditor;
        }

        private void Update()
        {
            // Track the entire drag, including a release outside the overlay.
            if (!Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0)) pointerCaptured = false;
            if (visible && Input.GetMouseButtonDown(0) && BlocksPointer) pointerCaptured = true;
            if (TypingInField()) return;
            if (Input.GetKeyDown(KeyCode.F8)) visible = !visible;
            if (!visible) return;
            if (Input.GetKeyDown(KeyCode.G) && Camera.main != null)
            {
                Select(Pick(Camera.main, Input.mousePosition,
                    FindObjectsByType<HabitatResource>()));
            }
            if (selected == null) return;
            if (Input.GetKeyDown(KeyCode.C)) selected.Consume(selected.Capacity * .25f);
            if (Input.GetKeyDown(KeyCode.X)) selected.Deplete();
            if (Input.GetKeyDown(KeyCode.J)) AdvanceDay();
        }

        private static bool TypingInField()
        {
            var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (current == null) return false;
            var tmp = current.GetComponent<TMPro.TMP_InputField>();
            var legacy = current.GetComponent<UnityEngine.UI.InputField>();
            return (tmp != null && tmp.isFocused) || (legacy != null && legacy.isFocused);
        }

        public void Select(HabitatResource resource)
        {
            selected = resource;
            if (selected == null) return;
            // Update the Inspector without taking keyboard focus away from the Game view.
            Selection.activeGameObject = selected.gameObject;
            EditorGUIUtility.PingObject(selected.gameObject);
        }

        private void AdvanceDay()
        {
            foreach (var cycle in FindObjectsByType<DayNightCycle>())
                if (cycle.gameObject.scene == selected.gameObject.scene && cycle.Clock != null)
                {
                    cycle.Clock.Advance(1, 1);
                    foreach (var resource in FindObjectsByType<HabitatResource>())
                        if (resource.gameObject.scene == selected.gameObject.scene) resource.Refresh();
                    return;
                }
        }

        public static HabitatResource Pick(Camera camera, Vector2 screenPoint, HabitatResource[] resources)
        {
            if (camera == null || !camera.pixelRect.Contains(screenPoint)) return null;
            Ray ray = camera.ScreenPointToRay(screenPoint);
            HabitatResource exact = null, nearby = null;
            float closestHit = float.PositiveInfinity, closestPixels = 12;
            foreach (var resource in resources)
            {
                if (resource == null || !resource.isActiveAndEnabled || !TryBounds(resource, out Bounds bounds)) continue;
                if ((camera.cullingMask & (1 << resource.gameObject.layer)) == 0) continue;
                Vector3 projected = camera.WorldToScreenPoint(bounds.center);
                if (projected.z < camera.nearClipPlane || projected.z > camera.farClipPlane) continue;
                if (bounds.IntersectRay(ray, out float distance) && distance < closestHit)
                {
                    exact = resource;
                    closestHit = distance;
                }
                float pixels = Vector2.Distance(screenPoint, new Vector2(projected.x, projected.y));
                if (pixels < closestPixels)
                {
                    nearby = resource;
                    closestPixels = pixels;
                }
            }
            // Exact bounds take priority; the small screen-space allowance makes tiny
            // grass patches selectable when zoomed out. Hidden grass can be reselected.
            return exact != null ? exact : nearby;
        }

        public static bool TryBounds(HabitatResource resource, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var renderer in resource.GetComponentsInChildren<Renderer>(true))
            {
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
            }
            return found;
        }

        private void OnGUI()
        {
            if (!visible) return;
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                labelStyle.normal.textColor = Color.yellow;
                panelStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, padding = new RectOffset(12, 12, 10, 10) };
            }
            string status = selected == null ? "Point at grass or a pond and press G."
                : $"{selected.Kind} ({selected.transform.position.x:0}, {selected.transform.position.z:0})   {selected.Amount:0.#}/{selected.Capacity:0.#}\n"
                  + (selected.IsDepleted ? $"Regrows in {selected.DaysUntilRegrowth:0.00} game days."
                      : $"Next depletion: {selected.NextRecoveryDays} game day(s) to regrow.");
            GUI.Box(PanelRect, "RESOURCE TESTER — Editor only\n" + status
                + "\nG: select under pointer   C: consume 25%\nX: deplete   J: advance calendar 1 day\nF8: hide/show tester", panelStyle);
            if (controller == null) controller = FindAnyObjectByType<gameController>();
            GUI.Label(new Rect(24, 194, 340, 24), controller != null
                ? $"Simulation speed: {controller.gameSpeed:0.0}x" : "Simulation speed: no game controller", labelStyle);
            using (new EditorGUI.DisabledScope(controller == null))
            {
                EditorGUI.BeginChangeCheck();
                float speed = GUI.HorizontalSlider(new Rect(24, 234, 242, 20), controller != null ? controller.gameSpeed : 1, 1, 180);
                if (EditorGUI.EndChangeCheck()) SetSimulationSpeed(speed);
                if (GUI.Button(new Rect(280, 224, 88, 28), "Reset 1x")) SetSimulationSpeed(1);
            }
            if (selected == null || Camera.main == null || !TryBounds(selected, out Bounds bounds)) return;
            var camera = Camera.main;
            Vector3 center = camera.WorldToScreenPoint(bounds.center);
            if (center.z <= camera.nearClipPlane) return;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 point = camera.WorldToScreenPoint(corner);
                if (point.z <= camera.nearClipPlane) return;
                Vector2 guiPoint = new Vector2(point.x, Screen.height - point.y);
                min = Vector2.Min(min, guiPoint);
                max = Vector2.Max(max, guiPoint);
            }
            Vector2 size = Vector2.Max(max - min + Vector2.one * 8, Vector2.one * 28);
            Vector2 middle = (min + max) / 2;
            var rect = new Rect(middle - size / 2, size);
            Color previous = GUI.color;
            GUI.color = Color.yellow;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2, rect.width, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - 2, rect.y, 2, rect.height), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(rect.x, rect.yMax + 2, 250, 24), $"{selected.Kind} — {(selected.IsDepleted ? "regrowing" : "selected")}", labelStyle);
        }
    }
}
#endif
