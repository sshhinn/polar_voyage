using UnityEngine;

namespace PolarRun
{
    internal sealed partial class CabinConsole
    {
        private const float BayPitch = 5.65f;
        private sealed class Bay
        {
            public Transform Left, Right, Badge, Padlock;
            public TextMesh Access;
            public Renderer Rim;
        }

        private readonly Bay[] bays = new Bay[FlightRoute.Count];
        private Transform hangar, rail;

        private void BuildHangar(Transform parent, Material blue)
        {
            hangar = Group(parent, "Стартовый ангар", new Vector3(0, 0, 6.4f));
            rail = Group(hangar, "Линия шлюзов", Vector3.zero);
            Plate(hangar, "Ферма", new Vector3(0, 5.7f, 0.3f), 24, 3.2f, 0.62f, 0.2f, shell);
            for (int side = -1; side <= 1; side += 2)
            {
                Plate(rail, "Торец ангара", new Vector3(BayPitch + side * 12.4f, 2, 0), 8, 4.6f, 0.3f, 0.1f, shell);
                for (int i = 0; i < 10; i++)
                    Plate(rail, "Рёбра", new Vector3(BayPitch + side * (8.63f + 0.45f * i), 2, -0.22f),
                        0.19f, 4.2f, 0.21f, 0.075f, i == 1 ? off : dark);
            }

            for (int i = 0; i < bays.Length; i++)
            {
                var bay = bays[i] = new Bay();
                Transform dock = Group(rail, $"Шлюз {i + 1:00}", new Vector3(i * BayPitch, 0, 0));
                Material accent = i == 0 ? teal : i == 1 ? blue : amber;
                Plate(dock, "Перемычка", new Vector3(0, 3.72f, -0.12f), BayPitch, 1.14f, 0.38f, 0.12f, shell);
                Plate(dock, "Панель", new Vector3(0, 3.59f, -0.39f), 4.83f, 0.75f, 0.19f, 0.17f, trim);
                Plate(dock, "Табло", new Vector3(0, 3.59f, -0.49f), 4.71f, 0.66f, 0.09f, 0.14f, dark);
                Label(dock, "Направление", new Vector3(0, 3.60f, -0.55f), 0.049f).text =
                    FlightRoute.At(i).Name.ToUpperInvariant();
                Plate(dock, "Световод", new Vector3(0, 3.22f, -0.48f), 3.72f, 0.036f, 0.04f, 0.014f, accent);

                for (int side = -1; side <= 1; side += 2)
                {
                    Plate(dock, "Стойка", new Vector3(side * 2.48f, 1.65f, -0.12f), 0.69f, 3.55f, 0.68f, 0.13f, shell);
                    Plate(dock, "Направляющая", new Vector3(side * 2.23f, 1.58f, -0.46f), 0.13f, 3.15f, 0.14f, 0.05f, trim);
                    Plate(dock, "Подсветка", new Vector3(side * 2.23f, 1.77f, -0.54f), 0.052f, 2.51f, 0.042f, 0.02f, accent);
                    for (int k = 0; k < 9; k++)
                        Plate(dock, "Демпфер", new Vector3(side * 2.56f, 0.48f + k * 0.30f, -0.48f),
                            0.28f, 0.16f, 0.11f, 0.035f, k == 7 ? accent : dark);
                    Transform leaf = Group(dock, "Створка", Vector3.zero);
                    if (side < 0) bay.Left = leaf;
                    else bay.Right = leaf;
                    Plate(leaf, "Броня", new Vector3(side * 1.09f, 1.56f, 0), 2.18f, 3.27f, 0.17f, 0.05f, shell);
                    Plate(leaf, "Отсек", new Vector3(side * 1.08f, 1.67f, -0.09f), 1.92f, 2.78f, 0.07f, 0.23f, trim);
                    Plate(leaf, "Кассета", new Vector3(side * 1.08f, 1.67f, -0.135f), 1.86f, 2.72f, 0.06f, 0.22f, dark);
                    Plate(leaf, "Щит", new Vector3(side * 1.09f, 1.67f, -0.18f), 1.67f, 2.54f, 0.08f, 0.18f, shell);
                    for (int k = 0; k < 4; k++)
                        Plate(leaf, "Жалюзи", new Vector3(side * 1.38f, 2.56f + k * 0.078f, -0.23f),
                            0.68f, 0.046f, 0.03f, 0.014f, dark);
                    for (int k = 0; k < 2; k++)
                        for (int dy = -1; dy <= 1; dy += 2)
                        {
                            var v = Plate(leaf, "Шеврон", new Vector3(side * (1.29f + 0.32f * k), 2.01f + dy * 0.14f, -0.25f),
                                0.088f, 0.39f, 0.048f, 0.035f, k == 0 ? accent : off);
                            v.transform.localRotation = Quaternion.Euler(0, 0, -side * dy * 36);
                        }
                    for (int k = 0; k < 7; k++)
                    {
                        var stripe = Plate(leaf, "Разметка", new Vector3(side * (0.42f + k * 0.22f), 0.76f, -0.235f),
                            0.102f, 0.22f, 0.035f, 0.01f, trim);
                        stripe.transform.localRotation = Quaternion.Euler(0, 0, side * 32f);
                    }
                }

                Transform badge = bay.Badge = Group(dock, "Замок", new Vector3(0, 2.03f, -0.32f));
                Plate(badge, "Муфта", Vector3.zero, 1.73f, 1.73f, 0.14f, 0.85f, dark);
                bay.Rim = Plate(badge, "Кольцо", new Vector3(0, 0, -0.08f), 1.56f, 1.56f, 0.06f, 0.77f, teal);
                Plate(badge, "Диск", new Vector3(0, 0, -0.115f), 1.49f, 1.49f, 0.07f, 0.74f, shell);
                Plate(badge, "Центр", new Vector3(0, 0, -0.15f), 1.33f, 1.33f, 0.048f, 0.66f, dark);
                Label(badge, "Номер", new Vector3(0, 0.01f, -0.19f), 0.111f, mono).text = $"{i + 1:00}";
                Plate(badge, "Статус доступа", new Vector3(0, -0.91f, -0.21f), 2.49f, 0.37f, 0.1f, 0.12f, dark);
                bay.Access = Label(badge, "Допуск", new Vector3(0, -0.91f, -0.27f), 0.031f);
                bay.Padlock = Group(badge, "Блокировка", new Vector3(-0.74f, -0.91f, -0.28f));
                Plate(bay.Padlock, "Дужка", new Vector3(0, 0.036f, 0), 0.134f, 0.15f, 0.02f, 0.065f, red);
                Plate(bay.Padlock, "Вырез", new Vector3(0, 0.036f, -0.02f), 0.079f, 0.09f, 0.02f, 0.035f, dark);
                Plate(bay.Padlock, "Засов", new Vector3(0, -0.039f, -0.04f), 0.19f, 0.125f, 0.022f, 0.019f, red);
            }
        }

