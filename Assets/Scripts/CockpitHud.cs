using System;

namespace PolarRun
{
    public readonly struct HudColor
    {
        public readonly byte R, G, B, A;

        public HudColor(byte r, byte g, byte b, byte a = 255)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public HudColor Opacity(byte alpha) => new HudColor(R, G, B, alpha);
    }

    public readonly struct HudRect
    {
        public readonly float X, Y, Width, Height;
        public float Right => X + Width;
        public float Bottom => Y + Height;

        public HudRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Contains(float x, float y, float cut)
        {
            float localX = x - X;
            float localY = y - Y;
            return localX >= 0f && localX <= Width && localY >= 0f && localY <= Height &&
                localX + localY >= cut && Width + Height - localX - localY >= cut;
        }
    }

    public enum HudAlign { Left, Center, Right }
    public enum HudFont { Regular, Bold, Digits }

    public interface IFlightHudCanvas
    {
        void Fill(HudRect area, HudColor color, float cut = 0f);
        void Line(float x1, float y1, float x2, float y2, float weight, HudColor color);
        void Text(HudRect area, string value, int size, HudColor color, HudFont font, HudAlign align);
    }

    public sealed class CockpitHud
    {
        public const int ReferenceWidth = 1280;
        public const int ReferenceHeight = 720;
        public const float ActionCut = 19f;

        private static readonly HudColor Ink = new HudColor(235, 248, 255);
        private static readonly HudColor Muted = new HudColor(157, 189, 209);
        private static readonly HudColor Panel = new HudColor(5, 15, 28, 233);
        private static readonly HudColor Dim = new HudColor(17, 40, 58, 235);
        private static readonly HudColor Border = new HudColor(72, 111, 137);
        private static readonly HudColor Amber = new HudColor(255, 190, 96);
        private static readonly HudColor Green = new HudColor(112, 244, 182);
        private static readonly HudColor Red = new HudColor(255, 119, 131);
        private static readonly HudColor Shadow = new HudColor(2, 8, 17, 228);

        private readonly IFlightHudCanvas canvas;
        private readonly HudColor cue;

        public CockpitHud(IFlightHudCanvas canvas, HudColor cue)
        {
            this.canvas = canvas;
            this.cue = cue;
        }

        public static HudRect ActionArea(float height) => new HudRect(64, height * 0.5f + 134, 272, 53);

        public void Draw(FlightModel flight, string link, bool muted, bool showGateNotice,
            float width, float height, bool actionHovered)
        {
            DrawHeader(flight, link, width);
            DrawControls(muted, width, height);
            if (flight.Phase == FlightPhase.Flying)
            {
                DrawNavigation(flight, showGateNotice, width, height);
                DrawSpeed(flight, height);
                DrawCheckpointBar(flight, width, height);
                DrawMotion(flight, link, width, height);
            }
            else
            {
                DrawMission(flight, height, actionHovered);
                DrawSectorMap(flight, width, height);
            }
        }

        private void DrawHeader(FlightModel flight, string link, float width)
        {
            Plate(new HudRect(42, 30, 55, 37), 9, cue, Panel);
            Write(42, 31, 55, 34, "К-17", 15, cue, HudFont.Digits, HudAlign.Center);
            string title = flight.Phase == FlightPhase.Ready && flight.Sector == 0 ? "БОРТОВОЙ ТЕРМИНАЛ" : "ПОЛЯРНЫЙ РЕЙС";
            Write(112, 28, 240, 26, title, 21, Ink, HudFont.Bold);
            Write(113, 55, 230, 15, $"СЕКТОР {flight.Sector + 1:00} / {FlightRoute.Count:00}", 11, Muted, HudFont.Digits);
            canvas.Line(42, 79, 156, 79, 1, cue.Opacity(155));
            canvas.Line(156, 79, 167, 90, 1, cue.Opacity(155));
            canvas.Line(167, 90, 213, 90, 1, Border.Opacity(155));

            float right = width - 255;
            HudColor linkColor = link == "ВЫКЛ" ? Muted : link == "ОШИБКА UDP" ? Red : Green;
            if (flight.Phase != FlightPhase.Flying)
            {
                Plate(new HudRect(right, 32, 213, 37), 9, Border, Panel);
                canvas.Fill(new HudRect(right + 15, 46, 8, 8), linkColor, 3);
                Write(right + 32, 33, 100, 34, "FUTURIFT V2", 12, Muted, HudFont.Bold);
                Write(right + 114, 33, 85, 34, link, 12, linkColor, HudFont.Bold, HudAlign.Right);
                return;
            }

            HudColor timer = flight.TimeLeft <= 10f ? Red : flight.TimeLeft <= 18f ? Amber : cue;
            Plate(new HudRect(right, 28, 213, 80), 12, timer, Panel);
            Write(right + 15, 34, 96, 17, "ШЛЮЗ", 11, Muted, HudFont.Bold);
            Write(right + 15, 52, 94, 37, $"00:{Math.Ceiling(flight.TimeLeft):00}", 28, Ink, HudFont.Digits);
            canvas.Line(right + 117, 41, right + 117, 83, 1, Border);
            Write(right + 130, 37, 68, 18, "ЛИМИТ", 10, Muted, HudFont.Bold);
            Write(right + 130, 55, 68, 27, $"{FlightModel.TimeLimit:0} с", 17, timer, HudFont.Digits);
            Segments(right + 14, 93, 185, 5, 15, flight.TimeLeft / FlightModel.TimeLimit, timer);
        }

