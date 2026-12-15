namespace PolarRun
{
    public static class FlightText
    {
        public static string Lane(int lane) => lane < 0 ? "СЛЕВА" : lane > 0 ? "СПРАВА" : "ПО ЦЕНТРУ";
        public static string Failure(FlightModel flight) => flight.ReachedDock ? "Недостаточно пройденных ворот" : "Шлюз закрылся";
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

        public static string IceNotice(FlightModel flight)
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
                return $"{Title(flight)}{extra}\n{Action(flight)} — A или ПРОБЕЛ";
            }
            string action = $"{Target(flight)}  /  {System.Math.Ceiling(flight.NextDistance):0} м";
            string ice = IceNotice(flight);
            if (ice.Length > 0)
                return action + "\n" + ice;
            if (showGateNotice && flight.NextGate > 0)
                return action + (flight.Result(flight.NextGate - 1) == GateResult.Cleared ? "\nВОРОТА ПРОЙДЕНЫ" : "\nВОРОТА ПРОПУЩЕНЫ");
            return action;
        }
    }
}
