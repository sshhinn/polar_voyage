using UnityEngine;

namespace PolarRun
{
    public sealed class FlightHud
    {
        private static readonly Color Ink = new Color32(230, 245, 249, 255);
        private static readonly Color Muted = new Color32(151, 185, 202, 255);
        private static readonly Color Panel = new Color32(6, 18, 30, 240);
        private static readonly Color Border = new Color32(45, 80, 99, 255);
        private static readonly Color Amber = new Color32(255, 186, 90, 255);
        private static readonly Color Green = new Color32(103, 241, 161, 255);
        private static readonly Color Red = new Color32(255, 122, 129, 255);
        private static readonly Color Dim = new Color32(20, 42, 57, 255);
        private readonly Color cue;
        private GUIStyle label;
        private GUIStyle button;

        public FlightHud(Color cueColor) => cue = cueColor;

        public bool Draw(FlightModel flight, string link, bool muted, bool showGateNotice)
        {
            InitStyles();
            Matrix4x4 original = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1200f, Screen.height / 675f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            DrawHeader(flight, width);
            DrawInstruments(flight, link, muted, width, height);
            bool primary = false;
            if (flight.Phase == FlightPhase.Flying)
            {
                DrawNavigation(flight, width, height, showGateNotice);
            }
            else
            {
                primary = DrawMission(flight, height);
            }
            GUI.matrix = original;
            return primary;
        }

        private void InitStyles()
        {
            if (label != null)
                return;

            Font face = Resources.Load<Font>("Fonts/PT_Sans-Web-Regular");
            label = new GUIStyle(GUI.skin.label) { font = face, padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Clip };
            button = new GUIStyle(GUI.skin.button)
            {
                font = Resources.Load<Font>("Fonts/PT_Sans-Web-Bold"),
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(10, 10, 2, 2)
            };
            button.normal.background = button.hover.background = button.active.background = Texture2D.whiteTexture;
            button.normal.textColor = button.hover.textColor = button.active.textColor = new Color32(6, 24, 32, 255);
        }

        private void DrawHeader(FlightModel flight, float width)
        {
            Card(new Rect(27, 24, 253, 66), cue);
            Text(new Rect(41, 30, 222, 36), "ПОЛЯРНЫЙ РЕЙС", 25, Ink, true);
            Text(new Rect(43, 61, 222, 18), $"СЕКТОР {flight.Sector + 1} ИЗ {FlightRoute.Count}  /  К-17", 12, Muted, true);

            float right = width - 280;
            Color timerColor = flight.TimeLeft <= 10f ? Red : Ink;
            Card(new Rect(right, 24, 253, 66), flight.TimeLeft <= 10f ? Red : Border);
            Text(new Rect(right + 15, 30, 102, 17), "ДО ЗАКРЫТИЯ", 11, Muted, true);
            Text(new Rect(right + 15, 46, 116, 35), $"00:{Mathf.CeilToInt(flight.TimeLeft):00}", 31, timerColor, true);
            Fill(new Rect(right + 131, 36, 1, 42), Border);
            Text(new Rect(right + 148, 30, 92, 17), "СКОРОСТЬ", 11, Muted, true);
            Text(new Rect(right + 148, 48, 96, 32), $"{(flight.Phase == FlightPhase.Flying ? flight.Speed : 0f):00} м/с", 23, Ink, true);
        }