        private void DrawNavigation(FlightModel flight, bool showGateNotice, float width, float height)
        {
            float center = width * 0.5f;
            float x = center - 173f;
            bool hasGate = flight.HasNextGate;
            int lane = hasGate ? flight.Route.GateLane(flight.NextGate) : 0;
            HudColor accent = hasGate ? cue : Amber;
            Plate(new HudRect(x, 24, 346, 91), 15, accent, Panel);
            Write(x + 21, 33, 200, 21, hasGate ? $"ВОРОТА {flight.NextGate + 1:00}" : "ЛИНИЯ ВЫГРУЗКИ", 15, Ink, HudFont.Bold);
            Write(x + 21, 56, 170, 15, hasGate ? FlightText.Lane(lane) : "ДО ШЛЮЗА", 11, accent, HudFont.Bold);
            Write(x + 210, 34, 91, 40, $"{Math.Ceiling(flight.NextDistance):0}", 34, Ink, HudFont.Digits, HudAlign.Right);
            Write(x + 307, 53, 14, 16, "м", 13, Muted);
            float origin = center - 95;
            for (int i = -1; i <= 1; i++)
            {
                float left = origin + (i + 1) * 64;
                canvas.Fill(new HudRect(left, 84, 61, 11), Dim, 5);
                if (hasGate && i == lane)
                    canvas.Fill(new HudRect(left + 3, 86, 55, 5), cue.Opacity(150), 2);
            }
            float ship = center + flight.Side * (64f / FlightModel.LaneWidth);
            canvas.Line(ship - 5, 104, ship, 98, 1.7f, Ink);
            canvas.Line(ship, 98, ship + 5, 104, 1.7f, Ink);

            string warning = FlightText.TrackNotice(flight);
            if (warning.Length > 0)
            {
                var area = new HudRect(center - 186, 128, 372, 33);
                Plate(area, 10, Amber, Panel);
                canvas.Line(area.X + 15, area.Y + 9, area.X + 15, area.Y + 18, 2, Amber);
                canvas.Fill(new HudRect(area.X + 14, area.Y + 22, 2, 2), Amber);
                Write(area.X + 26, area.Y + 2, 335, 29, warning, 13, Amber, HudFont.Bold, HudAlign.Center);
            }

            string notice = FlightText.Feedback(flight);
            HudColor noticeColor = flight.Feedback == FlightFeedback.Impact ? Red :
                flight.Feedback == FlightFeedback.Ice ? Amber : cue;
            if (notice.Length == 0 && showGateNotice && flight.NextGate > 0)
            {
                bool accepted = flight.Result(flight.NextGate - 1) == GateResult.Cleared;
                notice = accepted ? "ВОРОТА ПРОЙДЕНЫ" : "ВОРОТА ПРОПУЩЕНЫ";
                noticeColor = accepted ? Green : Red;
            }
            if (notice.Length > 0)
            {
                var area = new HudRect(center - 163, height - 197, 326, 35);
                Plate(area, 11, noticeColor, Panel);
                Write(area.X + 12, area.Y + 2, 302, 31, notice, 14, noticeColor, HudFont.Bold, HudAlign.Center);
            }
        }

