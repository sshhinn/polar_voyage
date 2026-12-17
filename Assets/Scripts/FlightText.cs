namespace PolarRun
{
    public readonly struct VisorReadout
    {
        public readonly string Heading, Message;
        public readonly bool Caution;

        public VisorReadout(string heading, string message, bool caution)
        {
            Heading = heading;
            Message = message;
            Caution = caution;
        }
    }

    public static class FlightText
    {
        public static string Lane(int lane) => lane < 0 ? "СЛЕВА" : lane > 0 ? "СПРАВА" : "ПО ЦЕНТРУ";
        public static string Failure(FlightModel flight) => flight.Hull == 0 ? "Корпус повреждён. Рейс остановлен." :
            flight.ReachedDock ? "Недостаточно пройденных ворот" : "Шлюз закрылся";
        public static string Title(FlightModel flight) => flight.Phase switch
        {
            FlightPhase.Ready when flight.Launching => "ШЛЮЗ ОТКРЫВАЕТСЯ",
            FlightPhase.Ready when flight.Locked => "ДОСТУП ЗАКРЫТ",
            FlightPhase.Ready => $"МАРШРУТ  {flight.Sector + 1:00}   /   {flight.Route.FinishDistance:0} М",
            FlightPhase.Paused => "Рейс на паузе",
            FlightPhase.Complete when !flight.Delivered => "Рейс прерван",
            FlightPhase.Complete when flight.LastSector => "Образец доставлен",
            _ => "Сектор пройден"
        };

        public static string Action(FlightModel flight) => flight.Phase switch
        {
            FlightPhase.Ready when flight.Locked => $"Сначала пройдите сектор {flight.Sector:00}",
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
            FlightFeedback.Boost => "ФОРСАЖ · ТЯГА ПОВЫШЕНА",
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
                        EncounterKind.BoostStrip => $"ФОРСАЖ {lane}",
                        EncounterKind.Bulkhead => encounter.Active(flight.Elapsed) ? $"ЗАСЛОНКА ЗАКРЫТА {lane}" :
                            encounter.Warning(flight.Elapsed) ? $"ЗАСЛОНКА ЗАКРЫВАЕТСЯ {lane}" : $"ЗАСЛОНКА ОТКРЫТА {lane}",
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

        public static VisorReadout Visor(FlightModel flight, bool showGateNotice)
        {
            bool flying = flight.Phase == FlightPhase.Flying;
            string heading = flying ? $"{Target(flight)}   /   {System.Math.Ceiling(flight.NextDistance):0} м" : Title(flight);
            string notice;
            bool caution;
            if (flying)
            {
                notice = Feedback(flight);
                caution = flight.Feedback == FlightFeedback.Impact || flight.Feedback == FlightFeedback.Ice;
                if (notice.Length == 0)
                {
                    notice = TrackNotice(flight);
                    caution = notice.Length > 0;
                }
                if (notice.Length == 0 && showGateNotice && flight.NextGate > 0)
                {
                    caution = flight.Result(flight.NextGate - 1) != GateResult.Cleared;
                    notice = caution ? "ВОРОТА ПРОПУЩЕНЫ" : "ВОРОТА ПРОЙДЕНЫ";
                }
            }
            else
            {
                notice = flight.Phase == FlightPhase.Ready ? (flight.Locked ? Action(flight) : flight.Route.Briefing) :
                    flight.Phase == FlightPhase.Complete && !flight.Delivered ? Failure(flight) : Action(flight);
                caution = flight.Locked || flight.Phase == FlightPhase.Paused || flight.Phase == FlightPhase.Complete && !flight.Delivered;
            }
            return new VisorReadout(heading, notice, caution);
        }
    }
}
