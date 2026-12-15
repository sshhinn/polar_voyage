using System.Collections.Generic;
using UnityEngine;

namespace PolarRun
{
    public sealed class FlightHud : IFlightHudCanvas
    {
        private readonly CockpitHud layout;
        private readonly Dictionary<Vector3Int, Texture2D> masks = new Dictionary<Vector3Int, Texture2D>();
        private readonly Font regular = Resources.Load<Font>("Fonts/PT_Sans-Web-Regular");
        private readonly Font bold = Resources.Load<Font>("Fonts/PT_Sans-Web-Bold");
        private readonly Font digits = Resources.Load<Font>("Fonts/IBMPlexMono-SemiBold");
        private GUIStyle label;

        public FlightHud(Color cue)
        {
            Color32 color = cue;
            layout = new CockpitHud(this, new HudColor(color.r, color.g, color.b, color.a));
        }

        public bool Draw(FlightModel flight, string link, bool muted, bool showGateNotice)
        {
            float scale = Mathf.Min(Screen.width / (float)CockpitHud.ReferenceWidth,
                Screen.height / (float)CockpitHud.ReferenceHeight);
            if (scale <= 0f)
                return false;

            Matrix4x4 original = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                float height = Screen.height / scale;
                HudRect area = CockpitHud.ActionArea(height);
                Vector2 mouse = Event.current.mousePosition;
                bool hovered = area.Contains(mouse.x, mouse.y, CockpitHud.ActionCut);
                bool clickable = flight.Phase != FlightPhase.Flying;
                if (Event.current.type == EventType.Repaint)
                {
                    if (label == null)
                        label = new GUIStyle(GUI.skin.label) { padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Clip };
                    layout.Draw(flight, link, muted, showGateNotice, Screen.width / scale, height, clickable && hovered);
                }
                return clickable && GUI.Button(new Rect(area.X, area.Y, area.Width, area.Height), GUIContent.none, GUIStyle.none) && hovered;
            }
            finally
            {
                GUI.matrix = original;
            }
        }

        public void Fill(HudRect area, HudColor color, float cut)
        {
            if (area.Width <= 0f || area.Height <= 0f)
                return;

            Texture2D texture = cut <= 0f ? Texture2D.whiteTexture : ChamferMask(area, cut);
            Color previous = GUI.color;
            GUI.color = new Color32(color.R, color.G, color.B, color.A);
            GUI.DrawTexture(new Rect(area.X, area.Y, area.Width, area.Height), texture, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        public void Line(float x1, float y1, float x2, float y2, float weight, HudColor color)
        {
            var start = new Vector2(x1, y1);
            var delta = new Vector2(x2 - x1, y2 - y1);
            Matrix4x4 original = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
            Fill(new HudRect(start.x, start.y - weight * 0.5f, delta.magnitude, weight), color, 0f);
            GUI.matrix = original;
        }

        public void Text(HudRect area, string value, int size, HudColor color, HudFont font, HudAlign align)
        {
            label.font = font == HudFont.Digits ? digits : font == HudFont.Bold ? bold : regular;
            label.fontSize = size;
            label.alignment = align == HudAlign.Center ? TextAnchor.MiddleCenter :
                align == HudAlign.Right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            label.normal.textColor = new Color32(color.R, color.G, color.B, color.A);
            GUI.Label(new Rect(area.X, area.Y, area.Width, area.Height), value, label);
        }

        private Texture2D ChamferMask(HudRect area, float cut)
        {
            int width = Mathf.Max(1, Mathf.CeilToInt(area.Width));
            int height = Mathf.Max(1, Mathf.CeilToInt(area.Height));
            var key = new Vector3Int(width, height, Mathf.RoundToInt(cut));
            if (masks.TryGetValue(key, out Texture2D existing))
                return existing;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Cockpit HUD mask",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int diagonal = x + height - y;
                    float edge = Mathf.Min(diagonal, width + height - diagonal) - cut;
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f + edge * 0.707107f) * 255f);
                    pixels[y * width + x] = new Color32(255, 255, 255, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            masks.Add(key, texture);
            return texture;
        }

        public void Release()
        {
            foreach (Texture2D texture in masks.Values)
                Object.Destroy(texture);
            masks.Clear();
        }
    }
}
