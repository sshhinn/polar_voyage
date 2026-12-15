namespace PolarRun
{
    public static class FlightText
    {
        public static string Lane(int lane) => lane < 0 ? "СЛЕВА" : lane > 0 ? "СПРАВА" : "ПО ЦЕНТРУ";
        public static string Failure(FlightModel flight) => flight.Hull == 0 ? "Корпус повреждён. Рейс остановлен." :
            flight.ReachedDock ? "Недостаточно пройденных ворот" : "Шлюз закрылся";
        public static string Title(FlightModel flight) => flight.Phase switch
        {
            FlightPhase.Ready => flight.Route.Name,
            FlightPhase.Paused => "Рейс на паузе",
            FlightPhase.Complete when !flight.Delivered => "Рейс прерван",
            FlightPhase.Complete when flight.LastSector => "Образец доставлен",
            _ => "Сектор пройден"
        };

        public static string Action(FlightModel flight) => flight.Phase switch
        {
            FlightPhase.Ready => "Начать рейс",
            FlightPhase.Paused => "Продолжить",
            FlightPhase.Complete when !flight.Delivered => "Повторить сектор",
            FlightPhase.Complete when flight.LastSector => "Новый рейс",
            _ => "Следующий сектор"
        };

        public static string Target(FlightModel flight) => flight.HasNextGate
            ? $"ВОРОТА {flight.NextGate + 1:00}  /  {Lane(flight.Route.GateLane(flight.NextGate))}"
            : "ЯНТАРНАЯ ЛИНИЯ ВЫГРУЗКИ";

        public static string ShieldStatus(FlightModel flight) => flight.ShieldTime > 0f
            ? $"ЩИТ {flight.ShieldTime:0.0} с" : $"ЩИТ {flight.Charges}/{FlightModel.MaxCharges}";

        public static string Feedback(FlightModel flight) => flight.Feedback switch
        {
            FlightFeedback.Impact => "УДАР · ПРОЧНОСТЬ СНИЖЕНА",
            FlightFeedback.ShieldActivated => "ЩИТ ВКЛЮЧЁН",
            FlightFeedback.ShieldBlocked => "ЩИТ ПОГЛОТИЛ УДАР",
            FlightFeedback.CellCollected => "ЭНЕРГОЯЧЕЙКА СОБРАНА",
            FlightFeedback.Ice => "НАЛЕДЬ · СКОРОСТЬ СНИЖЕНА",
            _ => string.Empty
        };

        public static string TrackNotice(FlightModel flight)
        {
            if (flight.NextEncounter < flight.Route.EncounterCount)
            {
                TrackEncounter encounter = flight.Route.Encounter(flight.NextEncounter);
                float distance = encounter.Position - flight.Position;
                if (distance <= 36f)
                {
                    string lane = Lane(encounter.Lane);
                    string hazard = encounter.Kind switch
                    {
                        EncounterKind.IceBlock => $"ЗАВАЛ {lane}",
                        EncounterKind.CargoSled => "ТЕЛЕЖКА ПЕРЕСЕКАЕТ ПУТЬ",
                        EncounterKind.EnergyCell => $"ЗАРЯД {lane}",
                        _ => encounter.Active(flight.Elapsed) ? $"ВЫБРОС ПАРА {lane}" : $"КЛАПАН {lane} · {encounter.SecondsToSteam(flight.Elapsed):0.0} с"
                    };
                    return $"{hazard}  /  {System.Math.Ceiling(distance):0} м";
                }
            }
            return IceNotice(flight);
        }

        private static string IceNotice(FlightModel flight)
        {
            if (flight.OnIce)
                return "НАЛЕДЬ  /  СКОРОСТЬ СНИЖЕНА";
            if (flight.NextIce >= flight.Route.IceCount)
                return string.Empty;
            FlightRoute.IcePatch patch = flight.Route.GetIce(flight.NextIce);
            float distance = patch.Position - flight.Position;
            return distance <= 35f ? $"НАЛЕДЬ {Lane(patch.Lane)}  /  {System.Math.Ceiling(distance):0} м" : string.Empty;
        }

        public static string DisplayMessage(FlightModel flight, bool showGateNotice)
        {
            if (flight.Phase != FlightPhase.Flying)
            {
                string extra = flight.Phase == FlightPhase.Ready ? " / 6 ИЗ 8 ВОРОТ ЗА 45 С" : string.Empty;
                string hint = flight.Phase == FlightPhase.Ready ? "\nЩИТ — E ИЛИ ЛЕВЫЙ КУРОК" : string.Empty;
                return $"{Title(flight)}{extra}\n{Action(flight)} — A или ПРОБЕЛ{hint}";
            }
            string action = $"{Target(flight)}  /  {System.Math.Ceiling(flight.NextDistance):0} м";
            string notice = Feedback(flight);
            if (notice.Length == 0)
                notice = TrackNotice(flight);
            if (notice.Length > 0)
                return action + "\n" + notice;
            if (showGateNotice && flight.NextGate > 0)
                return action + (flight.Result(flight.NextGate - 1) == GateResult.Cleared ? "\nВОРОТА ПРОЙДЕНЫ" : "\nВОРОТА ПРОПУЩЕНЫ");
            return action;
        }
    }
}
