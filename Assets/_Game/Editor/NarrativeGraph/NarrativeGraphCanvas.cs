using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace InvestigationGame.Editor
{
    // Native IMGUI canvas; serialization and asset editing stay in the window/model.
    public sealed partial class NarrativeGraphWindow
    {
        private void DrawCanvas(Rect canvas)
        {
            int id = GUIUtility.GetControlID("UnviralNarrativeCanvas".GetHashCode(), FocusType.Passive, canvas);
            if (canvas.width <= 1 || canvas.height <= 1) return;
            _lastCanvas = canvas;
            var positions = layout.Positions();
            if (_fitRequested && Event.current.type == EventType.Repaint)
            {
                Fit(positions, canvas.size);
                _fitRequested = false;
            }
            if (_dragNode != null && positions.ContainsKey(_dragNode)) positions[_dragNode] = _dragPosition;

            GUI.BeginGroup(canvas);
            var bounds = new Rect(0, 0, canvas.width, canvas.height);
            try
            {
                HandleCanvasInput(bounds, positions, id);

                // Canvas is drawn in GUI coordinates; no changes to the editor GUI matrix.
                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(bounds, new Color(.115f, .127f, .15f));
                    DrawGrid(bounds);
                    Handles.BeginGUI();
                    try
                    {
                        foreach (var pair in positions)
                        {
                            foreach (var link in NarrativeGraphModel.Links(pair.Key))
                            {
                                if (link.Target == null || !positions.TryGetValue(link.Target, out var target)) continue;
                                if (link.Source == _linkSource && link.Slot == _linkSlot) continue;
                                DrawCurve(OutputPoint(pair.Key, link.Slot, pair.Value), InputPoint(target), PortColor(link.Source, link.Slot), bounds);
                            }
                        }
                        if (_linkSource != null && positions.TryGetValue(_linkSource, out var source))
                            DrawCurve(OutputPoint(_linkSource, _linkSlot, source), _linkPointer, Active, bounds);
                    }
                    finally { Handles.EndGUI(); }

                    foreach (var pair in positions)
                        if (pair.Key != selected && bounds.Overlaps(NodeRect(pair.Key, pair.Value))) DrawCard(pair.Key, pair.Value);
                    if (selected != null && positions.TryGetValue(selected, out var selectedPosition) &&
                        bounds.Overlaps(NodeRect(selected, selectedPosition))) DrawCard(selected, selectedPosition);

                    var hint = new Rect(8, bounds.height - 23, Mathf.Max(0, bounds.width - 16), 18);
                    EditorGUI.DrawRect(hint, new Color(.11f, .12f, .14f, .85f));
                    GUI.Label(hint, $"{positions.Count} nodes  |  Drag ports to cards • right-click port to disconnect • wheel zoom", LabelStyle(10, Muted));
                }
            }
            finally { GUI.EndGroup(); }
        }

        private void Fit(Dictionary<DialogueNode, Vector2> positions, Vector2 size)
        {
            if (positions.Count == 0) return;
            float minX = positions.Values.Min(value => value.x), minY = positions.Values.Min(value => value.y);
            float maxX = positions.Values.Max(value => value.x + NarrativeGraphModel.NodeWidth);
            float maxY = positions.Max(pair => pair.Value.y + NarrativeGraphModel.Height(pair.Key));
            float width = Mathf.Max(1, maxX - minX), height = Mathf.Max(1, maxY - minY);
            zoom = Mathf.Clamp(Mathf.Min((size.x - 72) / width, (size.y - 72) / height), .2f, 1.15f);
            pan = new Vector2(36, 36) - new Vector2(minX, minY) * zoom;
        }

        private Vector2 ScreenPoint(Vector2 world) => world * zoom + pan;

        private Rect NodeRect(DialogueNode node, Vector2 world) =>
            new Rect(ScreenPoint(world), new Vector2(NarrativeGraphModel.NodeWidth, NarrativeGraphModel.Height(node)) * zoom);

        private Vector2 InputPoint(Vector2 world) =>
            ScreenPoint(world + new Vector2(0f, 16f));

        private static int PortIndex(int slot) => slot == NarrativeGraphModel.Next ? 0 :
            slot == NarrativeGraphModel.Fallback ? 1 : slot + 2;

        private Vector2 OutputPoint(DialogueNode node, int slot, Vector2 world) =>
            ScreenPoint(world + new Vector2(NarrativeGraphModel.NodeWidth,
                NarrativeGraphModel.HeaderHeight + (PortIndex(slot) + .5f) * NarrativeGraphModel.PortHeight));

        private static Color PortColor(DialogueNode node, int slot)
        {
            if (slot == NarrativeGraphModel.Fallback) return Fallback;
            if (slot == NarrativeGraphModel.Next) return node.Choices.Count > 0 ? Muted : Linear;
            if (slot < 0 || slot >= node.Choices.Count || node.Choices[slot] == null || !node.Choices[slot].RecordsDecision) return Linear;
            return node.Choices[slot].Accuracy switch
            {
                ClaimAccuracy.Accurate => Accurate,
                ClaimAccuracy.Inaccurate => Inaccurate,
                _ => Uncertain
            };
        }

        private static string PortLabel(DialogueNode node, int slot)
        {
            if (slot == NarrativeGraphModel.Next) return node.Choices.Count == 0 ? "Next" : "Next (ignored with answers)";
            if (slot == NarrativeGraphModel.Fallback) return "Fallback (hidden / no answers)";
            if (slot < 0 || slot >= node.Choices.Count || node.Choices[slot] == null) return "Missing answer";
            var choice = node.Choices[slot];
            string label = string.IsNullOrWhiteSpace(choice.Label) ? "(empty answer)" : choice.Label.Replace("\n", " ");
            int count = choice.RequiredClues?.Count ?? 0;
            return $"{slot + 1}. {label}" + (count > 0 ? $"  [{count} clue(s)]" : "");
        }

        private void DrawGrid(Rect bounds)
        {
            float minor = 26f * zoom;
            float startX = Mathf.Repeat(pan.x, minor);
            float startY = Mathf.Repeat(pan.y, minor);
            var color = new Color(.19f, .208f, .24f);
            for (float x = startX; x < bounds.width; x += minor)
                EditorGUI.DrawRect(new Rect(x, 0, 1, bounds.height), color);
            for (float y = startY; y < bounds.height; y += minor)
                EditorGUI.DrawRect(new Rect(0, y, bounds.width, 1), color);
        }

        // Draw a clipped cubic curve. Clipping explicitly prevents Handles from painting over the inspector.
        private static void DrawCurve(Vector2 start, Vector2 end, Color color, Rect bounds)
        {
            float tangent = Mathf.Clamp(Mathf.Abs(end.x - start.x) * .5f, 40f, 180f);
            Vector2 a = start + Vector2.right * tangent, b = end - Vector2.right * tangent;
            var previous = start;
            Color old = Handles.color;
            Handles.color = color;
            var points = new List<Vector3>(31);
            for (int i = 1; i <= 30; i++)
            {
                float t = i / 30f, u = 1f - t;
                Vector2 p = u * u * u * start + 3f * u * u * t * a + 3f * u * t * t * b + t * t * t * end;
                Vector2 from = previous, to = p;
                if (Clip(ref from, ref to, bounds))
                {
                    if (points.Count > 0 && (points[points.Count - 1] - (Vector3)from).sqrMagnitude > .01f)
                    {
                        Handles.DrawAAPolyLine(2f, points.ToArray());
                        points.Clear();
                    }
                    if (points.Count == 0) points.Add(from);
                    points.Add(to);
                }
                else if (points.Count > 0)
                {
                    if (points.Count > 1) Handles.DrawAAPolyLine(2f, points.ToArray());
                    points.Clear();
                }
                previous = p;
            }
            if (points.Count > 1) Handles.DrawAAPolyLine(2f, points.ToArray());
            Handles.color = old;
        }

        // Liang-Barsky line clipping.
        private static bool Clip(ref Vector2 from, ref Vector2 to, Rect bounds)
        {
            Vector2 delta = to - from;
            float low = 0, high = 1;
            if (!ClipSide(-delta.x, from.x - bounds.xMin, ref low, ref high) ||
                !ClipSide(delta.x, bounds.xMax - from.x, ref low, ref high) ||
                !ClipSide(-delta.y, from.y - bounds.yMin, ref low, ref high) ||
                !ClipSide(delta.y, bounds.yMax - from.y, ref low, ref high)) return false;
            to = from + delta * high;
            from += delta * low;
            return true;
        }

        private static bool ClipSide(float p, float q, ref float low, ref float high)
        {
            if (Mathf.Approximately(p, 0)) return q >= 0;
            float r = q / p;
            if (p < 0) { if (r > high) return false; low = Mathf.Max(low, r); }
            else { if (r < low) return false; high = Mathf.Min(high, r); }
            return true;
        }

        private readonly Dictionary<(int, Color, bool, bool), GUIStyle> _labelStyles = new();

        private GUIStyle LabelStyle(int size, Color color, bool bold = false, bool wrap = false)
        {
            int fontSize = Mathf.Clamp(Mathf.RoundToInt(size * zoom), 5, 21);
            var key = (fontSize, color, bold, wrap);
            if (_labelStyles.TryGetValue(key, out var cached)) return cached;
            var style = new GUIStyle(EditorStyles.label)
            {
                fontSize = fontSize,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                wordWrap = wrap,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(0, 0, 0, 0)
            };
            style.normal.textColor = color;
            _labelStyles[key] = style;
            return style;
        }

        private Rect LocalRect(Vector2 world, float x, float y, float width, float height) =>
            new Rect(ScreenPoint(world + new Vector2(x, y)), new Vector2(width, height) * zoom);

        private void DrawCard(DialogueNode node, Vector2 world)
        {
            Rect rect = NodeRect(node, world);
            Color border = node == selected ? Active : node == _preview?.Cursor.Current ? Accurate : new Color(.33f, .37f, .43f);
            EditorGUI.DrawRect(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), border);
            EditorGUI.DrawRect(rect, new Color(.19f, .21f, .25f));
            Color header = node == layout.Root ? new Color(.23f, .36f, .58f) : new Color(.28f, .32f, .39f);
            EditorGUI.DrawRect(LocalRect(world, 0, 0, NarrativeGraphModel.NodeWidth, 30), header);
            GUI.Label(LocalRect(world, 12, 5, 256, 24), (node == layout.Root ? "START  •  " : "") + node.name, LabelStyle(13, White, true));
            string speaker = string.IsNullOrEmpty(node.Speaker) ? "(no speaker)" : node.Speaker;
            string line = string.IsNullOrWhiteSpace(node.Text) ? "(empty dialogue)" : node.Text.Replace("\r", "");
            if (line.Length > 150) line = line.Substring(0, 147) + "…";
            GUI.Label(LocalRect(world, 10, 34, 260, 17), speaker, LabelStyle(12, Active, true));
            GUI.Label(LocalRect(world, 10, 50, 260, 29), line, LabelStyle(11, White, wrap: true));
            string info = (node.Voice != null ? "Voice: " + node.Voice.name : "No voice") +
                ((node.RequiredClues?.Count ?? 0) > 0 ? $"  •  {node.RequiredClues.Count} required clue(s)" : "");
            GUI.Label(LocalRect(world, 10, 80, 260, 15), info, LabelStyle(10, Muted));
            DrawPort(InputPoint(world), Linear, true);
            foreach (var link in NarrativeGraphModel.Links(node))
            {
                float y = NarrativeGraphModel.HeaderHeight + PortIndex(link.Slot) * NarrativeGraphModel.PortHeight;
                Color color = PortColor(node, link.Slot);
                EditorGUI.DrawRect(LocalRect(world, 6, y + 1, 268, NarrativeGraphModel.PortHeight - 2), new Color(.13f, .15f, .18f));
                GUI.Label(LocalRect(world, 11, y + 5, 255, NarrativeGraphModel.PortHeight - 6), PortLabel(node, link.Slot), LabelStyle(11, color));
                DrawPort(OutputPoint(node, link.Slot, world), color, link.Target != null);
            }
        }

        private void DrawPort(Vector2 center, Color color, bool connected)
        {
            float size = Mathf.Clamp(10f * zoom, 7f, 13f);
            var outer = new Rect(center - Vector2.one * size * .5f, Vector2.one * size);
            EditorGUI.DrawRect(outer, color);
            if (!connected)
                EditorGUI.DrawRect(new Rect(outer.x + 2, outer.y + 2, outer.width - 4, outer.height - 4), new Color(.15f, .17f, .2f));
        }

        private DialogueNode HitCard(Vector2 pointer, Dictionary<DialogueNode, Vector2> positions)
        {
            if (selected != null && positions.TryGetValue(selected, out var current) && NodeRect(selected, current).Contains(pointer))
                return selected;
            foreach (var pair in positions.Reverse())
                if (NodeRect(pair.Key, pair.Value).Contains(pointer) || Vector2.Distance(InputPoint(pair.Value), pointer) < 12)
                    return pair.Key;
            return null;
        }

        private bool HitOutput(Vector2 pointer, Dictionary<DialogueNode, Vector2> positions, out DialogueNode node, out int slot)
        {
            float nearest = Mathf.Clamp(12 * zoom, 4, 15);
            node = null;
            slot = 0;
            foreach (var pair in positions.Reverse())
                foreach (var link in NarrativeGraphModel.Links(pair.Key))
                {
                    float distance = Vector2.Distance(OutputPoint(pair.Key, link.Slot, pair.Value), pointer);
                    if (distance > nearest) continue;
                    nearest = distance;
                    node = pair.Key;
                    slot = link.Slot;
                }
            return node != null;
        }

        private void HandleCanvasInput(Rect bounds, Dictionary<DialogueNode, Vector2> positions, int id)
        {
            Event e = Event.current;
            Vector2 pointer = e.mousePosition;
            bool inside = bounds.Contains(pointer);
            if (inside && e.type == EventType.ScrollWheel)
            {
                Vector2 world = (pointer - pan) / zoom;
                zoom = Mathf.Clamp(zoom * Mathf.Pow(1.1f, -e.delta.y), .2f, 1.5f);
                pan = pointer - world * zoom;
                e.Use();
                Repaint();
                return;
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && _captureId != 0)
            {
                ClearInteraction(); e.Use(); Repaint(); return;
            }
            if (inside && e.type == EventType.MouseDown && e.button == 1)
            {
                if (HitOutput(pointer, positions, out var source, out var slot))
                {
                    var menu = new GenericMenu();
                    var link = NarrativeGraphModel.Links(source).First(value => value.Slot == slot);
                    if (link.Target != null)
                        menu.AddItem(new GUIContent("Disconnect " + PortLabel(source, slot)), false, () => Connect(source, slot, null));
                    else menu.AddDisabledItem(new GUIContent("Not connected"));
                    menu.ShowAsContext();
                    e.Use();
                }
                return;
            }
            if (inside && e.type == EventType.MouseDown && (e.button == 0 || e.button == 2))
            {
                GUI.FocusControl(null);
                ClearInteraction();
                if (e.button == 2 || e.alt) _panning = true;
                else if (HitOutput(pointer, positions, out var source, out var slot))
                {
                    selected = source;
                    _linkSource = source;
                    _linkSlot = slot;
                    _linkPointer = pointer;
                }
                else
                {
                    var hit = HitCard(pointer, positions);
                    if (hit == null) { selected = null; _panning = true; }
                    else
                    {
                        selected = hit;
                        inspectorTab = 0;
                        _sidebarScroll = Vector2.zero;
                        _dragNode = hit;
                        _dragPosition = positions[hit];
                    }
                }
                _captureId = id;
                GUIUtility.hotControl = id;
                e.Use(); Repaint();
                return;
            }
            if (_captureId != id || GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseDrag)
            {
                if (_panning) pan += e.delta;
                else if (_dragNode != null)
                {
                    _dragPosition += e.delta / zoom;
                    _dragMoved = true;
                }
                else if (_linkSource != null) _linkPointer = pointer;
                e.Use(); Repaint();
            }
            else if (e.type == EventType.MouseUp)
            {
                if (_dragNode != null && _dragMoved)
                    layout.SetPosition(_dragNode, _dragPosition);
                else if (_linkSource != null && inside)
                {
                    DialogueNode target = HitCard(pointer, positions);
                    if (target != null) Connect(_linkSource, _linkSlot, target);
                }
                ClearInteraction();
                e.Use(); Repaint();
            }
        }

        private void Connect(DialogueNode source, int slot, DialogueNode target)
        {
            if (source == null || layout == null || layout.Root == null) return;
            // Keep the source and old branch visible when a connection is removed/replaced.
            layout.RememberVisibleNodes();
            if (NarrativeGraphModel.SetLink(source, slot, target))
            {
                layout.RememberVisibleNodes();
                Changed(source);
                _status = target != null ? $"Connected {source.name} → {target.name}" : "Disconnected port. Branch assets were not deleted.";
            }
        }

        private void ClearInteraction()
        {
            if (_captureId != 0 && GUIUtility.hotControl == _captureId) GUIUtility.hotControl = 0;
            _captureId = 0;
            _panning = false;
            _dragNode = null;
            _dragMoved = false;
            _linkSource = null;
        }
    }
}