        private void DrawNavigation(FlightModel flight, float width, float height, bool showGateNotice)
        {
            float x = width * 0.5f - 123f;
            bool hasGate = flight.HasNextGate;
            Color accent = hasGate ? cue : Amber;
            Card(new Rect(x, 24, 246, 78), accent);
            string target = FlightText.Target(flight);
            Text(new Rect(x + 13, 30, 220, 22), target, 15, accent, true, TextAnchor.MiddleCenter);
            Text(new Rect(x + 13, 49, 220, 27), $"{Mathf.CeilToInt(flight.NextDistance)} м", 23, Ink, true, TextAnchor.MiddleCenter);

            for (int lane = -1; lane <= 1; lane++)
            {
                bool targetLane = hasGate && flight.Route.GateLane(flight.NextGate) == lane;
                float left = x + 47 + (lane + 1) * 52;
                Fill(new Rect(left, 84, 48, 5), targetLane ? accent : Border);
                if (flight.Lane == lane)
                    Fill(new Rect(left + 18, 91, 12, 3), Ink);
            }

            string trackNotice = FlightText.TrackNotice(flight);
            if (trackNotice.Length > 0)
            {
                Rect warning = new Rect(width * 0.5f - 166, 111, 332, 32);
                Card(warning, Amber);
                Text(warning, trackNotice, 13, Amber, true, TextAnchor.MiddleCenter);
            }
            string feedback = FlightText.Feedback(flight);
            if (feedback.Length > 0)
            {
                Color color = flight.Feedback == FlightFeedback.Impact ? Red :
                    flight.Feedback == FlightFeedback.Ice ? Amber : cue;
                Rect notice = new Rect(width * 0.5f - 151, height - 157, 302, 34);
                Card(notice, color);
                Text(notice, feedback, 14, color, true, TextAnchor.MiddleCenter);
            }
            else if (showGateNotice && flight.NextGate > 0)
            {
                bool accepted = flight.Result(flight.NextGate - 1) == GateResult.Cleared;
                Color status = accepted ? Green : Red;
                Rect notice = new Rect(width * 0.5f - 102, height - 157, 204, 34);
                Card(notice, status);
                Text(notice, accepted ? "ВОРОТА ПРОЙДЕНЫ" : "ВОРОТА ПРОПУЩЕНЫ", 14, status, true, TextAnchor.MiddleCenter);
            }
        }

        private void DrawInstruments(FlightModel flight, string link, bool muted, float width, float height)
        {
            float y = height - 108;
            Card(new Rect(27, y, 352, 81), Border);
            Text(new Rect(42, y + 9, 190, 21), "КОНТРОЛЬНЫЕ ВОРОТА", 13, Muted, true);
            Text(new Rect(253, y + 8, 109, 21), $"{flight.GatesCleared} / 8   ·   МИН. 6", 14, Ink, true, TextAnchor.MiddleRight);
            for (int i = 0; i < FlightModel.GateCount; i++)
            {
                Color color;
                switch (flight.Result(i))
                {
                    case GateResult.Cleared: color = Green; break;
                    case GateResult.Missed: color = Red; break;
                    default: color = i == flight.NextGate ? cue : Border; break;
                }
                Rect cell = new Rect(42 + 40 * i, y + 39, 36, 26);
                Fill(cell, Dim);
                Fill(new Rect(cell.x, cell.yMax - 3, cell.width, 3), color);
                Text(cell, (i + 1).ToString("00"), 12, color, true, TextAnchor.MiddleCenter);
            }

            float x = width - 280;
            Card(new Rect(x, y, 253, 81), Border);
            Text(new Rect(x + 13, y + 7, 152, 21), "FUTURIFT V2", 13, Muted, true);
            Color linkColor = link == "ВЫКЛ" ? Muted : link == "ОШИБКА UDP" ? Red : Green;
            Text(new Rect(x + 141, y + 7, 98, 21), link, 12, linkColor, true, TextAnchor.MiddleRight);
            Axis(x + 13, y + 30, "ТАНГАЖ", flight.Pitch, 9f);
            Axis(x + 13, y + 52, "КРЕН", flight.Roll, 12f);

            float center = width * 0.5f - 155;
            Color hullColor = flight.Hull <= 1 ? Red : Green;
            Color shieldColor = flight.ShieldTime > 0f ? cue : flight.Charges > 0 ? Ink : Muted;
            Card(new Rect(center, y, 310, 46), flight.ShieldTime > 0f ? cue : Border);
            Text(new Rect(center + 12, y + 6, 73, 31), "КОРПУС", 13, Ink, true);
            for (int i = 0; i < FlightModel.MaxHull; i++)
                Fill(new Rect(center + 86 + i * 19, y + 19, 15, 8), i < flight.Hull ? hullColor : Border);
            Text(new Rect(center + 156, y + 6, 140, 31), FlightText.ShieldStatus(flight), 14, shieldColor, true, TextAnchor.MiddleRight);
            if (flight.ShieldTime > 0f)
                Fill(new Rect(center + 155, y + 40, 141 * flight.ShieldTime / FlightModel.ShieldDuration, 2), cue);

            Rect controls = new Rect(width * 0.5f - 199, height - 53, 398, 26);
            Fill(controls, Panel);
            Text(controls, "A D  ПОЛОСА   /   W S  СКОРОСТЬ   /   E  ЩИТ   /   ESC  ПАУЗА   /   M  " + (muted ? "ВКЛ. ЗВУК" : "ЗВУК"),
                11, Muted, true, TextAnchor.MiddleCenter);
        }

