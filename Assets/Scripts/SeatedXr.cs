using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace PolarRun
{
    public sealed class SeatedXr : MonoBehaviour
    {
        private XRManagerSettings manager;
        private bool ownsLoader;

        private IEnumerator Start()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor)
                yield break;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--flat") >= 0)
                yield break;

            XRGeneralSettings settings = XRGeneralSettings.Instance;
            manager = settings == null ? null : settings.Manager;
            if (manager == null)
            {
                Debug.LogWarning("Polar Run: OpenXR не настроен. Выполните Polar Run → Configure Windows OpenXR.");
                yield break;
            }

            if (manager.activeLoader == null)
            {
                yield return manager.InitializeLoader();
                if (manager.activeLoader == null)
                {
                    Debug.LogWarning("Polar Run: OpenXR не запустился. Проверьте подключение шлема и активную среду OpenXR.");
                    yield break;
                }
                manager.StartSubsystems();
                ownsLoader = true;
            }

            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            if (!displays.Exists(display => display.running))
                Debug.LogWarning("Polar Run: OpenXR загрузился, но VR-дисплей пока недоступен.");
        }

        private void OnDestroy()
        {
            if (!ownsLoader)
                return;
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
    }
}