        private void DrawSpeed(FlightModel flight, float height)
        {
            float y = height - 170;
            Plate(new HudRect(42, y + 9, 190, 124), 19, Border, Panel);
            float x = 137;
            float center = y + 78;
            Arc(x, center, 59, 152, 238, 2, Border.Opacity(145), 36);
            float ratio = Clamp01(flight.Speed / FlightModel.MaxSpeed);
            Arc(x, center, 59, 152, 238 * ratio, 3.2f, cue, 36);
            for (int i = 0; i <= 12; i++)
            {
                double angle = (152 + 238f * i / 12) * Math.PI / 180;
                float dx = (float)Math.Cos(angle);
                float dy = (float)Math.Sin(angle);
                canvas.Line(x + dx * 65, center + dy * 65, x + dx * 69, center + dy * 69, 1, i / 12f <= ratio ? cue : Border);
            }
            Write(74, y + 32, 126, 16, "СКОРОСТЬ", 10, Muted, HudFont.Bold, HudAlign.Center);
            Write(70, y + 47, 134, 48, $"{flight.Speed:00}", 45, Ink, HudFont.Digits, HudAlign.Center);
            Write(85, y + 98, 104, 16, "м/с", 12, cue, HudFont.Bold, HudAlign.Center);
        }

        private void DrawCheckpointBar(FlightModel flight, float width, float height)
        {
            float x = width * 0.5f - 216f;
            float y = height - 154;
            Plate(new HudRect(x, y, 432, 117), 15, Border, Panel);
            Write(x + 18, y + 5, 162, 21, "КОНТРОЛЬНЫЕ ВОРОТА", 11, Muted, HudFont.Bold);
            Write(x + 213, y + 5, 201, 21, $"{flight.GatesCleared}/{FlightModel.GateCount}   ·   МИН. {FlightModel.RequiredGates}", 12, Ink, HudFont.Digits, HudAlign.Right);
            for (int i = 0; i < FlightModel.GateCount; i++)
            {
                HudColor color = flight.Result(i) switch
                {
                    GateResult.Cleared => Green,
                    GateResult.Missed => Red,
                    _ => i == flight.NextGate ? cue : Border
                };
                var gate = new HudRect(x + 18 + i * 50, y + 30, 46, 29);
                Plate(gate, 7, color, Dim);
                canvas.Fill(new HudRect(gate.X + 6, gate.Bottom - 4, 33, 2), color, 1);
                Write(gate.X, gate.Y, gate.Width, gate.Height - 3, $"{i + 1:00}", 11, color, HudFont.Digits, HudAlign.Center);
            }
            canvas.Line(x + 18, y + 68, x + 414, y + 68, 1, Border.Opacity(110));
            Write(x + 18, y + 80, 65, 24, "КОРПУС", 11, Muted, HudFont.Bold);
            for (int i = 0; i < FlightModel.MaxHull; i++)
            {
                HudColor color = i < flight.Hull ? (flight.Hull == 1 ? Red : Green) : Border.Opacity(100);
                canvas.Fill(new HudRect(x + 88 + 19 * i, y + 86, 15, 11), color, 4);
            }
            canvas.Line(x + 159, y + 76, x + 159, y + 105, 1, Border.Opacity(110));
            bool shielding = flight.ShieldTime > 0f;
            HudColor shieldColor = shielding ? cue : flight.Charges > 0 ? Ink : Muted;
            Write(x + 178, y + 80, 110, 24, FlightText.ShieldStatus(flight), 13, shieldColor, HudFont.Bold);
            float shieldRatio = shielding ? flight.ShieldTime / FlightModel.ShieldDuration : (float)flight.Charges / FlightModel.MaxCharges;
            Segments(x + 298, y + 87, 115, 8, 8, shieldRatio, shielding ? cue : cue.Opacity(160));
        }

        private void DrawMotion(FlightModel flight, string link, float width, float height)
        {
            float x = width - 258;
            float y = height - 157;
            Plate(new HudRect(x, y, 216, 120), 15, Border, Panel);
            Write(x + 15, y + 7, 101, 23, "FUTURIFT V2", 13, Ink, HudFont.Bold);
            HudColor linkColor = link == "ВЫКЛ" ? Muted : link == "ОШИБКА UDP" ? Red : Green;
            canvas.Fill(new HudRect(x + 114, y + 16, 6, 6), linkColor, 2);
            Write(x + 122, y + 7, 79, 23, link, 11, linkColor, HudFont.Bold, HudAlign.Right);
            canvas.Line(x + 15, y + 36, x + 199, y + 36, 1, Border.Opacity(135));
            Axis(x + 15, y + 50, "ТАНГАЖ", flight.Pitch, 9f);
            Axis(x + 15, y + 83, "КРЕН", flight.Roll, 12f);
        }

        private void Axis(float x, float y, string name, float value, float limit)
        {
            Write(x, y - 5, 54, 18, name, 10, Muted, HudFont.Bold);
            canvas.Line(x + 59, y + 5, x + 128, y + 5, 2, Border);
            float middle = x + 93;
            canvas.Line(middle, y, middle, y + 10, 1, Ink);
            float endpoint = middle + value * 32 / limit;
            canvas.Line(middle, y + 5, endpoint, y + 5, 3, cue);
            Write(x + 132, y - 5, 53, 18, value.ToString("+0.0;-0.0;0.0") + "°", 12, Ink, HudFont.Digits, HudAlign.Right);
        }