        private void Axis(float x, float y, string name, float value, float limit)
        {
            Text(new Rect(x, y, 52, 18), name, 12, Muted, true);
            Fill(new Rect(x + 59, y + 8, 111, 3), Border);
            float center = x + 114.5f;
            float extent = value / limit * 54f;
            Fill(new Rect(center + Mathf.Min(0, extent), y + 6, Mathf.Abs(extent), 7), cue);
            Fill(new Rect(center - 0.5f, y + 4, 1, 10), Ink);
            Text(new Rect(x + 172, y, 54, 18), value.ToString("+0.0;-0.0;0.0") + "°", 12, Ink, true, TextAnchor.MiddleRight);
        }

        private bool DrawMission(FlightModel flight, float height)
        {
            const float x = 27;
            float y = height * 0.5f - 127f;
            bool ready = flight.Phase == FlightPhase.Ready;
            bool paused = flight.Phase == FlightPhase.Paused;
            Color accent = ready ? cue : paused ? Amber : flight.Delivered ? Green : Red;
            string title = FlightText.Title(flight);
            Card(new Rect(x, y, 445, 267), accent);
            Text(new Rect(x + 25, y + 20, 385, 22), ready ? $"СЕКТОР {flight.Sector + 1}  /  ПЕРЕВОЗКА ОБРАЗЦА" : $"СЕКТОР {flight.Sector + 1}  /  ОТЧЁТ О РЕЙСЕ", 13, accent, true);
            Text(new Rect(x + 25, y + 48, 398, 54), title, 41, Ink, true);
            if (ready)
            {
                Text(new Rect(x + 25, y + 107, 395, 24), "6 из 8 ворот, затем янтарная линия. Лимит — 45 секунд.", 15, Ink);
                Text(new Rect(x + 25, y + 133, 395, 24), flight.Route.Briefing, 15, Muted);
            }
            else if (paused)
            {
                Text(new Rect(x + 25, y + 107, 395, 24), "Таймер остановлен. Кресло в нейтрали.", 17, Ink);
            }
            else
            {
                string result = flight.Delivered
                    ? flight.LastSector ? "Образец принят. Все три сектора пройдены." : "Образец просканирован. Открыт следующий сектор."
                    : FlightText.Failure(flight);
                Text(new Rect(x + 25, y + 106, 395, 24), result, 17, Ink);
                Text(new Rect(x + 25, y + 133, 395, 24), $"Ворота {flight.GatesCleared} из 8   ·   Время {FlightModel.TimeLimit - flight.TimeLeft:0.0} с   ·   Корпус {flight.Hull}/{FlightModel.MaxHull}", 15, Muted);
                Text(new Rect(x + 25, y + 153, 395, 20), $"Ячейки {flight.CellsCollected}   ·   Щит отбил {flight.BlockedHits}   ·   Наледь {flight.IceHits}", 13, Muted);
            }

            Rect action = new Rect(x + 25, y + 179, 205, 43);
            Color saved = GUI.backgroundColor;
            GUI.backgroundColor = action.Contains(Event.current.mousePosition) ? Ink : accent;
            bool clicked = GUI.Button(action, FlightText.Action(flight), button);
            GUI.backgroundColor = saved;
            Text(new Rect(x + 247, y + 186, 169, 31), "ПРОБЕЛ  /  КНОПКА A", 12, Muted, true);
            Text(new Rect(x + 25, y + 232, 396, 21), "E  ЩИТ     F9  СВЯЗЬ С КРЕСЛОМ     C  ЦЕНТР VR", 11, Muted, true);
            return clicked;
        }

        private void Text(Rect rect, string value, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align;
            label.normal.textColor = color;
            GUI.Label(rect, value, label);
        }

        private static void Card(Rect rect, Color accent)
        {
            Fill(rect, Panel);
            Fill(new Rect(rect.x, rect.y, rect.width, 2), accent);
        }

        private static void Fill(Rect area, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