        private void RefreshHangar(FlightModel flight)
        {
            bool menu = flight.Phase == FlightPhase.Ready;
            bool visible = menu || flight.Position < 1.5f;
            if (hangar.gameObject.activeSelf != visible)
                hangar.gameObject.SetActive(visible);
            if (!visible)
                return;
            // Lift the frame clear of all three lanes as the capsule leaves the bay.
            float lift = menu ? 0f : flight.Position / 1.5f;
            rail.localPosition = new Vector3(-BayPitch * flight.DoorPosition, 6f * lift, 0);
            for (int i = 0; i < bays.Length; i++)
            {
                Bay bay = bays[i];
                bool locked = i > flight.CompletedCount;
                bool cleared = i < flight.CompletedCount;
                bay.Padlock.gameObject.SetActive(locked);
                bay.Rim.sharedMaterial = locked ? red : cleared ? green : teal;
                Set(bay.Access, locked ? "ЗАКРЫТО" : cleared ? "ПРОЙДЕНО" : "ДОСТУП ОТКРЫТ");
                bay.Access.color = locked ? new Color32(255, 115, 98, 255) : new Color32(115, 245, 220, 255);
                float t = i != flight.Sector ? 0f : menu ? flight.DoorOpening : 1f;
                float unlock = Mathf.Min(1f, t * 5f);
                bay.Badge.gameObject.SetActive(unlock < 1f);
                bay.Badge.localScale = Vector3.one * (1f - 0.999f * unlock * unlock);
                float slide = Mathf.Max(0f, (t - 0.2f) / 0.8f);
                float shift = 2.23f * slide * slide * (3f - 2f * slide);
                bay.Left.localPosition = new Vector3(-shift, 0, 0);
                bay.Right.localPosition = new Vector3(shift, 0, 0);
            }
        }
    }
}