        private void DrawMission(FlightModel flight, float height, bool hovered)
        {
            float y = height * 0.5f - 213;
            bool ready = flight.Phase == FlightPhase.Ready;
            bool paused = flight.Phase == FlightPhase.Paused;
            HudColor accent = ready ? cue : paused ? Amber : flight.Delivered ? Green : Red;
            var area = new HudRect(42, y, 526, 430);
            Plate(area, 27, accent, Panel);
            canvas.Line(area.X + 9, y + 34, area.X + 9, y + 135, 2, accent.Opacity(180));
            canvas.Line(area.Right - 111, y + 1, area.Right - 27, y + 1, 2, accent);
            canvas.Line(area.Right - 27, y + 1, area.Right - 2, y + 26, 2, accent);
            string heading = ready ? "ПЕРЕВОЗКА ОБРАЗЦА" : paused ? "УПРАВЛЕНИЕ РЕЙСОМ" : "ОТЧЁТ О РЕЙСЕ";
            Write(64, y + 21, 448, 22, $"{heading}  /  СЕКТОР {flight.Sector + 1:00}", 12, accent, HudFont.Bold);
            string title = ready && flight.Sector == 0 ? "Полярный рейс" : FlightText.Title(flight);
            Write(63, y + 51, 478, 68, title, 53, Ink, HudFont.Bold);
            string description = ready ? flight.Route.Name : paused ? flight.Route.Name :
                flight.Delivered ? (flight.LastSector ? "Образец принят. Все три сектора пройдены." : "Образец просканирован. Открыт следующий сектор.") : FlightText.Failure(flight);
            Write(65, y + 121, 474, 25, description, 18, Muted);
            canvas.Line(65, y + 159, 542, y + 159, 1, Border.Opacity(160));
            if (ready)
            {
                Metric(65, y + 176, 144, $"{FlightModel.RequiredGates:00}/{FlightModel.GateCount:00}", "МИНИМУМ ВОРОТ", cue);
                Metric(227, y + 176, 140, $"{FlightModel.TimeLimit:0} с", "ДО ЗАКРЫТИЯ", Amber);
                Write(65, y + 264, 470, 21, "После ворот пересеките янтарную линию.", 16, Ink);
                Write(65, y + 288, 479, 21, flight.Route.Briefing, 15, Muted);
            }
            else
            {
                Metric(65, y + 176, 144, $"{flight.GatesCleared:00}/{FlightModel.GateCount:00}", "ВОРОТА", cue);
                Metric(227, y + 176, 140, paused ? $"{Math.Ceiling(flight.TimeLeft):0} с" : $"{flight.Elapsed:0.0} с",
                    paused ? "ОСТАЛОСЬ" : "ВРЕМЯ РЕЙСА", Amber);
                Metric(385, y + 176, 144, $"{flight.Hull}/{FlightModel.MaxHull}", "КОРПУС", flight.Hull <= 1 ? Red : Green);
                if (paused)
                    Write(65, y + 266, 473, 24, "Таймер остановлен.", 16, Ink);
                else
                    Write(65, y + 266, 473, 24, $"Ячейки {flight.CellsCollected}    ·    Щит отбил {flight.BlockedHits}    ·    Наледь {flight.IceHits}", 15, Muted);
            }

            HudRect action = ActionArea(height);
            Plate(action, ActionCut, accent, hovered ? accent : new HudColor(13, 36, 51));
            canvas.Fill(new HudRect(action.X + 4, action.Y + 18, 2, 24), accent);
            HudColor actionInk = hovered ? Shadow : Ink;
            Write(action.X + 19, action.Y + 1, 215, 50, FlightText.Action(flight), 19, actionInk, HudFont.Bold);
            float arrow = action.Right - 29;
            float middle = action.Y + action.Height / 2f;
            canvas.Line(arrow - 8, middle, arrow + 7, middle, 1.7f, hovered ? Shadow : accent);
            canvas.Line(arrow + 1, middle - 6, arrow + 7, middle, 1.7f, hovered ? Shadow : accent);
            canvas.Line(arrow + 7, middle, arrow + 1, middle + 6, 1.7f, hovered ? Shadow : accent);
            Write(action.Right + 16, action.Y + 2, 168, 48, "ПРОБЕЛ / КНОПКА A", 12, Muted, HudFont.Bold);
        }

        private void Metric(float x, float y, float width, string number, string label, HudColor accent)
        {
            Plate(new HudRect(x, y, width, 69), 11, accent.Opacity(170), Dim);
            Write(x + 12, y + 5, width - 20, 33, number, 26, Ink, HudFont.Digits);
            Write(x + 13, y + 42, width - 21, 19, label, 10, accent, HudFont.Bold);
        }

        private void DrawSectorMap(FlightModel flight, float width, float height)
        {
            float x = width - 361;
            float y = height - 163;
            Plate(new HudRect(x, y, 319, 122), 12, Border, Panel);
            Write(x + 16, y + 6, 250, 22, "МАРШРУТ ДО ВЫГРУЗКИ", 11, Muted, HudFont.Bold);
            for (int i = 0; i < FlightRoute.Count; i++)
            {
                float row = y + 35 + 25 * i;
                bool current = i == flight.Sector;
                HudColor color = current ? cue : i < flight.Sector ? Green : Border;
                if (i < FlightRoute.Count - 1)
                    canvas.Line(x + 28, row + 12, x + 28, row + 30, 1, Border);
                canvas.Fill(new HudRect(x + 23, row + 4, 10, 10), color, 4);
                Write(x + 42, row, 31, 18, $"{i + 1:00}", 11, color, HudFont.Digits);
                Write(x + 75, row, 220, 18, FlightRoute.At(i).Name, 13, current ? Ink : Muted, current ? HudFont.Bold : HudFont.Regular);
            }
        }

        private void DrawControls(bool muted, float width, float height)
        {
            float x = width * 0.5f - 302;
            float y = height - 27;
            canvas.Line(x, y + 11, x + 14, y + 11, 1, Border);
            canvas.Line(x + 590, y + 11, x + 604, y + 11, 1, Border);
            Write(x + 20, y, 564, 22, "A/D  ПОЛОСА     W/S  СКОРОСТЬ     E  ЩИТ     ESC  ПАУЗА     F9  КРЕСЛО     C  ЦЕНТР VR     M  " + (muted ? "ВКЛ. ЗВУК" : "ЗВУК"),
                11, Muted, HudFont.Bold, HudAlign.Center);
        }

        private void Segments(float x, float y, float width, float depth, int count, float fraction, HudColor color)
        {
            float step = width / count;
            for (int i = 0; i < count; i++)
            {
                float amount = Clamp01(fraction * count - i);
                canvas.Fill(new HudRect(x + i * step, y, step - 2, depth), Border.Opacity(135), 1);
                float filled = (step - 2) * amount;
                if (filled >= 0.5f)
                    canvas.Fill(new HudRect(x + i * step, y, filled, depth), color, filled >= 2f ? 1f : 0f);
            }
        }

        private void Arc(float x, float y, float radius, float from, float angle, float weight, HudColor color, int steps)
        {
            if (angle <= 0f)
                return;
            float previousX = x + radius * (float)Math.Cos(from * Math.PI / 180);
            float previousY = y + radius * (float)Math.Sin(from * Math.PI / 180);
            for (int i = 1; i <= steps; i++)
            {
                double radians = (from + angle * i / steps) * Math.PI / 180;
                float nextX = x + radius * (float)Math.Cos(radians);
                float nextY = y + radius * (float)Math.Sin(radians);
                canvas.Line(previousX, previousY, nextX, nextY, weight, color);
                previousX = nextX;
                previousY = nextY;
            }
        }

        private void Plate(HudRect area, float cut, HudColor accent, HudColor fill)
        {
            canvas.Fill(area, fill, cut);
            canvas.Line(area.X + cut, area.Y, area.Right, area.Y, 1, accent.Opacity(185));
            canvas.Line(area.Right, area.Y, area.Right, area.Bottom - cut, 1, Border.Opacity(180));
            canvas.Line(area.Right, area.Bottom - cut, area.Right - cut, area.Bottom, 1, accent.Opacity(185));
            canvas.Line(area.Right - cut, area.Bottom, area.X, area.Bottom, 1, Border.Opacity(180));
            canvas.Line(area.X, area.Bottom, area.X, area.Y + cut, 1, Border.Opacity(180));
            canvas.Line(area.X, area.Y + cut, area.X + cut, area.Y, 1.4f, accent);
        }

        private void Write(float x, float y, float w, float h, string value, int size, HudColor color,
            HudFont font = HudFont.Regular, HudAlign align = HudAlign.Left) =>
            canvas.Text(new HudRect(x, y, w, h), value, size, color, font, align);

        private static float Clamp01(float value) => Math.Max(0f, Math.Min(value, 1f));
    }
}
